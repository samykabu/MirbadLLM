using System.Runtime.CompilerServices;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Core;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// bUnit tests for the minimal Nodes pages (MN-037, design §12.1): the <c>/nodes</c> list and the <c>/nodes/{id}</c>
/// Overview tab, rendered from a fake <see cref="INodeStatusCache"/> and <see cref="INodeRegistry"/>.
/// </summary>
public sealed class NodesPageTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 4, 12, 0, 0, TimeSpan.Zero);
    private const string Build = "1.0.0+78b39d2"; // the test rows' agent build: the same as the master's

    // ---------- Fakes ----------

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class MovingTime(DateTimeOffset start) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = start;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class FakeNodeStatusCache : INodeStatusCache
    {
        private readonly Lock _gate = new();
        private List<NodeLiveStatus> _nodes = [];
        private long _version;

        public long Version => Interlocked.Read(ref _version);

        public void Set(params NodeLiveStatus[] nodes)
        {
            lock (_gate)
            {
                _nodes = [.. nodes];
            }

            Interlocked.Increment(ref _version);
        }

        public IReadOnlyList<NodeLiveStatus> ListNodes()
        {
            lock (_gate)
            {
                return [.. _nodes];
            }
        }

        public NodeLiveStatus? GetNode(string nodeId) => ListNodes().FirstOrDefault(n => n.NodeId == nodeId);

        public NodeModelRuntime? GetRuntime(string modelId) => ListRuntimes().FirstOrDefault(r => r.ModelId == modelId);

        public IReadOnlyList<NodeModelRuntime> ListRuntimes(string? nodeId = null) =>
            ListNodes().Where(n => nodeId is null || n.NodeId == nodeId).SelectMany(n => n.Runtimes).ToList();

        public ServedModelRoute? ResolveServedName(string servedName) => null;

        public Task RefreshModelAsync(string modelId, CancellationToken ct = default) => Task.CompletedTask;

        public Task RefreshNodeAsync(string nodeId, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class FakeNodeRegistry(params NodeRecord[] nodes) : INodeRegistry
    {
        /// <summary>When set, the list read fails as a registry file that cannot be read does.</summary>
        public bool Fail { get; set; }

        public Task<IReadOnlyList<NodeRecord>> ListAsync(CancellationToken ct = default) =>
            Fail ? throw new IOException("disk gone") : Task.FromResult<IReadOnlyList<NodeRecord>>(nodes);

        public Task<NodeRecord?> GetAsync(string id, CancellationToken ct = default) => Task.FromResult(nodes.FirstOrDefault(n => n.Id == id));

        public Task UpsertAsync(NodeRecord node, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<NodeRecord?> UpdateAsync(string id, Func<NodeRecord, NodeRecord> update, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<bool> RevokeAsync(string id, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<bool> DeleteAsync(string id, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<JoinTokenIssue> CreateJoinTokenAsync(string nodeId, TimeSpan lifetime, JoinTokenPurpose purpose, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<JoinTokenConsumption> TryConsumeJoinTokenAsync(string token, string nodeId, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<JoinTokenRecord>> ListJoinTokensAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<JoinTokenRecord>>([]);
    }

    // ---------- Builders ----------

    private static NodeCapabilities Gb10Caps() => new()
    {
        Protocol = new ProtocolRange(1, 1),
        AgentVersion = "1.0.0+78b39d2",
        Os = new NodeOsInfo("linux", "Ubuntu 24.04 LTS", "6.11.0-nvidia"),
        Arch = "arm64",
        Cpu = new NodeCpuInfo(20, "Cortex-X925"),
        Memory = new NodeMemoryInfo(MemoryModel.Unified, 119.7),
        Gpus = [new GpuCapability { Index = 0, Uuid = "GPU-gb10", Name = "NVIDIA GB10", SharesHostMemory = true, ComputeCapability = "12.1" }],
        Runtimes = [new RuntimeCapability { Kind = RuntimeKind.Vllm, Delivery = LaunchDelivery.Container, Available = true }],
    };

    private static NodeCapabilities PcCaps() => new()
    {
        Protocol = new ProtocolRange(1, 2),
        AgentVersion = "1.1.0",
        Os = new NodeOsInfo("windows", "Windows 11 Pro"),
        Arch = "amd64",
        Memory = new NodeMemoryInfo(MemoryModel.Discrete, 64),
        Gpus =
        [
            new GpuCapability { Index = 0, Uuid = "GPU-a", Name = "NVIDIA GeForce RTX 4060 Ti", MemoryTotalGiB = 16 },
            new GpuCapability { Index = 1, Uuid = "GPU-b", Name = "NVIDIA GeForce RTX 4060 Ti", MemoryTotalGiB = 16 },
        ],
    };

    private static NodeLiveStatus Dgx(NodeState state = NodeState.Online, bool draining = false) => new()
    {
        NodeId = "dgx",
        NodeUid = "uid-dgx",
        DisplayName = "DGX Spark",
        Address = "https://127.0.0.1:9443",
        State = state,
        Draining = draining,
        LastContact = Now.AddSeconds(-12),
        AgentVersion = "1.0.0+78b39d2",
        AgentProtocol = new ProtocolRange(1, 1),
        SelectedProtocol = 1,
        Capabilities = Gb10Caps(),
        Memory = new NodeMemorySnapshot { Model = MemoryModel.Unified, HostTotalGiB = 119.7, HostAvailableGiB = 80.5 },
        Runtimes =
        [
            new NodeModelRuntime { ModelId = "qwen", NodeId = "dgx", State = ModelState.Ready },
            new NodeModelRuntime { ModelId = "gemma", NodeId = "dgx", State = ModelState.Stopped },
        ],
        OpenOperations =
        [
            new NodeOperationSummary("op-1", "model.start", "qwen", OperationState.Running, "pulling", Now.AddSeconds(-65)),
        ],
        CertNotAfter = Now.AddDays(92).AddHours(1),
        RotationStage = CertificateRotationStage.CsrReceived,
    };

    private static NodeLiveStatus Pc(NodeState state) => new()
    {
        NodeId = "pc-office",
        NodeUid = "uid-pc",
        DisplayName = "Office PC",
        Address = "https://192.0.2.40:9443",
        State = state,
        Reasons = state == NodeState.Incompatible ? ["No protocol version in common (agent 2–2, master 1–1)."] : ["GPU 1 is not answering."],
        LastContact = Now.AddMinutes(-4).AddSeconds(-5),
        AgentVersion = "2.0.0",
        AgentProtocol = new ProtocolRange(2, 2),
        Capabilities = PcCaps(),
        Memory = new NodeMemorySnapshot
        {
            Model = MemoryModel.Discrete,
            HostTotalGiB = 64,
            HostAvailableGiB = 40,
            Gpus = [new GpuMemorySnapshot(0, "GPU-a", 16, 4, 12), new GpuMemorySnapshot(1, "GPU-b", 16, null, null)],
        },
    };

    private static NodeRecord Record(string id, bool approved = true, bool revoked = false, string? displayName = null) => new()
    {
        Id = id,
        Uid = id + "-uid",
        DisplayName = displayName,
        Address = $"https://{id}.lan:9443",
        Approved = approved,
        Revoked = revoked,
    };

    private static (FakeNodeStatusCache Cache, FakeNodeRegistry Registry) Register(
        BunitContext ctx, IEnumerable<NodeLiveStatus> live, NodeRecord[]? records = null, IEnumerable<ModelDefinition>? models = null)
    {
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var cache = new FakeNodeStatusCache();
        cache.Set([.. live]);
        var registry = new FakeNodeRegistry(records ?? []);
        ctx.Services.AddSingleton<INodeStatusCache>(cache);
        ctx.Services.AddSingleton<INodeRegistry>(registry);
        ctx.Services.AddSingleton<IModelRegistry>(new FakeModelRegistry([.. models ?? []]));
        ctx.Services.AddSingleton<TimeProvider>(new FixedTime(Now));
        return (cache, registry);
    }

    private static ModelDefinition Placed(string id, string node, double budget = 20) =>
        new() { Id = id, ServedName = id, ModelPath = id, MemoryBudgetGiB = budget, Placement = new ModelPlacement(node) };

    private static string Text(IRenderedComponent<Nodes> cut, string testId) => cut.Find($"[data-testid={testId}]").TextContent.Trim();

    private static string Squash(string text) => System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " ").Trim();

    // ---------- List ----------

    [Fact]
    public void Merge_ReadsARawRotationErrorStoredBeforeXc05_InPlainWords()
    {
        // Owner answer 2 on phase 6: the stored record is not rewritten; the row (alert and its detail) reads it through FailureText.
        var record = Record("dgx") with
        {
            Rotation = new CertificateRotationRecord { RotationId = "r1", NodeUid = "dgx-uid", Stage = CertificateRotationStage.CsrReceived, Error = "Connection refused (127.0.0.1:9447)" },
        };

        var row = Nodes.Merge(record, live: null, models: null);

        Assert.Equal(
            "The last certificate rotation failed. The agent at 127.0.0.1:9447 refused the connection. Check that the agent runs on the node, then try again.",
            row.RotationError);
        Assert.Equal("agent busy", Nodes.Merge(record with { Rotation = record.Rotation! with { Error = "agent busy" } }, null, null).RotationError);
    }

    [Fact]
    public async Task ARowsModelCounts_AreThePlacedModelsInTheMastersStates_NotTheAgentsOwnList()
    {
        // XC-10, one count source (FleetStatus): the agent's list still holds a model that moved away ("old", Ready) and
        // says Stopped for gemma, which the master reads as Failed. The row counts the two models placed here as their
        // badges say them.
        await using var ctx = new BunitContext();
        var live = Dgx() with
        {
            Runtimes =
            [
                new NodeModelRuntime { ModelId = "qwen", NodeId = "dgx", State = ModelState.Ready },
                new NodeModelRuntime { ModelId = "old", NodeId = "dgx", State = ModelState.Ready },
                new NodeModelRuntime { ModelId = "gemma", NodeId = "dgx", State = ModelState.Stopped },
            ],
        };
        Register(ctx, [live], [Record("dgx")], [Placed("qwen", "dgx"), Placed("gemma", "dgx")]);
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("qwen", ModelState.Ready));
        runtime.SetStatus(new ModelStatus("gemma", ModelState.Failed));
        ctx.Services.AddSingleton<IModelRuntime>(runtime);

        var cut = ctx.Render<Nodes>();

        cut.WaitForAssertion(() => Assert.Equal("1 Ready of 2 placed", Squash(Text(cut, "nodes-models-count-dgx"))), TimeSpan.FromSeconds(10));
        Assert.Equal("1 model failed", Text(cut, "nodes-alert-models-dgx"));
        Assert.Equal("Failed", Text(cut, "nodes-model-state-dgx-gemma"));
        Assert.Equal("Ready", Text(cut, "nodes-model-state-dgx-qwen"));
    }

    [Fact]
    public async Task List_KeepsStateHeadroomModelsAndAlerts_TheNodeFactsLiveOnItsPage()
    {
        await using var ctx = new BunitContext();
        Register(ctx, [Dgx()], [Record("dgx")], [Placed("qwen", "dgx"), Placed("gemma", "dgx"), Placed("other", "pc-office")]);

        var cut = ctx.Render<Nodes>();

        var row = cut.Find("[data-testid=nodes-row-dgx]");
        Assert.Contains("DGX Spark", row.QuerySelector(".c-op-node")!.TextContent, StringComparison.Ordinal);
        Assert.Contains("dgx", row.QuerySelector(".c-op-node")!.TextContent, StringComparison.Ordinal);
        // The node cell: system, agent and the runtimes it can launch, one line each (coverage row 13).
        Assert.Equal("Ubuntu 24.04 LTS · arm64", Text(cut, "nodes-system-dgx"));
        Assert.Equal("vLLM", Text(cut, "nodes-runtimes-dgx"));
        Assert.Equal("nodes/dgx", cut.Find("[data-testid=nodes-open-dgx]").GetAttribute("href"));
        Assert.Equal("dgx", Text(cut, "nodes-open-dgx"));
        Assert.Equal("online", cut.Find("[data-testid=nodes-state-dgx]").GetAttribute("data-state"));

        // Memory, unified: the GiB a new model can get (free minus the 8 GiB reserve), then free of total and the reserve.
        Assert.Equal("72.5", Text(cut, "nodes-free-dgx"));
        Assert.Contains("80.5 free of 119.7 · 8.0 reserve", Squash(Text(cut, "nodes-memory-dgx")), StringComparison.Ordinal);
        Assert.Equal("img", cut.Find("[data-testid=nodes-ring-dgx]").GetAttribute("role"));
        Assert.Equal("Unified memory: 80.5 GiB free of 119.7 GiB", cut.Find("[data-testid=nodes-ring-dgx]").GetAttribute("aria-label"));
        Assert.NotNull(cut.Find("[data-testid=nodes-memory-dgx] .c-num"));
        Assert.Equal("1 Ready of 2 placed", Squash(Text(cut, "nodes-models-count-dgx")));
        // Each placed model's name opens that model's Overview (review XC-02: one destination per kind of link), and its
        // state is a word beside it, never a colour alone (FL-06).
        Assert.Equal(["models/gemma/overview", "models/qwen/overview"],
            cut.FindAll("[data-testid=nodes-models-dgx] a").Select(a => a.GetAttribute("href")).Order().ToArray());
        Assert.Equal("Ready", Text(cut, "nodes-model-state-dgx-qwen"));
        Assert.Equal("stopped", cut.Find("[data-testid=nodes-model-state-dgx-gemma]").GetAttribute("data-state"));

        // The only line of what needs you: the open operation (the certificate is 92 days out, the agent current), with
        // the link to the node's Operations (changes.md 6.2).
        Assert.Equal("1 operation running", Text(cut, "nodes-alert-ops-dgx"));
        Assert.Equal("nodes/dgx?tab=operations", cut.Find("[data-testid=nodes-act-ops-dgx]").GetAttribute("href"));
        Assert.Empty(cut.FindAll("[data-testid=nodes-alert-cert-dgx]"));
        Assert.Empty(cut.FindAll("[data-testid=nodes-alert-agent-dgx]"));

        // One table, one row per node, five columns (changes.md 6.1); a serving node has no "last seen".
        Assert.Equal("TABLE", cut.Find("[data-testid=nodes-table]").TagName);
        Assert.Equal("TR", row.TagName);
        Assert.Equal(5, cut.FindAll("[data-testid=nodes-table] thead th").Count);
        Assert.Equal(5, row.Children.Length);
        Assert.NotNull(cut.Find("[data-testid=nodes-summary]"));
        foreach (string gone in new[] { "nodes-address-dgx", "nodes-os-dgx", "nodes-gpus-dgx", "nodes-agent-dgx", "nodes-cert-dgx", "nodes-seen-dgx" })
        {
            Assert.Empty(cut.FindAll($"[data-testid={gone}]"));
        }
    }

    [Fact]
    public async Task List_DiscreteNode_ShowsFreeMemoryPerGpu_WithDashesForAGpuWithoutAReading()
    {
        await using var ctx = new BunitContext();
        Register(ctx, [Pc(NodeState.Online)]);

        var cut = ctx.Render<Nodes>();

        // Per GPU: the GiB a new model can get (no reserve set here, so the free memory); a GPU without a reading reads "—".
        Assert.Equal("12.0", Text(cut, "nodes-gpu-free-pc-office-0"));
        Assert.Equal("—", Text(cut, "nodes-gpu-free-pc-office-1"));
        Assert.Contains("16.0 each · Host RAM 40.0 free", Squash(Text(cut, "nodes-memory-pc-office")), StringComparison.Ordinal);
    }

    [Fact]
    public void Alerts_FlagACertificateNearExpiry_AFailedRotation_AnOutdatedAgent_AndFailedModels()
    {
        var healthy = Nodes.Merge(Record("dgx"), Dgx() with { OpenOperations = [] }, []);
        Assert.Empty(Nodes.Alerts(healthy, Now, Build));

        var soon = healthy with { CertNotAfter = Now.AddDays(12).AddHours(1) };
        Assert.Equal("Certificate expires in 12 days", Assert.Single(Nodes.Alerts(soon, Now, Build)).Text);
        Assert.Equal("busy", Nodes.Alerts(soon, Now, Build)[0].Tone);

        var expired = healthy with { CertNotAfter = Now.AddMinutes(-1) };
        Assert.Equal(("cert", "failed"), (Nodes.Alerts(expired, Now, Build)[0].Key, Nodes.Alerts(expired, Now, Build)[0].Tone));

        // A pending node's join-time certificate is not flagged: it gets a fresh one when approved.
        Assert.Empty(Nodes.Alerts(soon with { State = NodeState.PendingApproval }, Now, Build));

        var rotation = healthy with { RotationError = "agent busy" };
        Assert.Equal("rotation", Assert.Single(Nodes.Alerts(rotation, Now, Build)).Key);

        var older = healthy with { AgentProtocol = new ProtocolRange(0, 0) };
        Assert.Equal("Agent outdated: update it", Assert.Single(Nodes.Alerts(older, Now, Build)).Text);
        var incompatible = healthy with { State = NodeState.Incompatible, AgentProtocol = new ProtocolRange(2, 2) };
        Assert.Equal(("Agent incompatible: update it", "failed"), (Assert.Single(Nodes.Alerts(incompatible, Now, Build)).Text, Nodes.Alerts(incompatible, Now, Build)[0].Tone));

        var failed = healthy with
        {
            Runtimes =
            [
                new NodeModelRuntime { ModelId = "a", NodeId = "dgx", State = ModelState.Failed },
                new NodeModelRuntime { ModelId = "b", NodeId = "dgx", State = ModelState.Failed },
                new NodeModelRuntime { ModelId = "c", NodeId = "dgx", State = ModelState.Ready },
            ],
        };
        Assert.Equal("2 models failed", Assert.Single(Nodes.Alerts(failed, Now, Build)).Text);

        // An agent of another commit than the master's: the build alert, and only when the protocol alert is not there.
        Assert.Equal(("build", "busy"), (Assert.Single(Nodes.Alerts(healthy, Now, "1.0.0+826bc75fc222")).Key, Nodes.Alerts(healthy, Now, "1.0.0+826bc75fc222")[0].Tone));
        Assert.Equal("agent", Assert.Single(Nodes.Alerts(older, Now, "1.0.0+826bc75fc222")).Key);
    }

    [Fact]
    public async Task List_ShowsEveryStateWithReasons_MergesPendingFromTheRegistry_AndHidesRevoked()
    {
        await using var ctx = new BunitContext();
        Register(
            ctx,
            [Dgx(draining: true), Pc(NodeState.Incompatible)],
            [Record("dgx"), Record("pc-office"), Record("mac-mini", approved: false, displayName: "Mac mini"), Record("old", revoked: true), Record("lost")]);

        var cut = ctx.Render<Nodes>();

        Assert.Equal("draining", cut.Find("[data-testid=nodes-state-dgx]").GetAttribute("data-state"));
        Assert.Contains("Draining", cut.Find("[data-testid=nodes-state-dgx]").TextContent, StringComparison.Ordinal);
        Assert.Equal("incompatible", cut.Find("[data-testid=nodes-state-pc-office]").GetAttribute("data-state"));
        Assert.Contains("No protocol version in common", Text(cut, "nodes-reasons-pc-office"), StringComparison.Ordinal);
        Assert.Equal("Agent incompatible: update it", Text(cut, "nodes-alert-agent-pc-office"));
        Assert.Equal("12.0", Text(cut, "nodes-gpu-free-pc-office-0"));
        Assert.Equal("4m 05s ago", Text(cut, "nodes-seen-pc-office"));

        // A record without live status: pending when not approved, else Offline with a reason.
        Assert.Equal("pending-approval", cut.Find("[data-testid=nodes-state-mac-mini]").GetAttribute("data-state"));
        Assert.Contains("Pending approval", cut.Find("[data-testid=nodes-state-mac-mini]").TextContent, StringComparison.Ordinal);
        Assert.Equal("offline", cut.Find("[data-testid=nodes-state-lost]").GetAttribute("data-state"));
        Assert.Contains("no live status", Text(cut, "nodes-reasons-lost"), StringComparison.Ordinal);

        Assert.Empty(cut.FindAll("[data-testid=nodes-row-old]"));
        // Every one of them needs you (draining, offline, pending, incompatible): ordered by display name, DGX Spark, lost, Mac
        // mini, Office PC.
        Assert.Equal(
            ["nodes-row-dgx", "nodes-row-lost", "nodes-row-mac-mini", "nodes-row-pc-office"],
            cut.FindAll("[data-testid=nodes-table] tbody > tr").Select(r => r.GetAttribute("data-testid")).ToArray());
    }

    [Fact]
    public async Task List_RendersDashes_ForEverythingTheNodeHasNotReported()
    {
        await using var ctx = new BunitContext();
        Register(ctx, [new NodeLiveStatus { NodeId = "bare", NodeUid = "u", State = NodeState.Offline }]);

        var cut = ctx.Render<Nodes>();

        Assert.Contains("—", Text(cut, "nodes-memory-bare"), StringComparison.Ordinal);
        Assert.Contains("No memory reading yet", Text(cut, "nodes-memory-bare"), StringComparison.Ordinal);
        // Offline with no reason: the state and "last seen" say it; no line is invented, and it is not "Nothing needs you".
        Assert.Empty(cut.FindAll("[data-testid=nodes-reasons-bare]"));
        Assert.Equal("—", Text(cut, "nodes-seen-bare"));
        Assert.DoesNotContain("NaN", cut.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain(">0 GiB", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task List_IsPaged()
    {
        await using var ctx = new BunitContext();
        var many = Enumerable.Range(1, 30)
            .Select(i => new NodeLiveStatus { NodeId = $"n{i:00}", NodeUid = $"u{i}", State = NodeState.Online })
            .ToArray();
        Register(ctx, many);

        var cut = ctx.Render<Nodes>();

        Assert.Equal(25, cut.FindAll("[data-testid=nodes-table] tbody > tr").Count);
        Assert.Contains("1–25 of 30 nodes", cut.Find("[data-testid=nodes-pager-range]").TextContent, StringComparison.Ordinal);

        cut.ClickAt("[data-testid=nodes-pager-next]");

        cut.WaitForAssertion(() => Assert.Equal(5, cut.FindAll("[data-testid=nodes-table] tbody > tr").Count));
    }

    [Fact]
    public async Task List_FollowsTheSharedRefresh_ReadingTheCacheAgain()
    {
        await using var ctx = new BunitContext();
        var (cache, _) = Register(ctx, [Dgx()]);
        ctx.Services.AddSingleton(sp => new LiveDataService(sp));

        var cut = ctx.Render<Nodes>();
        Assert.Equal("online", cut.Find("[data-testid=nodes-state-dgx]").GetAttribute("data-state"));
        Assert.NotNull(cut.Find("[data-testid=nodes-updated]").GetAttribute("data-live-at"));

        cache.Set(Dgx(NodeState.Degraded) with { Reasons = ["Docker is not answering."] });
        await ctx.Services.GetRequiredService<LiveDataService>().RefreshAsync(Xunit.TestContext.Current.CancellationToken);

        cut.WaitForAssertion(() => Assert.Equal("degraded", cut.Find("[data-testid=nodes-state-dgx]").GetAttribute("data-state")));
        Assert.Contains("Docker is not answering.", Text(cut, "nodes-reasons-dgx"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task List_ExplainsEmptyAndUnavailable()
    {
        await using (var ctx = new BunitContext())
        {
            Register(ctx, []);
            var cut = ctx.Render<Nodes>();
            Assert.NotNull(cut.Find("[data-testid=nodes-empty]"));
            Assert.Empty(cut.FindAll("[data-testid=nodes-pager]"));
        }

        await using (var ctx = new BunitContext())
        {
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var cut = ctx.Render<Nodes>();
            Assert.NotNull(cut.Find("[data-testid=nodes-unavailable]"));
        }
    }

    [Fact]
    public async Task List_TheNodesThatNeedYouComeFirst_AndTheFiguresSayWhatTheyCount()
    {
        await using var ctx = new BunitContext();
        Register(ctx, [Dgx(), Pc(NodeState.Degraded)], [Record("dgx"), Record("pc-office"), Record("aaa", approved: false)]);

        var cut = ctx.Render<Nodes>();

        // changes.md 6.1: the Degraded and the pending node first (by name), then the healthy one.
        Assert.Equal(
            ["nodes-row-aaa", "nodes-row-pc-office", "nodes-row-dgx"],
            cut.FindAll("[data-testid=nodes-table] tbody > tr").Select(r => r.GetAttribute("data-testid")).ToArray());
        // "Need you" is the count the top bar uses (FleetStatus), said by why, in its harm order (phase 9, change 10: a
        // node that cannot serve before one waiting for approval).
        Assert.Equal("2", cut.Find("[data-testid=nodes-summary-need] .c-v").TextContent.Trim());
        Assert.Equal("1 Degraded · 1 pending", cut.Find("[data-testid=nodes-summary-need] .c-d").TextContent.Trim());
        // "Host memory free" is the sum of host memory on the nodes that report (80.5 + 40 GiB), labelled so.
        Assert.Contains("120.5", Text(cut, "nodes-summary-memory"), StringComparison.Ordinal);
        Assert.Contains("sum of the 2 reporting nodes", Text(cut, "nodes-summary-memory"), StringComparison.Ordinal);
        Assert.Contains("Host memory free", Text(cut, "nodes-summary-memory"), StringComparison.Ordinal);
        Assert.Contains("2 reporting · 1 without a reading", Text(cut, "nodes-summary-count"), StringComparison.Ordinal);
        // A Degraded node's reasons link once to its Overview, where they are explained with their steps.
        Assert.Equal("nodes/pc-office", cut.Find("[data-testid=nodes-act-reason0-pc-office]").GetAttribute("href"));
        Assert.Contains("c-st--busy", cut.Find("[data-testid=nodes-state-pc-office]").ClassName, StringComparison.Ordinal);
    }

    [Fact]
    public void Why_ListsEveryReasonANodeIsNotHealthy_EachWithItsAction()
    {
        var healthy = Nodes.Merge(Record("dgx"), Dgx() with { OpenOperations = [] }, []);
        Assert.Empty(Nodes.Why(healthy, Now, Build));

        // A pending node that sent its key: where from and when, with Review (its page shows what it sent).
        var pending = Nodes.Merge(Record("pc", approved: false) with { PendingCertSpkiSha256 = "pin", EnrolledAt = Now.AddMinutes(-6), EnrolledFrom = "192.0.2.41" }, null, []);
        var enrolled = Assert.Single(Nodes.Why(pending, Now, Build));
        Assert.Equal(("Enrolled 6m 00s ago from 192.0.2.41", Nodes.WhyAct.Review), (enrolled.Text, enrolled.Act));
        // One that has not enrolled yet: nothing to act on but waiting.
        var waiting = Assert.Single(Nodes.Why(Nodes.Merge(Record("pc", approved: false), null, []), Now, Build));
        Assert.Equal(("waiting", Nodes.WhyAct.None), (waiting.Key, waiting.Act));

        // Draining, with Undrain; the node's own reasons, the first carrying the link to its Overview.
        var degraded = healthy with { State = NodeState.Degraded, Draining = true, Reasons = ["Disk low.", "Clock off by 40 s."] };
        Assert.Equal(
            [("draining", Nodes.WhyAct.Undrain), ("reason0", Nodes.WhyAct.Overview), ("reason1", Nodes.WhyAct.None)],
            Nodes.Why(degraded, Now, Build).Select(l => (l.Key, l.Act)).ToArray());
        // A reason the master prefixes with its code word reads in words, whole, without the code (XC-05).
        var placed = healthy with { State = NodeState.Degraded, Reasons = ["placed_gpu_missing: model 'x' is placed on GPU(s) GPU-1, which the node no longer reports."] };
        Assert.Equal("Model 'x' is placed on GPU(s) GPU-1, which the node no longer reports.", Assert.Single(Nodes.Why(placed, Now, Build)).Text);

        // The alerts: an expired certificate offers Re-pair, one that expires soon and a failed rotation the certificate,
        // another build the update, open operations the Operations tab. Failed models are said beside the state instead.
        Assert.Equal(Nodes.WhyAct.Repair, Assert.Single(Nodes.Why(healthy with { CertNotAfter = Now.AddMinutes(-1) }, Now, Build)).Act);
        Assert.Equal(Nodes.WhyAct.Certificate, Assert.Single(Nodes.Why(healthy with { CertNotAfter = Now.AddDays(12) }, Now, Build)).Act);
        Assert.Equal(Nodes.WhyAct.Certificate, Assert.Single(Nodes.Why(healthy with { RotationError = "busy" }, Now, Build)).Act);
        var build = Assert.Single(Nodes.Why(healthy, Now, "1.0.0+826bc75fc222"));
        Assert.Equal(("Agent from another build: update it", Nodes.WhyAct.Update, true), (build.Text, build.Act, build.IsAlert));
        Assert.Equal(Nodes.WhyAct.Operations, Assert.Single(Nodes.Why(Nodes.Merge(Record("dgx"), Dgx(), []), Now, Build)).Act);
        Assert.Empty(Nodes.Why(healthy with { Runtimes = [new NodeModelRuntime { ModelId = "a", NodeId = "dgx", State = ModelState.Failed }] }, Now, Build));

        // An offline node the master never heard from: said, with no action to offer.
        var lost = Assert.Single(Nodes.Why(Nodes.Merge(Record("lost"), null, []), Now, Build));
        Assert.Equal((Nodes.NoLiveStatus, Nodes.WhyAct.None, Tone.Idle), (lost.Text, lost.Act, lost.Tone));
    }

    [Fact]
    public async Task List_AFailedRead_KeepsTheLastReadingAndItsTime_AndSaysSoInPlainWords()
    {
        // changes.md 6.7, FL-16, D-18: the stamp is the age of the reading; a failed read does not move it.
        await using var ctx = new BunitContext();
        var (cache, registry) = Register(ctx, [Dgx()], [Record("dgx")]);
        var time = new MovingTime(Now);
        ctx.Services.AddSingleton<TimeProvider>(time);
        ctx.Services.AddSingleton(sp => new LiveDataService(sp));

        var cut = ctx.Render<Nodes>();
        string? first = cut.Find("[data-testid=nodes-updated]").GetAttribute("data-live-at");
        Assert.NotNull(first);

        time.Now = Now.AddMinutes(2);
        registry.Fail = true;
        await ctx.Services.GetRequiredService<LiveDataService>().RefreshAsync(Xunit.TestContext.Current.CancellationToken);

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=nodes-error]")));
        Assert.Equal(first, cut.Find("[data-testid=nodes-updated]").GetAttribute("data-live-at"));
        Assert.Contains("the reading from 12:00 UTC", Text(cut, "nodes-error"), StringComparison.Ordinal);
        Assert.DoesNotContain("disk gone", cut.Markup, StringComparison.Ordinal); // no exception text (XC-05)
        Assert.NotNull(cut.Find("[data-testid=nodes-row-dgx]")); // the last reading stays

        registry.Fail = false;
        cut.ClickAt("[data-testid=nodes-read-again]");
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=nodes-error]")));
        Assert.NotEqual(first, cut.Find("[data-testid=nodes-updated]").GetAttribute("data-live-at"));
        _ = cache;
    }

    [Fact]
    public async Task List_AFirstReadThatFails_IsNotANodeLessFleet()
    {
        await using var ctx = new BunitContext();
        var (_, registry) = Register(ctx, [], [Record("dgx")]);
        registry.Fail = true;

        var cut = ctx.Render<Nodes>();

        Assert.NotNull(cut.Find("[data-region=error] [data-testid=nodes-error]"));
        Assert.Empty(cut.FindAll("[data-testid=nodes-empty]"));
        Assert.Empty(cut.FindAll("[data-testid=nodes-loading]"));
        Assert.Equal("not read", cut.Find("[data-testid=page-stamp]").TextContent.Trim());
    }

    [Fact]
    public async Task List_WorksWithTheRegistryAlone()
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<INodeRegistry>(new FakeNodeRegistry(Record("dgx") with { LastCapabilities = Gb10Caps() }));

        var cut = ctx.Render<Nodes>();

        Assert.Equal("offline", cut.Find("[data-testid=nodes-state-dgx]").GetAttribute("data-state"));
        Assert.Contains("Unified memory, no reading yet", Text(cut, "nodes-memory-dgx"), StringComparison.Ordinal);
        Assert.Contains("— placed", System.Text.RegularExpressions.Regex.Replace(Text(cut, "nodes-models-dgx"), @"\s+", " "), StringComparison.Ordinal);
    }

    // ---------- Detail ----------

    [Fact]
    public async Task Detail_HeaderCarriesIdStateOsAndRuntimes_OverviewShowsAttentionHeadroomAndModels()
    {
        await using var ctx = new BunitContext();
        Register(
            ctx,
            [Dgx(NodeState.Degraded) with
            {
                Reasons = ["Docker is not answering.", "hostd unavailable."],
                Runtimes =
                [
                    new NodeModelRuntime { ModelId = "qwen", NodeId = "dgx", State = ModelState.Ready },
                    new NodeModelRuntime { ModelId = "gemma", NodeId = "dgx", State = ModelState.Failed, Error = "CUDA out of memory" },
                ],
            }],
            [Record("dgx") with { MemoryReserveGiB = 10, Rotation = new CertificateRotationRecord { RotationId = "r1", NodeUid = "uid-dgx", Stage = CertificateRotationStage.CsrReceived, Error = "agent busy" } }],
            [Placed("qwen", "dgx", budget: 30), Placed("gemma", "dgx", budget: 12) with { ServedName = "gemma-3", Runtime = RuntimeKind.LlamaCpp }]);

        var cut = ctx.Render<NodeDetail>(p => p.Add(x => x.Id, "dgx"));

        // Object bar (changes.md 6.10): the id is the switcher, the display name beside it, the state with every reason
        // and the failed rotation in short form, last contact. The system and runtimes are on GPUs (Hardware and agent).
        Assert.Equal("dgx", cut.Find("[data-testid=page-title]").TextContent);
        Assert.Equal("DGX Spark", cut.Find("[data-testid=node-display-name]").TextContent);
        Assert.Equal("degraded", cut.Find("[data-testid=node-state-badge]").GetAttribute("data-state"));
        Assert.Equal("Docker is not answering · hostd unavailable · Certificate rotation failed · Agent from another build: update it", cut.Find("[data-testid=node-state-reason]").TextContent);
        Assert.Equal("12s ago", cut.Find("[data-testid=node-last-seen]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=node-os-badge]"));

        // Five tabs in the bar, Overview selected, under the tour's anchor.
        Assert.NotNull(cut.Find("[data-testid=node-bar] .c-tabs[data-testid=node-tabs-list]"));
        Assert.Equal(
            ["overview", "gpus", "services", "operations", "settings"],
            cut.FindAll("[data-testid=node-tabs-list] [role=tab]").Select(t => t.GetAttribute("data-testid")!["node-tabs-tab-".Length..]).ToArray());
        Assert.Equal("true", cut.Find("[data-testid=node-tabs-tab-overview]").GetAttribute("aria-selected"));
        Assert.NotNull(cut.Find("[data-tour=node-tabs] [data-testid=node-tabs-list]"));

        // Why it is Degraded, first (FL-11): every reason, and the failed certificate rotation with its cause.
        Assert.Equal("Why dgx is Degraded", cut.Find("[data-testid=node-attention] h2").TextContent);
        Assert.Equal(["Docker is not answering.", "hostd unavailable."], cut.FindAll("[data-testid=node-reason] b").Select(b => b.TextContent).ToArray());
        Assert.Contains("agent busy", cut.Find("[data-testid=node-alert-rotation]").TextContent, StringComparison.Ordinal);

        // Headroom: unified bar, only the Ready model's budget counts, the node's own reserve.
        Assert.Contains("119.7 total · 30.0 models", cut.Find("[data-testid=node-memory-host-detail]").TextContent, StringComparison.Ordinal);
        Assert.Equal("70.5", cut.Find("[data-testid=node-memory-host-admittable]").TextContent);

        // Models placed here: served name (a link), state with a failure's cause in place, runtime, budget.
        Assert.Equal(["node-model-gemma", "node-model-qwen"], cut.FindAll("[data-testid=node-models-table] tbody tr").Select(r => r.GetAttribute("data-testid")).ToArray());
        // A model's name opens its Overview from every page (review XC-02: this one opened Settings).
        Assert.Equal("models/gemma/overview", cut.Find("[data-testid=node-model-open-gemma]").GetAttribute("href"));
        Assert.Equal(ObjectLinks.Model("gemma"), cut.Find("[data-testid=node-model-open-gemma]").GetAttribute("href"));
        Assert.Equal("gemma-3", cut.Find("[data-testid=node-model-open-gemma]").TextContent);
        Assert.Equal("failed", cut.Find("[data-testid=node-model-state-gemma]").GetAttribute("data-state"));
        Assert.Contains("CUDA out of memory", cut.Find("[data-testid=node-model-error-gemma]").TextContent, StringComparison.Ordinal);
        Assert.Equal("llama.cpp", cut.Find("[data-testid=node-model-runtime-gemma]").TextContent);
        Assert.Equal("vLLM", cut.Find("[data-testid=node-model-runtime-qwen]").TextContent);

        // Hardware and agent facts are on GPUs only (changes.md 6.15); operations are in Operations.
        Assert.Empty(cut.FindAll("[data-testid=node-capabilities]"));
        Assert.Empty(cut.FindAll("[data-testid=node-ops-table]"));
    }

    [Fact]
    public async Task Detail_SettingsIsOneWindow_AndTheHardwareFactsAreOnGpus()
    {
        await using var ctx = new BunitContext();
        Register(
            ctx,
            [Dgx()],
            [Record("dgx") with { Rotation = new CertificateRotationRecord { RotationId = "r1", NodeUid = "uid-dgx", Stage = CertificateRotationStage.CsrReceived, Error = "agent busy" } }]);
        var nav = ctx.Services.GetRequiredService<NavigationManager>();
        nav.NavigateTo("nodes/dgx?tab=settings");

        var cut = ctx.Render<NodeDetail>(p => p.Add(x => x.Id, "dgx"));

        // Settings has no sub-tabs (changes.md 6.14): the form, the certificate and CA rotation in one window.
        Assert.Empty(cut.FindAll("[data-testid=node-settings-tabs-list]"));
        Assert.NotNull(cut.Find("[data-testid=node-settings]"));
        Assert.NotNull(cut.Find("[data-testid=node-ca]"));
        Assert.Equal("2027-01-04 (in 92 days)", cut.Find("[data-testid=node-certs-expiry]").TextContent);
        Assert.Equal("Rotating: CSR received", cut.Find("[data-testid=node-certs-rotation]").TextContent);
        Assert.Equal("agent busy", cut.Find("[data-testid=node-certs-error]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=node-capabilities]"));

        // Hardware and agent, once, on GPUs (changes.md 6.15).
        cut.Find("[data-testid=node-tabs-tab-gpus]").Click();
        Assert.Equal("https://127.0.0.1:9443", cut.Find("[data-testid=node-address]").TextContent);
        Assert.Contains("Ubuntu 24.04 LTS · arm64 · 6.11.0-nvidia", cut.Find("[data-testid=node-os]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Cortex-X925 · 20 logical cores", cut.Find("[data-testid=node-cpu]").TextContent, StringComparison.Ordinal);
        Assert.Contains("NVIDIA GB10", cut.Find("[data-testid=node-gpus]").TextContent, StringComparison.Ordinal);
        Assert.Contains("compute 12.1", cut.Find("[data-testid=node-gpus]").TextContent, StringComparison.Ordinal);
        Assert.Contains("vLLM (container)", cut.Find("[data-testid=node-runtimes]").TextContent, StringComparison.Ordinal);
        Assert.Equal("1.0.0+78b39d2", cut.Find("[data-testid=node-agent-version]").TextContent);
        Assert.Equal("protocol 1 (agent 1)", cut.Find("[data-testid=node-protocol]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=node-certs]"));
    }

    [Theory]
    [InlineData("general")]
    [InlineData("certificate")]
    [InlineData("ca-rotation")]
    [InlineData("hardware")]
    public async Task Detail_AnOldSettingsSectionLink_OpensSettings_WithEveryCardOfIt(string section)
    {
        await using var ctx = new BunitContext();
        Register(ctx, [Dgx()], [Record("dgx")]);
        var nav = ctx.Services.GetRequiredService<NavigationManager>();
        nav.NavigateTo($"nodes/dgx?tab=settings&section={section}&keep=1");
        var cut = ctx.Render<NodeDetail>(p => p.Add(x => x.Id, "dgx"));

        Assert.Equal("true", cut.Find("[data-testid=node-tabs-tab-settings]").GetAttribute("aria-selected"));
        foreach (string panel in new[] { "node-settings", "node-certs", "node-ca" })
        {
            Assert.NotNull(cut.Find($"[data-testid={panel}]"));
        }

        var ids = cut.FindAll("[id]").Select(e => e.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());
        Assert.Contains("keep=1", new Uri(nav.Uri).Query, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("models", "overview")]
    [InlineData("commands", "operations")]
    [InlineData("certificates", "settings")]
    [InlineData("gpus", "gpus")]
    [InlineData("services", "services")]
    [InlineData("nonsense", "overview")]
    public void Detail_OldTabLinks_OpenWhereTheirContentLivesNow(string requested, string expected) =>
        Assert.Equal(expected, NodeDetail.TabFor(requested));

    [Fact]
    public async Task Detail_AnOldCertificatesLink_SelectsSettings_AndRewritesTheQuery()
    {
        await using var ctx = new BunitContext();
        Register(ctx, [Dgx()], [Record("dgx")]);
        var nav = ctx.Services.GetRequiredService<NavigationManager>();
        nav.NavigateTo("nodes/dgx?tab=certificates");

        var cut = ctx.Render<NodeDetail>(p => p.Add(x => x.Id, "dgx"));

        Assert.Equal("true", cut.Find("[data-testid=node-tabs-tab-settings]").GetAttribute("aria-selected"));
        Assert.NotNull(cut.Find("[data-testid=node-certs]"));
        Assert.Contains("tab=settings", new Uri(nav.Uri).Query, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Detail_DiscreteNode_DrawsOneHeadroomBarPerGpu_OnOverview()
    {
        await using var ctx = new BunitContext();
        Register(ctx, [Pc(NodeState.Degraded)]);

        var cut = ctx.Render<NodeDetail>(p => p.Add(x => x.Id, "pc-office"));

        Assert.Contains("64.0 total", cut.Find("[data-testid=node-memory-host-detail]").TextContent, StringComparison.Ordinal);
        Assert.Contains("NVIDIA GeForce RTX 4060 Ti", cut.Find("[data-testid=node-memory-gpu-0]").TextContent, StringComparison.Ordinal);
        Assert.Equal("12.0", cut.Find("[data-testid=node-memory-gpu-0-admittable]").TextContent);
        Assert.Equal("—", cut.Find("[data-testid=node-memory-gpu-1-admittable]").TextContent);
    }

    [Fact]
    public async Task Detail_PagesOpenOperations()
    {
        await using var ctx = new BunitContext();
        var ops = Enumerable.Range(1, 12)
            .Select(i => new NodeOperationSummary($"op-{i:00}", "files.download", $"folder-{i}", OperationState.Accepted, null, Now.AddMinutes(-i)))
            .ToArray();
        Register(ctx, [Dgx() with { OpenOperations = ops }]);
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("nodes/dgx?tab=operations&ops-size=10");

        var cut = ctx.Render<NodeDetail>(p => p.Add(x => x.Id, "dgx"));

        Assert.Equal(10, cut.FindAll("[data-testid=node-ops-table] tbody tr").Count);
        Assert.Contains("of 12 operations", cut.Find("[data-testid=node-ops-pager-range]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Detail_UnknownOrRevokedNode_ShowsNotFound()
    {
        await using var ctx = new BunitContext();
        Register(ctx, [Dgx()], [Record("old", revoked: true)]);

        var unknown = ctx.Render<NodeDetail>(p => p.Add(x => x.Id, "nope"));
        var revoked = ctx.Render<NodeDetail>(p => p.Add(x => x.Id, "old"));

        Assert.NotNull(unknown.Find("[data-testid=node-not-found]"));
        Assert.NotNull(revoked.Find("[data-testid=node-not-found]"));
    }

    [Fact]
    public async Task Detail_WithoutNodeMonitoring_SaysSo_AndOffersOverview()
    {
        // cov 62: no node registry and no status cache on this master; the page says so and gives the next step.
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;

        var cut = ctx.Render<NodeDetail>(p => p.Add(x => x.Id, "dgx"));

        var empty = cut.Find("[data-testid=node-unavailable]");
        Assert.Contains("Node monitoring is not running", empty.TextContent, StringComparison.Ordinal);
        Assert.Contains("Models that already run keep serving", empty.TextContent, StringComparison.Ordinal);
        Assert.Equal("./", empty.QuerySelector("a")!.GetAttribute("href"));
        Assert.Empty(cut.FindAll("[data-testid=node-tabs-list]"));
    }

    [Fact]
    public async Task Detail_Settings_WithoutARecord_OrWithoutTheAdminService_SaysWhyThereIsNoForm()
    {
        // cov 82: a node known from live status only has no settings; without the node admin service the form is not shown.
        await using (var ctx = new BunitContext())
        {
            Register(ctx, [Dgx()]);
            ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("http://localhost/nodes/dgx?tab=settings");
            var cut = ctx.Render<NodeDetail>(p => p.Add(x => x.Id, "dgx"));
            Assert.Contains("no stored record yet", cut.Find("[data-testid=node-settings-unavailable]").TextContent, StringComparison.Ordinal);
            Assert.Empty(cut.FindAll("[data-testid=node-settings-form]"));
        }

        await using (var ctx = new BunitContext())
        {
            Register(ctx, [Dgx()], [Record("dgx")]); // no NodeAdminService registered
            ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("http://localhost/nodes/dgx?tab=settings");
            var cut = ctx.Render<NodeDetail>(p => p.Add(x => x.Id, "dgx"));
            Assert.Contains("node admin service is not running", cut.Find("[data-testid=node-settings-readonly]").TextContent, StringComparison.Ordinal);
            Assert.Empty(cut.FindAll("[data-testid=node-settings-form]"));
        }
    }

    [Fact]
    public async Task Detail_History_ReadsTheLast200Lines_AndShowsAnActionWithoutALabelAsRecorded()
    {
        // cov 101, missed 19: the page asks the audit log for this node's last 200 lines; an action it has no words for
        // is shown as the log recorded it.
        await using var ctx = new BunitContext();
        Register(ctx, [Dgx()], [Record("dgx")]);
        var audit = new CapturingAudit([new AuditRecord { Time = Now.AddMinutes(-1), Actor = "system:future", Action = "node.future-thing", NodeId = "dgx", Result = "ok" }]);
        ctx.Services.AddSingleton<IAuditLog>(audit);
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("http://localhost/nodes/dgx?tab=operations");

        var cut = ctx.Render<NodeDetail>(p => p.Add(x => x.Id, "dgx"));

        cut.WaitForAssertion(() => Assert.Contains("node.future-thing", cut.Find("[data-testid=node-audit-table]").TextContent, StringComparison.Ordinal));
        Assert.All(audit.Queries, q => Assert.Equal((200, "dgx"), (q.Max, q.NodeId)));
        Assert.NotEmpty(audit.Queries);
        Assert.Equal("Drain", NodeDetail.ActionText(AuditActions.NodeDrain));
        Assert.Equal("node.future-thing", NodeDetail.ActionText("node.future-thing"));
    }

    private sealed class CapturingAudit(IReadOnlyList<AuditRecord> lines) : IAuditLog
    {
        public List<AuditQuery> Queries { get; } = [];

        public Task WriteAsync(AuditRecord record, CancellationToken ct = default) => Task.CompletedTask;

        public Task<IReadOnlyList<AuditRecord>> ReadAsync(AuditQuery query, CancellationToken ct = default)
        {
            Queries.Add(query);
            return Task.FromResult(lines);
        }
    }

    [Fact]
    public async Task Detail_PendingNode_FromTheRegistryAlone()
    {
        await using var ctx = new BunitContext();
        Register(ctx, [], [Record("mac-mini", approved: false)]);

        var cut = ctx.Render<NodeDetail>(p => p.Add(x => x.Id, "mac-mini"));

        // A pending node's page shows what it sent and the decisions; the tabs open after approval (changes.md 6.25).
        Assert.Equal("pending-approval", cut.Find("[data-testid=node-state-badge]").GetAttribute("data-state"));
        Assert.Empty(cut.FindAll("[data-testid=node-tabs-list]"));
        Assert.NotNull(cut.Find("[data-testid=node-pending-tabs]"));
        Assert.Contains("Nothing is sent to this node until it is approved", cut.Find("[data-testid=node-pending-note]").TextContent, StringComparison.Ordinal);
    }

    // ---------- StateBadge (node states) ----------

    [Theory]
    [InlineData(NodeState.Online, false, "c-st--ready", "online", "Online")]
    [InlineData(NodeState.Degraded, false, "c-st--busy", "degraded", "Degraded")]
    [InlineData(NodeState.Incompatible, false, "c-st--failed", "incompatible", "Incompatible")]
    [InlineData(NodeState.Offline, false, "c-st--idle", "offline", "Offline")]
    [InlineData(NodeState.PendingApproval, false, "c-st--idle", "pending-approval", "Pending approval")]
    [InlineData(NodeState.PendingTakeover, false, "c-st--busy", "pending-takeover", "Pending takeover")]
    [InlineData(NodeState.Revoked, false, "c-st--failed", "revoked", "Revoked")]
    [InlineData(NodeState.Online, true, "c-st--busy", "draining", "Draining")]
    [InlineData(NodeState.Offline, true, "c-st--idle", "offline", "Offline")]
    public void StateBadge_NodeState_PairsColourWithIconAndLabel(NodeState state, bool draining, string cssClass, string slug, string label)
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<StateBadge>(p => p.Add(x => x.Node, state).Add(x => x.Draining, draining).Add(x => x.TestId, "badge"));

        var badge = cut.Find("[data-testid=badge]");
        Assert.Contains(cssClass, badge.GetAttribute("class"), StringComparison.Ordinal);
        Assert.Equal(slug, badge.GetAttribute("data-state"));
        Assert.Equal(label, badge.TextContent.Trim());
        var svg = badge.QuerySelector("svg")!;
        Assert.Equal("true", svg.GetAttribute("aria-hidden"));
        Assert.NotEmpty(svg.InnerHtml);
    }

    [Fact]
    public void StateBadge_EveryNodeState_HasItsOwnIconAndLabel()
    {
        var looks = Enum.GetValues<NodeState>().Select(s => StateBadge.NodeLook(s)).Append(StateBadge.NodeLook(NodeState.Online, draining: true)).ToList();

        Assert.Equal(looks.Count, looks.Select(l => l.Icon).Distinct().Count());
        Assert.Equal(looks.Count, looks.Select(l => l.Label).Distinct().Count());
        Assert.All(looks, l => Assert.NotEmpty(IconPaths.For(l.Icon)));
    }

    // ---------- Shell: nav entry and shortcut ----------

    [Fact]
    public void Shell_HasANodesLinkUnderOperate_AndTheGnShortcut()
    {
        // The Fleet group of the rail is the Operate goal of the top bar; Nodes is its first page and the goal's own link.
        Assert.Equal("nodes", MirbadLLM.Web.Components.Layout.NavMap.Operate.Href);
        Assert.Equal("nodes", MirbadLLM.Web.Components.Layout.NavMap.Operate.Items[0].Href);
        Assert.Equal("Nodes", MirbadLLM.Web.Components.Layout.NavMap.Operate.Items[0].Label);
        // "g n" opens Nodes: the shortcuts list says so and carries the address the script follows (Layout/Shortcuts.cs).
        var key = MirbadLLM.Web.Components.Layout.Shortcuts.All(MirbadLLM.Web.Components.Layout.NavMap.Find("/")).Single(k => k.Id == "g n");
        Assert.Equal("Operate › Nodes", key.Label);
        Assert.Equal("nodes", key.Href);
    }

    private static string RepoFile(string relative, [CallerFilePath] string here = "")
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(here)!);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MirbadLLM.slnx")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return File.ReadAllText(Path.Combine(dir!.FullName, relative));
    }
}
