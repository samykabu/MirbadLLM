using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using MirbadLLM.Agent;
using MirbadLLM.Agent.Contracts;
using MirbadLLM.Agent.Fakes;
using MirbadLLM.Agent.Storage;
using MirbadLLM.Agent.Updates;

namespace MirbadLLM.UnitTests.Multinode.DevSetup;

/// <summary>
/// Two settings of the development fake runtime for the demo's <c>operate</c> state: a disk of a given size and free space
/// under the node's volumes (<c>DevFakeRuntime:DiskTotalGiB</c>, <c>DiskFreeGiB</c>), which makes the node Degraded through
/// the agent's own low-space check, and a file standing for the update helper's marker (<c>UpdateHelperMarker</c>), which
/// the agent's update package then reads. Neither is set by default, and the fake runtime stays Development-only.
/// </summary>
public sealed class DevFakeDiskAndUpdateHelperTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("mirbad-devfake-").FullName;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void NeitherIsSetByDefault()
    {
        var fake = new DevFakeRuntimeOptions();
        fake.Validate();
        Assert.Null(fake.DiskTotalGiB);
        Assert.Null(fake.DiskFreeGiB);
        Assert.Null(fake.UpdateHelperMarker);
        var services = Compose();
        Assert.IsType<DriveInfoDiskSpaceProbe>(services.GetRequiredService<IDiskSpaceProbe>());
        Assert.Equal(AgentUpdateOptions.DefaultHelperMarker(), services.GetRequiredService<AgentUpdateOptions>().HelperMarker);
    }

    [Theory]
    [InlineData(100.0, null)]
    [InlineData(null, 5.0)]
    [InlineData(0.0, 0.0)]
    [InlineData(100.0, 101.0)]
    [InlineData(100.0, -1.0)]
    [InlineData(2_000_000.0, 1.0)]
    public void ADiskNeedsBothFiguresInRange(double? total, double? free)
    {
        var fake = new DevFakeRuntimeOptions { DiskTotalGiB = total, DiskFreeGiB = free };
        var ex = Assert.Throws<ArgumentException>(fake.Validate);
        Assert.Contains("DiskTotalGiB and DiskFreeGiB go together", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ANearlyFullDiskMakesEveryVolumeLowThroughTheAgentsOwnCheck()
    {
        var services = Compose(("DevFakeRuntime:DiskTotalGiB", "1862"), ("DevFakeRuntime:DiskFreeGiB", "61"));
        var probe = services.GetRequiredService<IDiskSpaceProbe>();
        string models = Directory.CreateDirectory(Path.Combine(_dir, "models")).FullName;
        string cache = Directory.CreateDirectory(Path.Combine(_dir, "cache")).FullName;
        Assert.Equal(new DiskSpace(61L << 30, 1862L << 30), probe.Probe(models));
        Assert.Null(probe.Probe(Path.Combine(_dir, "missing"))); // as the real probe: no folder, no reading

        var storage = new StorageCapabilities(null!, new ModelRootPaths(models), probe,
            Options.Create(new AgentStorageOptions { ModelsRoot = models, CacheRoot = cache }));
        var reasons = await storage.CheckAsync(Ct);
        Assert.Equal(
            ["The models volume has 3.3% free (below 5%).", "The cache volume has 3.3% free (below 5%)."],
            reasons.Select(r => r.Message.Replace(" %", "%", StringComparison.Ordinal)));
        Assert.All(reasons, r => Assert.Equal(HealthReasonCodes.ModelRootLow, r.Code));
    }

    [Fact]
    public void AHelperMarkerReplacesTheRealOneAndTheNodeOffersUpdatesWhileItExists()
    {
        string marker = Path.Combine(_dir, "update-helper");
        var services = Compose(("DevFakeRuntime:UpdateHelperMarker", marker));
        var options = services.GetRequiredService<AgentUpdateOptions>();
        Assert.Equal(marker, options.HelperMarker);
        Assert.Equal(Path.Combine(_dir, "state", "update"), options.Spool);
        Assert.Single(services.GetServices<AgentUpdateOptions>());
        Assert.False(options.HelperInstalled);
        File.WriteAllText(marker, "");
        Assert.True(options.HelperInstalled);
    }

    /// <summary>The fake runtime's registrations, then the agent's update package and storage probe, as the agent composes them.</summary>
    private ServiceProvider Compose(params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            settings.Append(("DevFakeRuntime:Enabled", "true")).ToDictionary(s => s.Item1, s => (string?)s.Item2)).Build();
        var agent = new AgentOptions { NodeId = "demo-edge", ListenAddress = "127.0.0.1", StateDirectory = Path.Combine(_dir, "state") };
        var register = DevFakeRuntime.Configure(configuration, new Development(), agent);
        Assert.NotNull(register);
        Assert.Throws<AgentStartupException>(() => DevFakeRuntime.Configure(configuration, new Development("Production"), agent));
        var services = new ServiceCollection();
        register(services);
        services.AddAgentUpdates(agent.StateDirectory);
        services.AddAgentStorage();
        return services.BuildServiceProvider();
    }

    private sealed class Development(string name = "Development") : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;

        public string ApplicationName { get; set; } = "test";

        public string ContentRootPath { get; set; } = "";

        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
