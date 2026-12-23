using System.Reflection;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Agents;
using MirbadLLM.Pki;
using MirbadLLM.UnitTests.Multinode;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Api;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;
using TestContext = Xunit.TestContext;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707, CA2000 // underscore test names; the fixture disposes its context, operation store and password guard.

public sealed class AgentUpdatePanelTests : IAsyncDisposable
{
    private const string Password = "confirm upgrade";
    private const string NodeId = "compute-1";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly CertificateAuthority Ca = CertificateAuthority.Create();
    private static readonly NodeApiCaller Caller = new("admin:test", "agent-update-tests") { User = TestAdmin.User };
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ss-update-ui-" + Guid.NewGuid().ToString("N"));
    private readonly BunitContext _ctx = new();
    private readonly FakeStatusCache _cache = new();
    private readonly FakeNodeRegistry _nodes = new();
    private readonly AdminPasswordGuard _guard = new();
    private readonly JsonAgentOperationReferenceStore _store;
    private readonly NodeAdminService _admin;
    private readonly AgentOperationRunner _runner;
    private readonly UpdateClient _client;

    public AgentUpdatePanelTests()
    {
        string version = ProductVersion.RevisionOf(ProductVersion.Controller)!;
        AgentBundleFixtures.Write(_root, "linux-x64", version);
        var bundles = new AgentBundleCatalog(_root, NullLogger<AgentBundleCatalog>.Instance);
        _nodes.Records[NodeId] = new NodeRecord { Id = NodeId, Uid = "node-uid", Address = "https://127.0.0.1:9443", Approved = true };
        _cache.Nodes[NodeId] = new NodeLiveStatus
        {
            NodeId = NodeId, NodeUid = "node-uid", State = NodeState.Degraded, AgentVersion = "1.0.0+111111111111",
            Reasons = ["The models volume has 4.5% free."],
            Capabilities = new NodeCapabilities
            {
                Protocol = Protocol.Range, AgentVersion = "1.0.0+111111111111", Os = new NodeOsInfo("linux", "Linux"),
                Arch = "x64", Memory = new NodeMemoryInfo(MemoryModel.Unified, 64), Features = [AgentFeatures.AgentUpdate],
            },
        };
        _store = new JsonAgentOperationReferenceStore(Options.Create(new MirbadLLMOptions { DataPath = _root }), TimeProvider.System);
        var client = DispatchProxy.Create<IAgentClient, UpdateClient>();
        _client = (UpdateClient)(object)client;
        _runner = new AgentOperationRunner(new LocalFoldersAgentClients(client), _store, _nodes, TimeProvider.System);
        _admin = new NodeAdminService(_nodes, new FakeModelRegistry(), Ca, Options.Create(new NodeApiOptions()),
            Options.Create(new MirbadLLM.Web.Enrollment.EnrollmentOptions()), TimeProvider.System, NullLogger<NodeAdminService>.Instance,
            reauth: new AdminReauthenticator(Options.Create(new AuthOptions { AdminPassword = Password })),
            cache: _cache, agentBundles: bundles)
        { UpdateSettings = new AgentUpdateSettingsStore(Path.Combine(_root, "updates.json")) };
        _ctx.Services.AddSingleton<INodeStatusCache>(_cache);
        _ctx.Services.AddSingleton<IAgentOperationReferenceStore>(_store);
        _ctx.Services.AddSingleton(_runner);
        _ctx.Services.AddSingleton(bundles);
        _ctx.JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Theory]
    [InlineData(NodeState.Online, true)]
    [InlineData(NodeState.Degraded, true)]
    [InlineData(NodeState.Offline, false)]
    [InlineData(NodeState.PendingApproval, false)]
    [InlineData(NodeState.Incompatible, false)]
    [InlineData(NodeState.PendingTakeover, false)]
    [InlineData(NodeState.Revoked, false)]
    public void OnlyReachableNodesCanBeUpdated(NodeState state, bool allowed)
    {
        var node = _cache.Nodes[NodeId] with { State = state };
        Assert.Equal(allowed, _admin.AgentUpdateBlocker(node) is null);
    }

