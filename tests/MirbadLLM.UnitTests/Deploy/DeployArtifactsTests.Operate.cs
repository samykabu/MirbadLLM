using System.Diagnostics;
using System.Text.RegularExpressions;
using MirbadLLM.Agent;
using MirbadLLM.Agent.Storage;
using MirbadLLM.Core;
using MirbadLLM.NodeRuntime;
using MirbadLLM.Web;

namespace MirbadLLM.UnitTests.Deploy;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// DEMO_STATES=operate (deploy/demo/demo.sh): two more fake nodes for the Operate screens. demo-edge is Degraded (a nearly
/// full disk, a replaced GPU under a placed model), runs another build with an update helper the script stands in for, has
/// host services from a fake hostd (deploy/demo/hostd.pl) and an open launch; demo-rack runs another build with no helper.
/// </summary>
public sealed partial class DeployArtifactsTests
{
    private static readonly string[] PerlLocations = ["/usr/bin/perl", "/bin/perl", "/opt/homebrew/bin/perl", "/usr/local/bin/perl"];

    [Fact]
    public void DemoOperate_TwoNodesOfAnotherBuild_OneDegraded_WithHostServices_AnOpenLaunch_AndAHelperTheScriptAnswers()
    {
        string script = File.ReadAllText(RepoFile("deploy", "demo", "demo.sh")).ReplaceLineEndings("\n");
        string readme = File.ReadAllText(RepoFile("tools", "ui-check", "README.md"));
        string root = Regex.Match(script, @"^ROOT=(\S+)$", RegexOptions.Multiline).Groups[1].Value;
        string block = Regex.Match(script, @"^if has operate; then\n(.*?)^fi$", RegexOptions.Multiline | RegexOptions.Singleline).Groups[1].Value;
        Assert.NotEmpty(block);
        (AgentOptions edge, AgentOptions rack) = (DemoAgent("demo-edge", root), DemoAgent("demo-rack", root));
        var (edgeFake, rackFake) = (FakeOf("demo-edge"), FakeOf("demo-rack"));

        // Both agents report another build than the master: a version that names a commit, which no master build has.
        foreach (var agent in new[] { edge, rack })
        {
            Assert.NotNull(ProductVersion.RevisionOf(agent.AgentVersion));
            Assert.False(ProductVersion.SameBuild(agent.AgentVersion, "1.0.0+" + new string('a', 12)));
            Assert.Contains($"`{agent.NodeId}`", readme, StringComparison.Ordinal);
        }

        // A master compares builds only when it knows its commit: the preview builds operate's image with it.
        Assert.Matches(new Regex(@"for state in operate( \w+)*; do\n  \[\[ ""\$\{states//,/ \}"" != \*"" \$state ""\* \]\] \|\| revision=""\$\(git -C ""\$ROOT"" rev-parse --short=12 HEAD\)"""),
            File.ReadAllText(RepoFile("tools", "ui-check", "preview.sh")).ReplaceLineEndings("\n"));
        Assert.Contains("--build-arg \"SOURCE_REVISION=$revision\"", File.ReadAllText(RepoFile("tools", "ui-check", "preview.sh")), StringComparison.Ordinal);
        Assert.Contains("--build-arg \"SOURCE_REVISION=$revision\"", File.ReadAllText(RepoFile("tools", "ui-check", "preview.ps1")), StringComparison.Ordinal);

        // demo-edge is Degraded through the agent's own low-space check: its fake disk is below the threshold.
        Assert.True(edgeFake.DiskFreeGiB / edgeFake.DiskTotalGiB < new AgentStorageOptions().LowFreeSpaceFraction);
        Assert.Null(rackFake.DiskTotalGiB);

        // ... and through a replaced GPU: fake-speech is placed on GPU 1, then the agent comes back with another UUID there.
        Assert.True(edgeFake.IsDiscrete);
        string Gpu(string name) => Regex.Match(block, $@"\b{name}=""(GPU-[0-9a-f-]+)""").Groups[1].Value;
        Assert.Equal([Gpu("EDGE0"), Gpu("EDGE1")], edgeFake.Gpus.Select(g => g.Uuid));
        Assert.DoesNotContain(Gpu("EDGE2"), edgeFake.Gpus.Select(g => g.Uuid));
        Assert.Contains("add_model fake-speech demo-edge \"$EDGE1\" ", block, StringComparison.Ordinal);
        Assert.Contains("add_model fake-ocr demo-edge \"$EDGE0\" ", block, StringComparison.Ordinal);
        Assert.Contains("env \"MIRBADLLM_AGENT_DevFakeRuntime__GpuUuids__1=$EDGE2\" \"$AGENT\" --config \"$HERE/agent.demo-edge.json\"", block, StringComparison.Ordinal);
        // fake-ocr loads for hours, so its launch stays an open operation; none of operate's models gets traffic.
        Assert.True(edgeFake.StartDelay >= TimeSpan.FromHours(1));
        Assert.Contains("start_model fake-ocr", block, StringComparison.Ordinal);
        Assert.DoesNotContain("fake-ocr", Regex.Match(script, @"^MODELS=""([^""]+)""$", RegexOptions.Multiline).Groups[1].Value, StringComparison.Ordinal);

        // Host services: the agent manages units through the fake hostd on its socket, started before the agent.
        Assert.True(edge.ManageSystemdUnits && edge.HostdExpected);
        Assert.False(edge.ManageContainers);
        Assert.Equal($"{root}/demo-edge/hostd.sock", edge.HostdSocket);
        Assert.True(block.IndexOf("perl \"$HERE/hostd.pl\" \"$ROOT/demo-edge/hostd.sock\"", StringComparison.Ordinal)
            < block.IndexOf("start agent-demo-edge ", StringComparison.Ordinal));

        // The update helper: demo-edge claims one through the marker the script creates, and the script answers its order
        // with a failure (nothing is installed); demo-rack has none, so it can only be updated by hand.
        Assert.Equal($"{root}/demo-edge/update-helper", edgeFake.UpdateHelperMarker);
        Assert.Contains("answer_updates demo-edge", block, StringComparison.Ordinal);
        Assert.Contains("touch \"$ROOT/$1/update-helper\"", script, StringComparison.Ordinal);
        Assert.Contains("printf 'operation=%s\\nexit=1\\nlog:\\n", script, StringComparison.Ordinal);
        Assert.Null(rackFake.UpdateHelperMarker);
    }

