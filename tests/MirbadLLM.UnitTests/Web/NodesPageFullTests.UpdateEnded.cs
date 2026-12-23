using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Agents;
using MirbadLLM.Web;
using MirbadLLM.Web.Api;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707, CA2000, xUnit1051 // underscore test names; the context owns the services it is given; the real services take no test token.

/// <summary>
/// Owner's answer 1 on phase 6 (phase 7, update package): an agent update that ended Failed is said as "Update ended: Failed"
/// with its cause and the next step, on the node page and on Nodes, instead of "Waiting for agent progress".
/// </summary>
public sealed partial class NodesPageFullTests
{
    [Fact]
    public async Task UpdateEndedFailed_TheNodePageAndNodes_SayItWithTheCauseAndTheNextStep()
    {
        Setup();
        string version = ProductVersion.RevisionOf(ProductVersion.Controller)!;
        string bundles = Path.Combine(_root, "bundles");
        AgentBundleFixtures.Write(bundles, "linux-x64", version);
        _ctx.Services.AddSingleton(new AgentBundleCatalog(bundles, NullLogger<AgentBundleCatalog>.Instance));
        var store = new JsonAgentOperationReferenceStore(Options.Create(new MirbadLLMOptions { DataPath = DataDir }), _time);
        _ctx.Services.AddSingleton<IAgentOperationReferenceStore>(store);
        await Nodes.UpsertAsync(Approved("demo-bad"));
        var caps = PcCaps() with { Os = new NodeOsInfo("linux", "Ubuntu 24.04 LTS"), Arch = "x64", Features = [AgentFeatures.AgentUpdate] };
        _cache.Set(Live("demo-bad", NodeState.Online) with { AgentVersion = "1.0.0+3c9d1e07b5a2", Capabilities = caps });
        var sent = _time.GetUtcNow();
        await store.AddAsync(new AgentOperationReference
        {
            OperationId = "op-bad", NodeId = "demo-bad", NodeUid = "demo-bad-uid", Action = OperationKinds.AgentUpdate, Target = version,
            PayloadDigest = "digest", IssuedAt = sent, ExpiresAt = sent.AddDays(1),
        });
        await store.CloseAsync("op-bad", AgentOperationOutcome.Failed, "The update helper reported exit code 1: The demo has no update helper: nothing was installed.");

        // The node page: the end state, the cause, the next step (Retry update…), never "Waiting for agent progress".
        Navigate("/nodes/demo-bad");
        var detail = RenderDetail("demo-bad");
        detail.WaitForAssertion(() => Assert.Equal("Update ended: Failed", detail.Find("[data-testid=agent-update-result] .c-ct").TextContent.Trim()), Wait);
        string result = detail.Find("[data-testid=agent-update-result]").TextContent;
        Assert.Contains("nothing was installed. Check the node's operations before retrying.", result, StringComparison.Ordinal);
        Assert.Contains("Retry update", detail.Find("[data-testid=agent-update-start]").TextContent, StringComparison.Ordinal);
        Assert.Empty(detail.FindAll("[data-testid=agent-update-running]"));
        Assert.DoesNotContain("Waiting for agent progress", detail.Markup, StringComparison.Ordinal);

        // Nodes: the outdated agents' line names the end and its cause, and Update 1 node… is the next step.
        var list = RenderList();
        list.WaitForAssertion(() => Assert.Equal("Update ended: Failed.", list.Find("[data-testid=agent-updates-ended-demo-bad]").TextContent.Trim()), Wait);
        string line = list.Find("[data-testid=agent-updates-demo-bad]").TextContent;
        Assert.Contains("nothing was installed.", line, StringComparison.Ordinal);
        Assert.Contains("It can be updated from here.", line, StringComparison.Ordinal);
        Assert.Contains("Update 1 node", list.Find("[data-testid=agent-updates-all]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UpdateEndedFailed_AfterTheAgentWentQuiet_SaysTheMastersCause_AndAnOldCodeOnlyRecordSaysNothingRaw()
    {
        Setup();
        var store = new JsonAgentOperationReferenceStore(Options.Create(new MirbadLLMOptions { DataPath = DataDir }), _time);
        _ctx.Services.AddSingleton<IAgentOperationReferenceStore>(store);
        await Nodes.UpsertAsync(Approved("demo-dark"));
        await Nodes.UpsertAsync(Approved("demo-old"));
        _cache.Set(
            Live("demo-dark", NodeState.Offline) with { AgentVersion = "1.0.0+3c9d1e07b5a2" },
            Live("demo-old", NodeState.Online) with { AgentVersion = "1.0.0+3c9d1e07b5a2" });
        var sent = _time.GetUtcNow();
        foreach (string node in new[] { "demo-dark", "demo-old" })
        {
            await store.AddAsync(new AgentOperationReference
            {
                OperationId = "op-" + node, NodeId = node, NodeUid = node + "-uid", Action = OperationKinds.AgentUpdate, Target = "aaaaaaaaaaaa",
                PayloadDigest = "digest", IssuedAt = sent, ExpiresAt = sent.AddDays(1),
            });
        }

        await store.CloseAsync("op-demo-dark", AgentOperationOutcome.Failed,
            "The agent of demo-dark has not answered for more than 10 minutes since the update was sent, so the master ended it. " +
            "The agent at 127.0.0.1:9453 refused the connection. Check that the agent runs on the node, then try again.");
        await store.CloseAsync("op-demo-old", AgentOperationOutcome.Failed, ErrorCodes.InternalError); // stored before phase 7

        Navigate("/nodes/demo-dark");
        var dark = RenderDetail("demo-dark");
        dark.WaitForAssertion(() => Assert.Equal("Update ended: Failed", dark.Find("[data-testid=agent-update-result] .c-ct").TextContent.Trim()), Wait);
        Assert.Contains("has not answered for more than 10 minutes", dark.Find("[data-testid=agent-update-result]").TextContent, StringComparison.Ordinal);
        // Not reachable: the next step is the reason and the lines to run by hand (no bundle in this harness: it says so).
        Assert.Contains("not reachable", dark.Find("[data-testid=agent-update-blocker]").TextContent, StringComparison.Ordinal);

        Navigate("/nodes/demo-old");
        var old = RenderDetail("demo-old");
        old.WaitForAssertion(() => Assert.Contains("The agent has not reported the target build.", old.Find("[data-testid=agent-update-result]").TextContent, StringComparison.Ordinal), Wait);
        Assert.DoesNotContain(ErrorCodes.InternalError, old.Find("[data-testid=agent-update-result]").TextContent, StringComparison.Ordinal);
    }
}