    [Fact]
    public void HelperCurrentBuildAndOpenUpdateGuardsRemainInEffect()
    {
        var node = _cache.Nodes[NodeId];
        Assert.Contains("update helper", _admin.AgentUpdateBlocker(node with { Capabilities = node.Capabilities! with { Features = [] } })!, StringComparison.Ordinal);
        Assert.Contains("already runs", _admin.AgentUpdateBlocker(node with { AgentVersion = ProductVersion.Controller })!, StringComparison.Ordinal);
        Assert.Contains("already running", _admin.AgentUpdateBlocker(node with { OpenOperations = [Operation(OperationStages.Downloading)] })!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DegradedNodeCanSubmitASignedUpdateWithSessionAndTrackIt()
    {
        var cut = Render();
        Assert.False(cut.Find("[data-testid=agent-update-start]").HasAttribute("disabled"));
        Assert.Empty(cut.FindAll("input[type=password]"));
        Assert.Contains("Updating does not clear the other health warnings.", cut.Find("[data-testid=agent-update-push]").TextContent, StringComparison.Ordinal);
        Assert.False(cut.Find("[data-testid=agent-update-manual]").HasAttribute("open"));

        // Update now asks first (changes.md 6.13): nothing is sent until the confirmation.
        cut.Find("[data-testid=agent-update-start]").Click();
        Assert.Equal("true", cut.Find("[data-testid=agent-update-confirm]").GetAttribute("data-open"));
        Assert.Contains("compute-1", cut.Find("[data-testid=agent-update-confirm]").TextContent, StringComparison.Ordinal);
        Assert.Null(_client.Request);
        cut.Find("[data-testid=agent-update-confirm-confirm]").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=agent-update-running]")));
        Assert.NotNull(_client.Request);
        Assert.NotEmpty(_client.Request.Signature);
        Assert.Equal("node-uid", AgentUpdateOrder.Parse(_client.Request.Order)!.NodeUid);
        Assert.Equal(_client.Request.OperationId, Assert.Single(await _store.ListOpenAsync(Ct)).OperationId);
        Assert.DoesNotContain(Password, cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AutomaticUpdatesUseTheSameDegradedNodeEligibility()
    {
        _admin.UpdateSettings!.SetAutomatic(true);
        var updater = new AgentAutoUpdater(_admin, _runner, TimeProvider.System, NullLogger<AgentAutoUpdater>.Instance);
        Assert.Equal(NodeId, await updater.TickAsync(TestContext.Current.CancellationToken));
        Assert.NotNull(_client.Request);
    }

    [Fact]
    public async Task ProgressSurvivesPageReloadAndOnlyVerifiesTheReportedBuild()
    {
        await _store.AddAsync(Reference(), Ct);
        _cache.Nodes[NodeId] = _cache.Nodes[NodeId] with { OpenOperations = [Operation(OperationStages.Downloading)] };
        var cut = Render();
        Assert.Contains("Downloading", cut.Find("[data-testid=agent-update-running]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Download", cut.Find("[aria-current=step]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=agent-update-start]"));

        _cache.Nodes[NodeId] = _cache.Nodes[NodeId] with { OpenOperations = [Operation(OperationStages.Dispatched)] };
        cut.Render(p => p.Add(x => x.Row, Row()));
        Assert.Contains("Installing", cut.Find("[data-testid=agent-update-running]").TextContent, StringComparison.Ordinal);

        _cache.Nodes[NodeId] = _cache.Nodes[NodeId] with { State = NodeState.Offline, OpenOperations = [] };
        cut.Dispose();
        cut = Render();
        Assert.Contains("reconnect", cut.Find("[data-testid=agent-update-running]").TextContent, StringComparison.Ordinal);
        Assert.Contains("op-update", cut.Find("[data-testid=agent-update-operations]").ParentElement!.TextContent, StringComparison.Ordinal);

        await _store.CloseAsync("op-update", AgentOperationOutcome.Succeeded, null, ct: Ct);
        _cache.Nodes[NodeId] = _cache.Nodes[NodeId] with { State = NodeState.Degraded };
        cut.Render(p => p.Add(x => x.Row, Row()));
        Assert.Empty(cut.FindAll("[data-testid=agent-update-complete]"));
        _cache.Nodes[NodeId] = _cache.Nodes[NodeId] with { AgentVersion = ProductVersion.Controller };
        cut.Render(p => p.Add(x => x.Row, Row()));
        cut.WaitForAssertion(() => Assert.Contains("Agent build verified", cut.Find("[data-testid=agent-update-complete]").TextContent, StringComparison.Ordinal));
        Assert.Contains("Build verified", cut.Find("[aria-current=step]").TextContent, StringComparison.Ordinal);
        Assert.Contains("compute-1 is still Degraded for another reason.", cut.Find("[data-testid=agent-update-health-remaining]").TextContent, StringComparison.Ordinal);
        Assert.Equal("nodes/compute-1#node-attention-title", cut.Find("[data-testid=agent-update-health-remaining] a").GetAttribute("href"));
        var module = _ctx.JSInterop.SetupModule("./interop.js");
        module.SetupVoid("showNodeHealth").SetVoidResult();
        cut.Find("[data-testid=agent-update-health-remaining] a").Click();
        Assert.Single(module.Invocations["showNodeHealth"]);
        Assert.Equal(NodeState.Degraded, _cache.Nodes[NodeId].State);

        _cache.Nodes[NodeId] = _cache.Nodes[NodeId] with { State = NodeState.Online, Reasons = [] };
        cut.Render(p => p.Add(x => x.Row, Row()));
        Assert.NotEmpty(cut.FindAll("[data-testid=agent-update-complete]"));
        Assert.Empty(cut.FindAll("[data-testid=agent-update-health-remaining]"));
    }

    [Fact]
    public async Task FailureShowsItsReasonAndAllowsRetryButOldNodeIdentityDoesNotLeak()
    {
        await _store.AddAsync(Reference(), Ct);
        await _store.CloseAsync("op-update", AgentOperationOutcome.Failed, "installer rolled back", ct: Ct);
        var cut = Render();
        cut.WaitForAssertion(() => Assert.Contains("installer rolled back", cut.Find("[data-testid=agent-update-result]").TextContent, StringComparison.Ordinal));
        Assert.Contains("Retry update", cut.Find("[data-testid=agent-update-start]").TextContent, StringComparison.Ordinal);
        _nodes.Records[NodeId] = _nodes.Records[NodeId] with { Uid = "new-identity" };
        cut.Render(p => p.Add(x => x.Row, Row()));
        Assert.Empty(cut.FindAll("[data-testid=agent-update-result]"));
    }

    [Fact]
    public async Task PreviousBuildsSuccessfulUpdateDoesNotBlockTheNextUpdate()
    {
        await _store.AddAsync(Reference() with { Target = "222222222222" }, Ct);
        await _store.CloseAsync("op-update", AgentOperationOutcome.Succeeded, null, ct: Ct);
        var cut = Render();
        Assert.Empty(cut.FindAll("[data-testid=agent-update-running]"));
        Assert.Contains("Update agent…", cut.Find("[data-testid=agent-update-start]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void UnreadableProgressIsVisibleInsteadOfCrashingThePanel()
    {
        File.WriteAllText(Path.Combine(_root, AgentOperationReferenceDocument.FileName), "invalid json");
        var cut = Render();
        cut.WaitForAssertion(() => Assert.Contains("Could not read", cut.Find("[data-testid=agent-update-progress-error]").TextContent, StringComparison.Ordinal));
    }

    // ---------- Option C (actions package, phase 6): asks first, open lines by hand, the outcome in words ----------

    [Fact]
    public void C_UpdateNow_AsksFirst_ThenSends_AndSaysItInTheToneOfTheOutcome()
    {
        var cut = RenderC();
        Assert.Empty(cut.FindAll("section")); // the body of the node's "Agent outdated" reason: no heading of its own
        Assert.NotEmpty(cut.FindAll("[data-testid=agent-update] .c-row"));
        // "Update by hand" is folded beside the Update button (one row), once, with its commands inside.
        var manual = Assert.Single(cut.FindAll("[data-testid=agent-update-manual]"));
        Assert.Equal("details", manual.TagName, ignoreCase: true);
        Assert.False(manual.HasAttribute("open"));
        Assert.Same(cut.Find("[data-testid=agent-update-start]").ParentElement, manual.ParentElement);
        Assert.NotEmpty(manual.QuerySelector("[data-testid=agent-update-commands]")!.TextContent);
        cut.ClickAt("[data-testid=agent-update-start]");
        var dialog = cut.Find("[data-testid=agent-update-confirm]");
        Assert.Contains("c-dlg", dialog.ClassName, StringComparison.Ordinal);
        Assert.Equal("true", dialog.GetAttribute("data-open"));
        Assert.Equal("Update compute-1", cut.Find("[data-testid=agent-update-confirm-confirm]").TextContent.Trim());
        Assert.Contains("Download, Install, Reconnect, Build verified", dialog.TextContent, StringComparison.Ordinal);
        Assert.Null(_client.Request);

        cut.ClickAt("[data-testid=agent-update-confirm-confirm]");
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=agent-update-running]")));
        Assert.NotNull(_client.Request);
        Assert.Contains("c-ok", cut.Find("[data-testid=agent-update-message]").ClassName, StringComparison.Ordinal);
    }

    [Fact]
    public void C_UpdateByHand_IsOpen_WhenTheAgentCannotBeUpdatedFromHere()
    {
        var node = _cache.Nodes[NodeId];
        _cache.Nodes[NodeId] = node with { Capabilities = node.Capabilities! with { Features = [] } };

        var c = RenderC();
        Assert.Contains("update helper", c.Find("[data-testid=agent-update-blocker]").TextContent, StringComparison.Ordinal);
        Assert.Equal("true", c.Find("[data-testid=agent-update-manual]").GetAttribute("data-open"));
        Assert.NotEmpty(c.Find("[data-testid=agent-update-commands]").TextContent);
        Assert.Equal("Cannot be updated from here", c.Find("[data-testid=agent-update-start-off-why]").TextContent);
        Assert.Empty(c.FindAll("[data-testid=agent-update-start]"));

        // Without a scope the panel draws the same thing (phase 8 removed the old look).
        var bare = Render();
        Assert.Equal("true", bare.Find("[data-testid=agent-update-manual]").GetAttribute("data-open"));
        Assert.Empty(bare.FindAll("[data-testid=agent-update-start]"));
    }

    [Fact]
    public async Task C_AFailedUpdate_SaysUpdateEndedFailed_WithItsCause_NotTheRawRecord()
    {
        await _store.AddAsync(Reference(), Ct);
        await _store.CloseAsync("op-update", AgentOperationOutcome.Failed, "installer rolled back", ct: Ct);
        var cut = RenderC();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=agent-update-result]")));
        string text = cut.Find("[data-testid=agent-update-result]").TextContent;
        // Owner's answer 1 on phase 6: the end state is named "Update ended: Failed", then the cause and the next step.
        Assert.Equal("Update ended: Failed", cut.Find("[data-testid=agent-update-result] .c-ct").TextContent.Trim());
        Assert.Contains("compute-1 still runs agent", text, StringComparison.Ordinal);
        Assert.Contains("installer rolled back. Check the node's operations before retrying.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Failed:", text, StringComparison.Ordinal);
        Assert.Contains("Retry update", cut.Find("[data-testid=agent-update-start]").TextContent, StringComparison.Ordinal);
        Assert.Equal("The agent update was cancelled", AgentUpdatePanel.EndedTitle(Reference() with { Outcome = AgentOperationOutcome.Cancelled }));
    }

    [Fact]
    public void Callout_ListsTheOutdatedAgentsOnArrival_WithOrWithoutAScope()
    {
        // Without a scope the callout draws option C's one "Agents" line too, and nothing else (no second list).
        var bare = _ctx.Render<AgentUpdatesCallout>(p => p.Add(x => x.Admin, _admin).Add(x => x.Caller, Caller));
        Assert.Empty(bare.FindAll("details"));
        var line = Assert.Single(bare.FindAll("[data-testid=agent-updates]"));
        Assert.Equal("agent-updates-c", line.ClassName);
        Assert.Single(bare.FindAll("[data-testid=agent-updates-compute-1]"));
        Assert.Contains("It can be updated from here.", bare.Find("[data-testid=agent-updates-compute-1]").TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("else if", bare.Markup, StringComparison.Ordinal);

        var c = RenderCallout();
        Assert.Empty(c.FindAll("details"));
        Assert.Equal("1 outdated", c.Find("[data-testid=agent-updates-title]").TextContent.Trim());
        Assert.Contains("runs 1.0.0", c.Find("[data-testid=agent-updates-compute-1]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Off", c.Find("[data-testid=agent-updates-automatic-state]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Callout_UpdateAll_AsksFirst_ListingTheNodesAndThatEachAgentRestarts()
    {
        var cut = RenderCallout();
        cut.ClickAt("[data-testid=agent-updates-all]");
        var dialog = cut.Find("[data-testid=agent-updates-confirm-all]");
        Assert.Equal("true", dialog.GetAttribute("data-open"));
        Assert.Equal("Update the agent on 1 node?", dialog.QuerySelector("h2")!.TextContent);
        Assert.Contains("Each agent restarts", dialog.TextContent, StringComparison.Ordinal);
        Assert.Contains("Yes", cut.Find("[data-testid=agent-updates-confirm-compute-1]").TextContent, StringComparison.Ordinal);
        Assert.Null(_client.Request);

        cut.ClickAt("[data-testid=agent-updates-confirm-all-cancel]");
        Assert.Null(_client.Request);

        cut.ClickAt("[data-testid=agent-updates-all]");
        cut.ClickAt("[data-testid=agent-updates-confirm-all-confirm]");
        cut.WaitForAssertion(() => Assert.Contains("1 agent update sent", cut.Find("[data-testid=agent-updates-message]").TextContent, StringComparison.Ordinal));
        Assert.NotNull(_client.Request);
        Assert.Contains("c-ok", cut.Find("[data-testid=agent-updates-message]").ClassName, StringComparison.Ordinal);
    }

    [Fact]
    public void Callout_TheAutoUpdateSwitch_AsksFirst_NamingTheNodesItWouldUpdateNow()
    {
        Outcome? reported = null;
        var cut = _ctx.Render<CScope>(p => p.AddChildContent<AgentUpdatesCallout>(c => c
            .Add(x => x.Admin, _admin).Add(x => x.Caller, Caller).Add(x => x.OnOutcome, o => reported = o)));
        cut.ClickAt("[data-testid=agent-updates-automatic]");
        Assert.Contains("compute-1", cut.Find("[data-testid=agent-updates-confirm-automatic-now]").TextContent, StringComparison.Ordinal);
        Assert.Contains("one node at a time", cut.Find("[data-testid=agent-updates-confirm-automatic]").TextContent, StringComparison.Ordinal);
        cut.ClickAt("[data-testid=agent-updates-confirm-automatic-cancel]");
        Assert.False(_admin.UpdateSettings!.Automatic);
        Assert.Null(reported);

        cut.ClickAt("[data-testid=agent-updates-automatic]");
        cut.ClickAt("[data-testid=agent-updates-confirm-automatic-confirm]");
        cut.WaitForAssertion(() => Assert.True(_admin.UpdateSettings!.Automatic));
        Assert.Equal(Outcome.Ok("Automatic agent updates are on."), reported);
        Assert.Empty(cut.FindAll("[data-testid=agent-updates-message]")); // the page says it
        cut.WaitForAssertion(() => Assert.Equal("Turn off…", cut.Find("[data-testid=agent-updates-automatic]").TextContent.Trim()));
    }

    [Fact]
    public void Callout_UpdateOutcome_TakesTheToneOfTheResult()
    {
        AgentUpdateStartResult Sent(string id) => new(id, "op", "1.0.0", "2.0.0");
        Assert.Equal(Tone.Ready, AgentUpdatesCallout.UpdateOutcome(new([Sent("a")], new Dictionary<string, string>())).Tone);
        var partly = AgentUpdatesCallout.UpdateOutcome(new([Sent("a")], new Dictionary<string, string> { ["b"] = "An update is already running." }));
        Assert.Equal(Tone.Busy, partly.Tone);
        Assert.Contains("Not sent: b: An update is already running.", partly.Text, StringComparison.Ordinal);
        Assert.Equal(Tone.Failed, AgentUpdatesCallout.UpdateOutcome(new([], new Dictionary<string, string> { ["b"] = "x" })).Tone);
    }

    private IRenderedComponent<CScope> RenderC() => _ctx.Render<CScope>(p => p.AddChildContent<AgentUpdatePanel>(c => c
        .Add(x => x.Row, Row()).Add(x => x.Admin, _admin).Add(x => x.Caller, Caller)));

    private IRenderedComponent<CScope> RenderCallout() => _ctx.Render<CScope>(p => p.AddChildContent<AgentUpdatesCallout>(c => c
        .Add(x => x.Admin, _admin).Add(x => x.Caller, Caller)));

    private Nodes.NodeRow Row() => Nodes.Merge(_nodes.Records[NodeId], _cache.Nodes[NodeId], []);
    private IRenderedComponent<AgentUpdatePanel> Render() => _ctx.Render<AgentUpdatePanel>(p => p
        .Add(x => x.Row, Row()).Add(x => x.Admin, _admin).Add(x => x.Caller, Caller));
    private static NodeOperationSummary Operation(string stage) => new("op-update", OperationKinds.AgentUpdate,
        ProductVersion.RevisionOf(ProductVersion.Controller)!, OperationState.Running, stage, Now);
    private static AgentOperationReference Reference() => new()
    {
        OperationId = "op-update", NodeId = NodeId, NodeUid = "node-uid", Action = OperationKinds.AgentUpdate,
        Target = ProductVersion.RevisionOf(ProductVersion.Controller)!, PayloadDigest = "digest",
        IssuedAt = Now, ExpiresAt = Now.AddHours(1),
    };

    public class UpdateClient : DispatchProxy
    {
        internal AgentUpdateRequest? Request { get; private set; }
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name != nameof(IAgentClient.UpdateAgentAsync)) throw new NotSupportedException(targetMethod?.Name);
            Request = (AgentUpdateRequest)args![0]!;
            return Task.FromResult(new OperationStatus
            {
                Id = Request.OperationId, Kind = OperationKinds.AgentUpdate, Target = Request.Version,
                PayloadDigest = AgentPayloadDigest.Compute(Request, typeof(AgentUpdateRequest)), State = OperationState.Running,
                StartedAt = Now,
            });
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _ctx.DisposeAsync();
        _guard.Dispose();
        _store.Dispose();
        Directory.Delete(_root, recursive: true);
    }
}