    [Fact]
    public async Task DemoOperate_TheFakeHostd_AnswersTheAgentsHostdClient_AsTheRealOneDoes()
    {
        string? perl = OperatingSystem.IsWindows() ? null : PerlLocations.FirstOrDefault(File.Exists);
        if (perl is null)
        {
            Assert.Skip("Runs deploy/demo/hostd.pl on a Unix socket: needs perl on Linux or macOS.");
            return;
        }

        var ct = TestContext.Current.CancellationToken;
        string dir = Directory.CreateTempSubdirectory("mirbad-hostd-").FullName;
        string socket = Path.Combine(dir, "hostd.sock");
        using var process = Process.Start(new ProcessStartInfo(perl, [RepoFile("deploy", "demo", "hostd.pl"), socket])
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        try
        {
            for (int i = 0; i < 100 && !File.Exists(socket); i++)
            {
                await Task.Delay(100, ct);
            }

            using var http = new HttpClient(HostAgentClient.CreateHandler(socket)) { BaseAddress = new Uri("http://hostd/") };
            var client = new HostAgentClient(http, () => File.Exists(socket));

            // Managed: one running, one failed, one protected, one stopped.
            var units = await client.ListAsync(ct);
            Assert.Equal(["comfyui", "ollama", "open-webui", "jupyter"], units.Select(u => u.Name));
            Assert.Equal(("active", "running", "enabled"), (units[0].ActiveState, units[0].SubState, units[0].UnitFileState));
            Assert.True(units[0].MemoryBytes > 0 && units[0].GpuMemoryBytes > 0 && units[0].MainPid > 0 && units[0].ActiveSinceUnix > 0);
            Assert.Equal(("failed", "failed"), (units[1].ActiveState, units[1].SubState));
            Assert.True(units[2].Protected);
            Assert.NotNull(units[2].Risk);
            Assert.Equal(("inactive", "dead", "disabled"), (units[3].ActiveState, units[3].SubState, units[3].UnitFileState));
            Assert.All(units, u => Assert.Equal(u.Name + ".service", u.Unit));

            // Discovered: the managed ones, nginx that is not managed, and two the deny list refuses.
            var found = await client.DiscoverAsync(ct);
            Assert.Equal(units.Select(u => u.Name), found.Services.Select(u => u.Name));
            Assert.Equal(["comfyui", "ollama", "open-webui", "jupyter", "nginx", "ssh", "docker"], found.Discovered.Select(u => u.Name));
            Assert.All(found.Discovered.Take(4), u => Assert.True(u.Managed));
            Assert.Equal((false, false), (found.Discovered[4].Managed, found.Discovered[4].Denied));
            Assert.Equal((true, "ssh*"), (found.Discovered[5].Denied, found.Discovered[5].DeniedBy));
            Assert.Contains("docker*", found.DenyPatterns);

            // Actions change the fake's state only, behind the same checks as the real hostd.
            await Assert.ThrowsAsync<HostServiceConfirmationRequiredException>(() => client.RunAsync("open-webui", HostServiceAction.Stop, null, ct));
            Assert.Equal("inactive", (await client.RunAsync("open-webui", HostServiceAction.Stop, "open-webui", ct)).ActiveState);
            Assert.Equal("active", (await client.RunAsync("ollama", HostServiceAction.Restart, null, ct)).ActiveState);
            Assert.Equal("disabled", (await client.SetAutostartAsync("comfyui", false, null, ct)).UnitFileState);
            await Assert.ThrowsAsync<HostServiceDeniedException>(() => client.AddToWhitelistAsync("ssh.service", "system", null, false, "ssh", ct));
            await Assert.ThrowsAsync<HostServiceConfirmationRequiredException>(() => client.AddToWhitelistAsync("nginx.service", "system", null, false, null, ct));
            var nginx = await client.AddToWhitelistAsync("nginx.service", "system", "Web server", true, "nginx", ct);
            Assert.Equal(("nginx", "Web server", true), (nginx.Name, nginx.DisplayName, nginx.Protected));
            await client.RemoveFromWhitelistAsync("jupyter", ct);
            Assert.Equal(["comfyui", "ollama", "open-webui", "nginx"], (await client.ListAsync(ct)).Select(u => u.Name));
            await Assert.ThrowsAsync<HostServiceNotFoundException>(() => client.RunAsync("jupyter", HostServiceAction.Start, null, ct));
            Assert.Null(await client.GetGpuProcessesAsync(ct));
        }
        finally
        {
            process.Kill();
            await process.WaitForExitAsync(CancellationToken.None);
            Directory.Delete(dir, recursive: true);
        }
    }
}
