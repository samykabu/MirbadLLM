using System.Reflection;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Agents;
using MirbadLLM.Orchestration.Audit;
using MirbadLLM.Orchestration.Multinode;
using MirbadLLM.Pki;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707, CA2000, xUnit1051 // underscore test names; the context owns the services it is given; the real services take no test token.

/// <summary>
/// The node page rebuilt in option C (phase 6, changes.md 6.10 to 6.25), over the real node admin service, registries and
/// audit log of <see cref="NodesPageFullTests"/>: the object bar on every tab, why the node needs you, a failed reading,
/// the history filter, Unused model files, the pending node's page and the outcome's tone.
/// </summary>
public sealed partial class NodesPageFullTests
{
    [Fact]
    public async Task Detail_TheBar_HoldsEveryReason_TheActions_RevokesCondition_AndTheCertificate_OnEveryTab()
    {
        Setup();
        await Nodes.UpsertAsync(Approved("pc-office") with { CertNotAfter = _time.GetUtcNow().AddDays(40) });
        await Models.UpsertAsync(Placed("qwen", "pc-office"));
        await Models.UpsertAsync(Placed("gemma", "pc-office"));
        _cache.Set(Live("pc-office", NodeState.Degraded) with
        {
            Reasons = ["The models volume has 3.3 % free (below 5 %).", "placed_gpu_missing: model 'qwen' is placed on GPU(s) GPU-zz, which the node no longer reports; its start is refused until its GPUs are selected again."],
            CertNotAfter = _time.GetUtcNow().AddDays(40),
        });

        var cut = RenderDetail("pc-office");

        // Services is left out: its body (NodeServices) needs the host services this harness does not register.
        foreach (string tab in new[] { "overview", "gpus", "operations", "settings" })
        {
            cut.ClickAt($"[data-testid=node-tabs-tab-{tab}]");
            Assert.Equal("The models volume has 3.3 % free · qwen is placed on a GPU the node no longer reports", Text(cut, "node-state-reason"));
            Assert.NotNull(cut.Find("[data-testid=node-drain-pc-office]"));
            Assert.NotNull(cut.Find("[data-testid=node-rekey-pc-office]"));
            Assert.NotNull(cut.Find("[data-testid=node-revoke-pc-office]"));
            Assert.Equal("also unplaces its 2 models", Text(cut, "node-revoke-condition-pc-office"));
            Assert.EndsWith("· 40 d", Text(cut, "node-fact-cert"), StringComparison.Ordinal);
            Assert.Equal(NodeDetail.ShortFingerprint((await Nodes.GetAsync("pc-office"))!.CertSpkiSha256), cut.Find("[data-testid=node-fact-key] b").TextContent);
        }

        // Overview: the reasons in full, without the master's code word, each with its action (changes.md 6.2).
        cut.ClickAt("[data-testid=node-tabs-tab-overview]");
        Assert.DoesNotContain("placed_gpu_missing", cut.Find("[data-testid=node-attention]").TextContent, StringComparison.Ordinal);
        Assert.Equal(ObjectLinks.ModelPlacement("qwen"), cut.Find("[data-testid=node-reason-placement]").GetAttribute("href"));
        // Revoke stays in Settings too (changes.md 6.11).
        cut.ClickAt("[data-testid=node-tabs-tab-settings]");
        Assert.Contains("Its 2 models must be stopped and unplaced first", Text(cut, "node-danger-zone"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Detail_WhyItIsDegraded_IsTheFirstCard_AndTheAgentUpdateIsTheBodyOfItsReason()
    {
        Setup();
        await Nodes.UpsertAsync(Approved("pc-office"));
        _cache.Set(Live("pc-office", NodeState.Degraded) with
        {
            AgentVersion = "1.0.0+111111111111",
            Reasons = ["The models volume has 3.3 % free (below 5 %)."],
        });

        var cut = RenderDetail("pc-office");

        var cards = cut.FindAll("[data-testid=node-tabs-panel] .c-card");
        Assert.Equal("node-attention", cards[0].GetAttribute("data-testid")); // first in the page at every width (FL-11)
        Assert.Equal("Why pc-office is Degraded", cards[0].QuerySelector("h2")!.TextContent);
        var agent = cut.Find("[data-testid=node-reason-agent]");
        Assert.Contains("Agent from another build", agent.TextContent, StringComparison.Ordinal);
        Assert.NotNull(agent.QuerySelector("[data-testid=agent-update]"));
        Assert.Single(cut.FindAll("[data-testid=agent-update]"));
    }

    [Fact]
    public async Task Detail_AFailedReading_KeepsTheLastFigures_AndTheStampKeepsTheirTime()
    {
        Setup();
        await Nodes.UpsertAsync(Approved("pc-office") with { DisplayName = "Office PC" });
        _cache.Set(Live("pc-office", NodeState.Online));
        var flaky = new FlakyNodeRegistry(Nodes);
        _ctx.Services.AddSingleton<INodeRegistry>(flaky);
        var live = new LiveDataService(_ctx.Services, _time);
        _ctx.Services.AddSingleton(live);

        var cut = RenderDetail("pc-office");
        string readAt = cut.Find("[data-testid=node-updated]").GetAttribute("data-live-at")!;
        Assert.Empty(cut.FindAll("[data-testid=node-error]"));

        flaky.Fail = true;
        _time.Advance(TimeSpan.FromSeconds(30));
        await cut.InvokeAsync(() => live.RefreshAsync());

        // The cause in plain words, the last reading still on screen, the stamp at the time of that reading (D-18).
        cut.WaitForAssertion(() => Assert.Equal("pc-office was not read: the master could not read its node registry.", cut.Find("[data-testid=node-error] .c-ct").TextContent), Wait);
        Assert.Equal(readAt, cut.Find("[data-testid=node-updated]").GetAttribute("data-live-at"));
        Assert.StartsWith("reading from ", Text(cut, "node-read-from"), StringComparison.Ordinal);
        Assert.Equal("Office PC", Text(cut, "node-display-name"));
        Assert.DoesNotContain("registry is down", cut.Markup, StringComparison.Ordinal); // never the exception's text (XC-05)

        flaky.Fail = false;
        cut.ClickAt("[data-testid=node-read-again]");
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=node-error]")), Wait);
        Assert.NotEqual(readAt, cut.Find("[data-testid=node-updated]").GetAttribute("data-live-at"));
        await live.DisposeAsync();
    }

    [Fact]
    public async Task Detail_History_IsFilteredInTheViewersOwnView_SaysWhatItHides_AndAnOldClearHidesNothing()
    {
        Setup();
        await Nodes.UpsertAsync(Approved("pc-office"));
        await Admin.SetDrainingAsync("pc-office", true, TestCaller);
        _time.Advance(TimeSpan.FromMinutes(1));
        // The earlier page's "Clear history" marker hid the lines before it from every admin; it hides nothing now.
        await Audit.WriteAsync(new AuditRecord { Time = _time.GetUtcNow(), Actor = TestCaller.Actor, NodeId = "pc-office", Action = NodeDetail.HistoryClearMarker, Result = AuditResults.Succeeded });
        _time.Advance(TimeSpan.FromMinutes(1));
        await Audit.WriteAsync(new AuditRecord { Time = _time.GetUtcNow(), Actor = "api:192.0.2.7", NodeId = "pc-office", Action = AuditActions.ModelMove, ModelId = "qwen", Result = AuditResults.Refused, ErrorCode = "node_draining" });
        _time.Advance(TimeSpan.FromMinutes(1));
        Navigate("nodes/pc-office?tab=operations");

        var cut = RenderDetail("pc-office");
        int lines = (await Audit.ReadAsync(new AuditQuery { NodeId = "pc-office" })).Count;

        Assert.Equal(["model.move", "node.drain"], cut.FindAll("[data-testid=node-audit-row]").Select(r => r.GetAttribute("data-action")).ToArray());
        Assert.Contains("API 192.0.2.7", cut.FindAll("[data-testid=node-audit-row]")[0].TextContent, StringComparison.Ordinal);
        Assert.Contains("node_draining", cut.FindAll("[data-testid=node-audit-row]")[0].TextContent, StringComparison.Ordinal);
        Assert.Equal(ObjectLinks.Model("qwen"), cut.FindAll("[data-testid=node-audit-row]")[0].QuerySelector("a")!.GetAttribute("href"));

        cut.ClickAt("[data-testid=node-history-failed]");
        Assert.Equal(["model.move"], cut.FindAll("[data-testid=node-audit-row]").Select(r => r.GetAttribute("data-action")).ToArray());
        Assert.Equal("1 line hidden by your filter", Text(cut, "node-history-hidden"));
        cut.ClickAt("[data-testid=node-history-show-all]");
        Assert.Equal(2, cut.FindAll("[data-testid=node-audit-row]").Count);
        Assert.Empty(cut.FindAll("[data-testid=node-history-hidden]"));
        // A filter writes nothing: the other admins see every line.
        Assert.Equal(lines, (await Audit.ReadAsync(new AuditQuery { NodeId = "pc-office" })).Count);
    }

    [Fact]
    public async Task Detail_UnusedModelFiles_AsksForTheTypedId_ThenSaysWhatEachFolderBecame()
    {
        Setup();
        string root = UnusedFoldersRoot();
        await Nodes.UpsertAsync(Approved("pc-office"));
        await Models.UpsertAsync(Placed("qwen", "pc-office") with { ModelPath = "in-use" });
        _cache.Set(Live("pc-office", NodeState.Online));
        RegisterFolders(root);

        var cut = RenderDetail("pc-office");
        cut.ClickAt("[data-testid=node-unused-open]");

        // Nothing is deleted on opening: a scan, the folders no model refers to, the confirm off with why.
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=node-unused-list]")), Wait);
        Assert.NotNull(cut.Find("[data-testid=node-unused-tick-old-7b]"));
        Assert.NotNull(cut.Find("[data-testid=node-unused-tick-locked]"));
        Assert.Empty(cut.FindAll("[data-testid=node-unused-tick-in-use]"));
        Assert.Equal("Off until a folder is ticked", Text(cut, "node-unused-why"));
        await cut.InvokeAsync(() => cut.Find("[data-testid=node-unused-all]").Change(true));
        Assert.Contains("Deleting is permanent: 2 folders", Text(cut, "node-unused-warning"), StringComparison.Ordinal);
        Assert.Equal("Off until pc-office is typed", Text(cut, "node-unused-why"));
        InputAt(cut, "[data-testid=node-unused-typed]", "pc-offic");
        Assert.NotNull(cut.Find("[data-testid=node-unused-confirm]").GetAttribute("disabled"));
        Assert.True(Directory.Exists(Path.Combine(root, "old-7b")));

        InputAt(cut, "[data-testid=node-unused-typed]", "pc-office");
        Assert.Contains("c-btn--confirm-danger", cut.Find("[data-testid=node-unused-confirm]").ClassName, StringComparison.Ordinal);
        cut.ClickAt("[data-testid=node-unused-confirm]");

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=node-unused-results]")), Wait);
        Assert.Equal("1 of 2 folders deleted · 0.5 GiB freed", cut.Find("[data-testid=node-unused-result] .c-ct").TextContent);
        Assert.Contains("Deleted", Text(cut, "node-unused-result-old-7b"), StringComparison.Ordinal);
        Assert.Contains("0.5 GiB freed", Text(cut, "node-unused-result-old-7b"), StringComparison.Ordinal);
        Assert.Contains("Not deleted", Text(cut, "node-unused-result-locked"), StringComparison.Ordinal);
        Assert.Contains("pc-office could not delete every file in it", Text(cut, "node-unused-result-locked"), StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(root, "old-7b")));
        Assert.True(Directory.Exists(Path.Combine(root, "in-use")));
    }

    [Fact]
    public async Task Detail_UnusedModelFiles_WithoutAdminLogin_DeletesNothing_AndSaysWhy()
    {
        Setup(loginEnabled: false);
        string root = UnusedFoldersRoot();
        await Nodes.UpsertAsync(Approved("pc-office"));
        _cache.Set(Live("pc-office", NodeState.Online));
        RegisterFolders(root);

        var cut = RenderDetail("pc-office");
        cut.ClickAt("[data-testid=node-unused-open]");
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=node-unused-list]")), Wait);
        await cut.InvokeAsync(() => cut.Find("[data-testid=node-unused-all]").Change(true));
        InputAt(cut, "[data-testid=node-unused-typed]", "pc-office");

        Assert.Equal("Needs admin login: off", Text(cut, "node-unused-why"));
        Assert.NotNull(cut.Find("[data-testid=node-unused-login-off]"));
        Assert.NotNull(cut.Find("[data-testid=node-unused-confirm]").GetAttribute("disabled"));
        Assert.True(Directory.Exists(Path.Combine(root, "old-7b")));
    }

    [Fact]
    public async Task Detail_AnActionsResult_TakesItsTone_AndAnUnsavedSettingSurvivesIt()
    {
        Setup();
        await Nodes.UpsertAsync(Approved("pc-office"));
        _cache.Set(Live("pc-office", NodeState.Online) with { Capabilities = PcCaps() });
        Navigate("nodes/pc-office?tab=settings");
        var cut = RenderDetail("pc-office");

        InputAt(cut, "[data-testid=node-settings-name]", "Office workstation");
        cut.ClickAt("[data-testid=node-drain-pc-office]");
        cut.ClickAt("[data-testid=node-drain-confirm]");

        // A drain is done with a caveat (running models keep serving): the warning tone, not the green one (FL-09).
        cut.WaitForAssertion(() => Assert.Contains("c-callout--warn", cut.Find("[data-testid=node-status]").ClassName, StringComparison.Ordinal), Wait);
        Assert.True((await Nodes.GetAsync("pc-office"))!.Draining);
        // The edit was not thrown away by the drain (missed 22).
        Assert.Equal("Office workstation", cut.Find("[data-testid=node-settings-name]").GetAttribute("value"));
        Assert.NotNull(cut.Find("[data-testid=node-settings-dirty]"));
    }

    [Fact]
    public async Task Detail_ThePendingNodesPage_ShowsWhatItSent_TheTwoDecisions_AndTheTabsAfterApproval()
    {
        Setup();
        string pin = await PendingAsync("pc-office");
        var cut = RenderDetail("pc-office");

        Assert.Empty(cut.FindAll("[data-testid=node-tabs-list]"));
        Assert.Equal(Spki.ToDisplayFingerprint(pin), Text(cut, "node-pending-facts-fingerprint"));
        Assert.Equal(AgentIp, Text(cut, "node-pending-facts-from"));
        Assert.NotNull(cut.Find("[data-testid=node-reject-pc-office]"));
        Assert.Empty(cut.FindAll("[data-testid=node-drain-pc-office]"));

        cut.ClickAt("[data-testid=node-approve-open]");
        cut.ClickAt("[data-testid=node-approve-confirm]");

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=node-tabs-list]")), Wait);
        Assert.Equal(ObjectLinks.AddModelOn("pc-office"), cut.Find("[data-testid=node-status-add-model]").GetAttribute("href"));
    }

    [Fact]
    public async Task Detail_TheGpuTable_SaysWhatANewModelCanGet_AndWhichModelsArePlacedOnEachGpu()
    {
        Setup();
        await Nodes.UpsertAsync(Approved("pc-office") with { GpuReserveGiB = new Dictionary<string, double> { ["GPU-b"] = 1 } });
        await Models.UpsertAsync(Placed("qwen", "pc-office") with { Placement = new ModelPlacement("pc-office", GpuUuids: ["GPU-b"]) });
        _cache.Set(Live("pc-office", NodeState.Online) with
        {
            Memory = new NodeMemorySnapshot
            {
                Model = MemoryModel.Discrete,
                HostTotalGiB = 64,
                HostAvailableGiB = 40,
                Gpus = [new GpuMemorySnapshot(0, "GPU-a", 16, 4, 12), new GpuMemorySnapshot(1, "GPU-b", 16, 14.6, 1.4)],
            },
            Runtimes = [new NodeModelRuntime { ModelId = "qwen", NodeId = "pc-office", State = ModelState.Failed }],
        });
        Navigate("nodes/pc-office?tab=gpus");

        var cut = RenderDetail("pc-office");

        Assert.Equal("12.0", Text(cut, "node-gpu-0-new"));
        Assert.Equal("0.4", Text(cut, "node-gpu-1-new"));
        Assert.Equal("none", Text(cut, "node-gpu-0-models"));
        Assert.Contains("qwen", Text(cut, "node-gpu-1-models"), StringComparison.Ordinal);
        Assert.Contains("Failed", Text(cut, "node-gpu-1-models"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("The models volume has 3.3 % free (below 5 %).", "The models volume has 3.3 % free")]
    [InlineData("Clock skew of 41 s between the master and the agent (more than 30 s).", "Clock skew of 41 s between the master and the agent")]
    [InlineData("hostd unavailable.", "hostd unavailable")]
    [InlineData("placed_gpu_missing: model 'fake-speech' is placed on GPU(s) GPU-1, which the node no longer reports; its start is refused.", "fake-speech is placed on a GPU the node no longer reports")]
    [InlineData("Last error: connection refused", "Last error: connection refused")]
    public void ShortReason_IsTheFirstClause_WithoutTheCodeWord(string reason, string expected) =>
        Assert.Equal(expected, NodeDetail.ShortReason(reason));

    [Fact]
    public void ReasonText_SaysTheMastersTimeStampInTheConsolesDateForm()
    {
        // NodeStatusCache keeps main's text ("u" stamps) for the API and MCP; the pages shorten the stamp (XC-09).
        string offline = NodeDetail.ReasonText("No contact for more than 15 s (last contact 2026-12-23 14:27:35Z).");
        string pending = NodeDetail.ReasonText("Last contact 2025-11-30 08:05:00Z.");

        Assert.Equal($"No contact for more than 15 s (last contact {MirbadLLM.Web.UiFormat.ShortDate(new DateTimeOffset(2026, 12, 23, 14, 27, 35, TimeSpan.Zero))}).", offline);
        Assert.Equal($"Last contact {MirbadLLM.Web.UiFormat.ShortDate(new DateTimeOffset(2025, 11, 30, 8, 5, 0, TimeSpan.Zero))}.", pending);
        Assert.DoesNotMatch(@"\d{4}-\d{2}-\d{2} \d{2}:\d{2}", offline);
        Assert.Equal("hostd unavailable.", NodeDetail.ReasonText("hostd unavailable."));
    }

    [Theory]
    [InlineData("", null)]
    [InlineData("sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef", null)]
    [InlineData("sha256:9f2c41d07ab", "Not a digest: after \"sha256:\" it needs 64 hex digits and this has 11.")]
    [InlineData("sha256:0123456789ABCDEF0123456789abcdef0123456789abcdef0123456789abcdef", "Not a digest: after \"sha256:\" only the digits 0-9 and the lower-case letters a-f.")]
    [InlineData("vllm/vllm-openai@sha256:abc", "Not a digest: it starts with \"sha256:\", then 64 lower-case hex digits.")]
    public void DigestError_IsTheMastersRule_SaidAsItIsTyped(string typed, string? expected) =>
        Assert.Equal(expected, NodeDetail.DigestError(typed));

    // ---------- Harness of the node page ----------

    private string UnusedFoldersRoot()
    {
        string root = Path.Combine(_root, "models");
        foreach (string folder in new[] { "old-7b", "locked", "in-use" })
        {
            Directory.CreateDirectory(Path.Combine(root, folder));
        }

        return root;
    }

    /// <summary>The node's model folders from a local root; deleting removes the folder, except "locked", which the agent fails.</summary>
    private void RegisterFolders(string root)
    {
        var client = DispatchProxy.Create<IAgentClient, FolderAgent>();
        ((FolderAgent)(object)client).Init(new LocalFoldersAgentClient(root), root);
        var clients = new LocalFoldersAgentClients(client);
        var options = Options.Create(new MirbadLLMOptions { DataPath = Path.Combine(_root, "ops") });
        _ctx.Services.AddSingleton(sp => new RemoteModelFolders(
            clients,
            new AgentOperationRunner(clients, new JsonAgentOperationReferenceStore(options, TimeProvider.System), Nodes, TimeProvider.System),
            Models));
    }

    /// <summary>An agent over a local folder root: the folder list (each 0.5 GiB) and the delete, as the real agent answers them.</summary>
    public class FolderAgent : DispatchProxy
    {
        private IAgentClient _inner = null!;
        private string _root = "";

        internal void Init(IAgentClient inner, string root)
        {
            _inner = inner;
            _root = root;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            ArgumentNullException.ThrowIfNull(targetMethod);
            switch (targetMethod.Name)
            {
                case nameof(IAgentClient.ListModelFoldersAsync):
                    var entries = _inner.ListModelFoldersAsync().GetAwaiter().GetResult();
                    return Task.FromResult<IReadOnlyList<ModelFolderEntry>>([.. entries.Select(e => e with { SizeBytes = 536_870_912 })]);
                case nameof(IAgentClient.DeleteModelFolderAsync):
                    string folder = (string)args![0]!;
                    var request = (FolderDeleteRequest)args[1]!;
                    bool locked = folder == "locked";
                    if (!locked)
                    {
                        Directory.Delete(Path.Combine(_root, folder), recursive: true);
                    }

                    return Task.FromResult(new OperationStatus
                    {
                        Id = request.OperationId,
                        Kind = OperationKinds.FolderDelete,
                        Target = folder,
                        PayloadDigest = "",
                        StartedAt = request.IssuedAt,
                        State = locked ? OperationState.Failed : OperationState.Succeeded,
                        Error = locked ? new AgentError { Code = ErrorCodes.InternalError, Message = "'locked' could not be fully deleted: The process cannot access the file." } : null,
                    });
                default:
                    return targetMethod.Invoke(_inner, args);
            }
        }
    }

    /// <summary>The real registry, whose reads of one node fail while <see cref="Fail"/> is set (a registry that does not answer).</summary>
    private sealed class FlakyNodeRegistry(INodeRegistry inner) : INodeRegistry
    {
        public bool Fail { get; set; }

        public Task<NodeRecord?> GetAsync(string id, CancellationToken ct = default) =>
            Fail ? throw new IOException("registry is down") : inner.GetAsync(id, ct);

        public Task<IReadOnlyList<NodeRecord>> ListAsync(CancellationToken ct = default) => inner.ListAsync(ct);

        public Task UpsertAsync(NodeRecord node, CancellationToken ct = default) => inner.UpsertAsync(node, ct);

        public Task<NodeRecord?> UpdateAsync(string id, Func<NodeRecord, NodeRecord> update, CancellationToken ct = default) => inner.UpdateAsync(id, update, ct);

        public Task<bool> RevokeAsync(string id, CancellationToken ct = default) => inner.RevokeAsync(id, ct);

        public Task<bool> DeleteAsync(string id, CancellationToken ct = default) => inner.DeleteAsync(id, ct);

        public Task<JoinTokenIssue> CreateJoinTokenAsync(string nodeId, TimeSpan lifetime, JoinTokenPurpose purpose, CancellationToken ct = default) =>
            inner.CreateJoinTokenAsync(nodeId, lifetime, purpose, ct);

        public Task<JoinTokenConsumption> TryConsumeJoinTokenAsync(string token, string nodeId, CancellationToken ct = default) =>
            inner.TryConsumeJoinTokenAsync(token, nodeId, ct);

        public Task<IReadOnlyList<JoinTokenRecord>> ListJoinTokensAsync(CancellationToken ct = default) => inner.ListJoinTokensAsync(ct);

        public Task<int> ExpireUnusedJoinTokensAsync(string nodeId, CancellationToken ct = default) => inner.ExpireUnusedJoinTokensAsync(nodeId, ct);

        public Task<int> PruneJoinTokensAsync(TimeSpan olderThan, CancellationToken ct = default) => inner.PruneJoinTokensAsync(olderThan, ct);
    }
}
