using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MirbadLLM.Agent;
using MirbadLLM.Agent.Fakes;
using MirbadLLM.Core;
using MirbadLLM.UnitTests.Orchestration.Fakes;

namespace MirbadLLM.UnitTests.Multinode.DevSetup;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// <c>DevFakeRuntime:DownloadTime</c> (the demo's <c>restoring</c> and <c>restored</c> states): downloads on the fake node only
/// count bytes at a steady rate, so a restore that downloads a checkpoint stays running for that time, and nothing reaches
/// Hugging Face. Off by default.
/// </summary>
public sealed class DevFakeDownloadsTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("mirbad-devfake-dl-").FullName;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void OffByDefault_AndRefusedWhenNotAboveZero()
    {
        var fake = new DevFakeRuntimeOptions();
        fake.Validate();
        Assert.Null(fake.DownloadTime);
        var services = Compose();
        Assert.Null(services.GetService<IHuggingFaceDownloader>());
        Assert.Null(services.GetService<IHuggingFaceRepoInspector>());
        Assert.Throws<ArgumentException>(new DevFakeRuntimeOptions { DownloadTime = TimeSpan.Zero }.Validate);
    }

    [Fact]
    public async Task ADownloadCountsBytesForItsTime_ThenWritesTheFolder_AndTheRepoListingIsLocal()
    {
        var services = Compose(("DevFakeRuntime:DownloadTime", "02:00:00"));
        var time = (ManualTimeProvider)services.GetRequiredService<TimeProvider>();
        var downloader = services.GetRequiredService<IHuggingFaceDownloader>();
        var inspection = await services.GetRequiredService<IHuggingFaceRepoInspector>().InspectAsync("demo-org/Big", "main", "secret", Ct);
        Assert.Equal(RepoFormat.Safetensors, inspection.Format);
        Assert.Equal(DevFakeRepoInspector.TotalBytes, inspection.AllFiles.Sum(f => f.Bytes));

        var started = await downloader.StartAsync(new DownloadRequest("demo-org/Big", "main", "secret", "demo-big"), Ct);
        Assert.Equal((DownloadState.Downloading, 0L, DevFakeRepoInspector.TotalBytes), (started.State, started.BytesDownloaded, started.TotalBytes));
        await Assert.ThrowsAsync<InvalidOperationException>(() => downloader.StartAsync(new DownloadRequest("demo-org/Big", Folder: "demo-big"), Ct));

        time.Advance(TimeSpan.FromHours(1));
        var half = await downloader.GetAsync("demo-big", Ct);
        Assert.Equal(DownloadState.Downloading, half!.State);
        Assert.InRange(half.BytesDownloaded, DevFakeRepoInspector.TotalBytes / 2 - 1, DevFakeRepoInspector.TotalBytes / 2 + 1);
        Assert.False(Directory.Exists(Path.Combine(_dir, "models", "demo-big")));

        time.Advance(TimeSpan.FromHours(1));
        var done = await downloader.GetAsync("demo-big", Ct);
        Assert.Equal((DownloadState.Completed, DevFakeRepoInspector.TotalBytes), (done!.State, done.BytesDownloaded));
        Assert.True(File.Exists(Path.Combine(_dir, "models", "demo-big", "config.json")));
        Assert.Single(await downloader.ListAsync(Ct));
        Assert.Null(await downloader.GetAsync("other", Ct));
    }

    [Fact]
    public async Task ACancelledDownloadStaysCancelled()
    {
        var services = Compose(("DevFakeRuntime:DownloadTime", "00:10:00"));
        var downloader = services.GetRequiredService<IHuggingFaceDownloader>();
        await downloader.StartAsync(new DownloadRequest("demo-org/Big", Folder: "demo-big"), Ct);
        Assert.True(await downloader.CancelAsync("demo-big", Ct));
        ((ManualTimeProvider)services.GetRequiredService<TimeProvider>()).Advance(TimeSpan.FromHours(1));
        Assert.Equal(DownloadState.Cancelled, (await downloader.GetAsync("demo-big", Ct))!.State);
        Assert.False(await downloader.CancelAsync("demo-big", Ct));
        Assert.False(Directory.Exists(Path.Combine(_dir, "models", "demo-big")));
    }

    private ServiceProvider Compose(params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            settings.Append(("DevFakeRuntime:Enabled", "true")).ToDictionary(s => s.Item1, s => (string?)s.Item2)).Build();
        var agent = new AgentOptions
        {
            NodeId = "demo-pc", ListenAddress = "127.0.0.1", StateDirectory = Path.Combine(_dir, "state"), ModelsRoot = Path.Combine(_dir, "models"),
        };
        var register = DevFakeRuntime.Configure(configuration, new Development(), agent);
        Assert.NotNull(register);
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(new ManualTimeProvider());
        register(services);
        return services.BuildServiceProvider();
    }

    private sealed class Development : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";

        public string ApplicationName { get; set; } = "test";

        public string ContentRootPath { get; set; } = "";

        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
