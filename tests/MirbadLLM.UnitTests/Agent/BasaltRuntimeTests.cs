using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;
using MirbadLLM.NodeRuntime.Runtimes;
using MirbadLLM.NodeRuntime.Runtimes.Process;
using MirbadLLM.UnitTests.Agent.Fakes;
using MirbadLLM.UnitTests.Multinode;

namespace MirbadLLM.UnitTests.Agent;

public sealed class BasaltRuntimeTests
{
    [Theory]
    [InlineData("""{"loaded":true,"loading":false}""", true)]
    [InlineData("""{"loaded":false,"loading":true}""", false)]
    [InlineData("""{"loaded":true,"loading":true}""", false)]
    [InlineData("""{"status":"ok"}""", false)]
    public async Task ReadyRequiresLoadedPack(string body, bool ready)
    {
        using var content = new StringContent(body);
        Assert.Equal(ready, await BasaltHealth.IsLoadedAsync(content, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task BasaltContributorReportsThatItsValidatorTakesReasoningEffortAndDraftDepth()
    {
        var catalog = new FakeExecutableCatalog(Path.Combine(Path.GetTempPath(), "mirbad-basalt-features"));
        catalog.Add("v0.10.0", name: ExecutableNames.Basalt);
        var before = new NodeCapabilities
        {
            Protocol = new ProtocolRange(1, 1),
            AgentVersion = "test",
            Os = new NodeOsInfo("windows", "Windows"),
            Arch = "x64",
            Memory = new NodeMemoryInfo(MemoryModel.Discrete, 64),
            Gpus = [new GpuCapability { Index = 0, Uuid = LlamaCppFixtures.Rtx5060Ti, Name = "RTX 5090", ComputeCapability = "12.0" }],
            Features = ["telemetry.v1"],
        };

        var after = await new MirbadLLM.Agent.Runtimes.BasaltRuntimeContributor(catalog, [new ExecutableCatalogTests.ProcessDriverStub()])
            .ContributeAsync(before, TestContext.Current.CancellationToken);

        Assert.Equal(["telemetry.v1", AgentFeatures.RuntimeBasaltProcess, AgentFeatures.BasaltEffortAndSpec], after.Features);
    }

    [Fact]
    public void NativeLaunchConfinesPackAndRejectsInterpreterOverrides()
    {
        var directory = Directory.CreateTempSubdirectory("mirbad-basalt-");
        try
        {
            string pack = Path.Combine(directory.FullName, "test pack.basalt");
            File.WriteAllText(pack, "");
            var options = new ProcessRuntimeOptions
            {
                ModelsRoot = directory.FullName, CacheRoot = directory.FullName, StateDirectory = directory.FullName,
            };
            var catalog = new FakeExecutableCatalog(Path.Combine(directory.FullName, "runtime"));
            catalog.Add("v0.7.1", name: ExecutableNames.Basalt);
            var spec = new LaunchSpec
            {
                Kind = LaunchDelivery.Process,
                Runtime = RuntimeKind.Basalt,
                Executable = ExecutableNames.Basalt,
                ExecutableVersion = "v0.7.1",
                HealthPath = "/health",
                Gpus = new GpuSelection { Mode = GpuSelectionMode.Uuids, Uuids = [LlamaCppFixtures.Rtx5060Ti] },
                Argv = ["serve", "--model", "{models}/test pack.basalt", "--alias", "test", "--host", "127.0.0.1",
                    "--port", ProcessArgvTokens.Port, "--max-context", "8192", "--max-running", "1", "--gpu", "0"],
            };
            var plan = ProcessLaunchValidator.Validate("basalt-test", spec, options, catalog);
            Assert.Equal(PathConfinement.RealPath(pack), plan.Arguments[2]);
            Assert.Equal("test", plan.Alias);
            Assert.Throws<AgentException>(() => ProcessLaunchValidator.Validate("basalt-test",
                spec with { Argv = [.. spec.Argv, "--python", "other.exe"] }, options, catalog));
            Assert.Throws<AgentException>(() => ProcessLaunchValidator.Validate("basalt-test",
                spec with { Env = new Dictionary<string, string> { ["PYTHONPATH"] = "other" } }, options, catalog));

            // The typed options, in BasaltArgs.Build's order, each at most once, with checked values
            Assert.Equal("test", ProcessLaunchValidator.Validate("basalt-test",
                spec with { Argv = [.. spec.Argv, "--kv", "int8", "--short-read", "0", "--vision", "dynamic"] }, options, catalog).Alias);
            Assert.Equal("test", ProcessLaunchValidator.Validate("basalt-test",
                spec with { Argv = [.. spec.Argv, "--vision", "cpu"] }, options, catalog).Alias);
            Assert.Equal("test", ProcessLaunchValidator.Validate("basalt-test",
                spec with { Argv = [.. spec.Argv, "--kv", "int8", "--short-read", "0", "--vision", "dynamic", "--reasoning-effort", "xhigh", "--spec", "16"] }, options, catalog).Alias);
            Assert.Equal("test", ProcessLaunchValidator.Validate("basalt-test",
                spec with { Argv = [.. spec.Argv, "--spec", "0"] }, options, catalog).Alias);
            foreach (string[] tail in new[]
            {
                new[] { "--vision", "1" },                          // a GPU sidecar is not offered
                new[] { "--short-read", "-1" },
                new[] { "--short-read", "99999" },
                new[] { "--vision", "dynamic", "--short-read", "0" }, // out of order
                new[] { "--short-read", "0", "--short-read", "0" },   // twice
                new[] { "--vision-exe", "other.exe" },
                new[] { "--reasoning-effort", "extreme" },
                new[] { "--spec", "17" },
                new[] { "--spec", "-1" },
                new[] { "--spec", "16", "--reasoning-effort", "high" },  // out of order
            })
            {
                Assert.Throws<AgentException>(() => ProcessLaunchValidator.Validate("basalt-test",
                    spec with { Argv = [.. spec.Argv, .. tail] }, options, catalog));
            }
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
