using MirbadLLM.Agent.Contracts;
using MirbadLLM.Agent.Fakes;
using MirbadLLM.Core;

namespace MirbadLLM.UnitTests.Multinode.DevSetup;

/// <summary>
/// The native runtimes a development fake node may claim (<c>DevFakeRuntime:ProcessRuntimes</c>, the demo's <c>runtimes</c>
/// state): parsed and checked with the other fake settings, reported as process runtimes with verified versions (the first
/// the default) and the feature flags a native node reports, beside whatever the node already reports.
/// </summary>
public sealed class DevFakeProcessRuntimesTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public void NoProcessRuntimesByDefault()
    {
        var fake = new DevFakeRuntimeOptions();
        fake.Validate();
        Assert.Empty(fake.ProcessRuntimeCapabilities);
    }

    [Theory]
    [InlineData("vllm", "1.0", "is not llamacpp or mlx")]
    [InlineData("mlx", "", "one or more different versions")]
    [InlineData("mlx", "0.31.2|0.31.2", "one or more different versions")]
    [InlineData("llamacpp", null, "one or more different versions")]
    public void BadProcessRuntimesAreRefusedNamingTheProblem(string name, string? versions, string message)
    {
        var fake = new DevFakeRuntimeOptions
        {
            ProcessRuntimes = new() { [name] = versions is null ? [] : [.. versions.Split('|')] },
        };
        var ex = Assert.Throws<ArgumentException>(fake.Validate);
        Assert.Contains(message, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheClaimedRuntimesAreReportedBesideTheContainerOnes()
    {
        var fake = new DevFakeRuntimeOptions
        {
            Memory = "discrete:2x24",
            ProcessRuntimes = new() { ["mlx"] = ["0.31.2", "0.30.1"], ["llamacpp"] = ["b7120"] },
        };
        fake.Validate();
        var container = new RuntimeCapability { Kind = RuntimeKind.Vllm, Delivery = LaunchDelivery.Container, Available = true };
        var current = new NodeCapabilities
        {
            Protocol = Protocol.Range,
            AgentVersion = "test",
            Os = new NodeOsInfo("linux", "Ubuntu"),
            Arch = "x64",
            Memory = new NodeMemoryInfo(MemoryModel.Discrete, 64),
            Features = [AgentFeatures.RuntimeVllmContainer],
            Runtimes = [container],
        };

        var report = await new DevFakeProcessRuntimesContributor(fake.ProcessRuntimeCapabilities).ContributeAsync(current, Ct);

        Assert.Equal(
            [AgentFeatures.RuntimeVllmContainer, AgentFeatures.RuntimeMlxProcess, AgentFeatures.RuntimeLlamaCppProcess, AgentFeatures.GgufInspect],
            report.Features);
        Assert.Equal(container, report.Runtimes[0]);
        var mlx = Assert.Single(report.Runtimes, r => r.Kind == RuntimeKind.Mlx);
        Assert.Equal(LaunchDelivery.Process, mlx.Delivery);
        Assert.True(mlx.Available);
        Assert.Equal([new RuntimeVersion("0.31.2", null, true, true), new RuntimeVersion("0.30.1", null, true, false)], mlx.Versions!);
        Assert.Equal("b7120", Assert.Single(Assert.Single(report.Runtimes, r => r.Kind == RuntimeKind.LlamaCpp).Versions!).Version);

        // Never a flag or a runtime twice.
        var again = await new DevFakeProcessRuntimesContributor(fake.ProcessRuntimeCapabilities).ContributeAsync(report, Ct);
        Assert.Equal(report.Features, again.Features);
        Assert.Equal(report.Runtimes, again.Runtimes);
    }
}
