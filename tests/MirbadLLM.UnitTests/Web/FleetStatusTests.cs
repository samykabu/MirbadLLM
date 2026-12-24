using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// One count of each state (redesign changes.md 0.6; review XC-10, D-05, D-16): <see cref="FleetStatus"/> counts the
/// fleet's models by their state and lists what needs the operator by the owner's rule (11 Dec 2026): failed, stalled and
/// slow models, node problems, a node waiting for approval and a job that needs recovery; a model that is only Starting
/// or Stopping is not on the list.
/// </summary>
public sealed class FleetStatusTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 14, 30, 0, TimeSpan.Zero);

    // ---------- The design's sample fleet (docs/design/2026-12-redesign/option-c/_src/KIT.md) ----------

    private static readonly (string Id, string ServedName, string Node, ModelState State)[] SampleModels =
    [
        ("example-8b", "example-8b-instruct", "node-a", ModelState.Ready),
        ("coder-30b", "example-coder-30b", "node-a", ModelState.Ready),
        ("planner-3b", "example-planner-3b", "node-a", ModelState.Starting),
        ("embed-small", "example-embed-small", "node-b", ModelState.Ready),
        ("vision-12b", "example-vision-12b", "node-b", ModelState.Failed),
        ("chat-4b-mlx", "example-4b-mlx", "node-c", ModelState.Stopped),
    ];

    private static readonly Guid GameBuildJob = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");

    private static LiveSnapshot SampleSnapshot() => Snapshot(
        [.. SampleModels.Select(m => Model(m.Id, m.Node, m.ServedName))],
        SampleModels.Select(m => new ModelStatus(m.Id, m.State, Error: m.State == ModelState.Failed ? "CUDA out of memory on GPU 1" : null)));

    private static Nodes.NodeRow[] SampleNodes() =>
    [
        Node("node-a", NodeState.Online),
        Node("node-b", NodeState.Degraded, reasons: ["agent outdated (0.9.2, master 0.9.4)", "GPU 1 used outside MirbadLLM"]),
        Node("node-c", NodeState.Online),
        Node("node-d", NodeState.PendingApproval),
    ];

    /// <summary>"Game build suite · 9 Dec 13:00": failed, serving restoration needs recovery on node-a.</summary>
    private static ScenarioJob SampleJob() => Job(GameBuildJob, ["coder-30b"], evaluation: "Failed", restoration: JobRecovery.RecoveryRequired,
        node: "node-a", unverified: ["planner-3b"], suite: "Game build suite", note: "planner-3b did not return to Ready within 300 s");

    [Fact]
    public void SampleFleet_Ready3Of6_Attention4()
    {
        var snapshot = SampleSnapshot();
        var jobs = JobRecovery.From([SampleJob()], _ => false, snapshot.Models);

        var status = FleetStatus.Build(snapshot, SampleNodes(), jobs, history: null);

        Assert.Equal(new ModelCounts(Ready: 3, Starting: 1, Stopping: 0, Failed: 1, Stopped: 1, Unknown: 0), status.Models);
        Assert.Equal(6, status.Models.Total);
        Assert.True(status.ModelStatesKnown);

        Assert.Equal(4, status.AttentionCount);
        // In harm order (phase 9): the job whose serving restoration did not finish, the failed model, the degraded node, the
        // node waiting for approval.
        Assert.Equal(
            [
                (AttentionKind.Job, GameBuildJob.ToString("N"), $"Game build suite · {UiFormat.ShortDate(Now.AddDays(-1))}", "Needs recovery",
                    $"jobs?job={GameBuildJob:N}"),
                (AttentionKind.Model, "vision-12b", "example-vision-12b", "Failed", "models/vision-12b/overview"),
                (AttentionKind.Node, "node-b", "node-b", "Degraded", "nodes/node-b"),
                (AttentionKind.Node, "node-d", "node-d", "Pending approval", "nodes/node-d"),
            ],
            status.Attention.Select(a => (a.Kind, a.Id, a.Name, a.Reason, a.Href)).ToArray());

        // What a later screen prints next to each item: the cause and the node concerned.
        Assert.Equal("CUDA out of memory on GPU 1", status.Attention[1].Detail);
        Assert.Equal("node-b", status.Attention[1].NodeId);
        Assert.Equal("agent outdated (0.9.2, master 0.9.4). GPU 1 used outside MirbadLLM.", status.Attention[2].Detail);
        Assert.Equal("planner-3b did not return to Ready within 300 s", status.Attention[0].Detail);
        Assert.Equal("node-a", status.Attention[0].NodeId);

        // The nodes that hold models are apart from the one waiting for approval: 3 of 4 online.
        Assert.Equal(["node-a", "node-b", "node-c"], status.Nodes.Select(n => n.Id).ToArray());
        Assert.Equal(["node-d"], status.PendingNodes.Select(n => n.Id).ToArray());
    }

    [Fact]
    public void SampleFleet_CountsPerNode_AddUpToTheFleet()
    {
        var snapshot = SampleSnapshot();

        var a = FleetStatus.CountModelsOn(snapshot, "node-a");
        var b = FleetStatus.CountModelsOn(snapshot, "node-b");
        var c = FleetStatus.CountModelsOn(snapshot, "node-c");

        Assert.Equal(new ModelCounts(Ready: 2, Starting: 1, Stopping: 0, Failed: 0, Stopped: 0, Unknown: 0), a);
        Assert.Equal(new ModelCounts(Ready: 1, Starting: 0, Stopping: 0, Failed: 1, Stopped: 0, Unknown: 0), b);
        Assert.Equal(new ModelCounts(Ready: 0, Starting: 0, Stopping: 0, Failed: 0, Stopped: 1, Unknown: 0), c);
        Assert.Equal(FleetStatus.CountModels(snapshot).Total, a.Total + b.Total + c.Total);
        Assert.Equal(0, FleetStatus.CountModelsOn(snapshot, "node-d").Total);
    }

    // ---------- Counts ----------

    [Fact]
    public void AFailedModel_IsNeverCountedAsStopped()
    {
        var counts = ModelCounts.Of([ModelState.Failed, ModelState.Failed, ModelState.Stopped, ModelState.Ready]);

        Assert.Equal(2, counts.Failed);
        Assert.Equal(1, counts.Stopped);
        Assert.Equal(1, counts.Ready);
        Assert.Equal(1, counts.Running);
        Assert.Equal("2 failed · 1 stopped model", counts.NotReadyText());
    }

    [Fact]
    public void NotReadyText_NamesEachStateApart_AndKeepsTheStoppedCount()
    {
        Assert.Equal("0 stopped models", ModelCounts.Of([ModelState.Ready, ModelState.Ready]).NotReadyText());
        Assert.Equal("3 stopped models", ModelCounts.Of([ModelState.Stopped, ModelState.Stopped, ModelState.Stopped]).NotReadyText());
        Assert.Equal("1 failed · 1 starting · 1 stopping · 2 stopped models",
            ModelCounts.Of([ModelState.Failed, ModelState.Starting, ModelState.Stopping, ModelState.Stopped, ModelState.Stopped, ModelState.Ready]).NotReadyText());
        Assert.Equal("1 not reported · 0 stopped models", ModelCounts.Of([null]).NotReadyText());
    }

    [Fact]
    public void AModelWithNoStatusReading_IsUnknown_NotStopped_AndTheCountsAddUp()
    {
        var snapshot = Snapshot(
            [Model("ready", "n"), Model("stopped", "n"), Model("silent", "n")],
            [new ModelStatus("ready", ModelState.Ready), new ModelStatus("stopped", ModelState.Stopped)]);

        var counts = FleetStatus.CountModels(snapshot);

        Assert.Equal(new ModelCounts(Ready: 1, Starting: 0, Stopping: 0, Failed: 0, Stopped: 1, Unknown: 1), counts);
        Assert.Equal(3, counts.Total);
        Assert.Equal(counts.Total, counts.Ready + counts.Starting + counts.Stopping + counts.Failed + counts.Stopped + counts.Unknown);
        Assert.True(FleetStatus.StatesKnown(snapshot));
    }

    [Fact]
    public void WithoutTheStates_EveryModelIsUnknown_AndTheStatusSaysSo()
    {
        var snapshot = Snapshot([Model("a", "n"), Model("b", "n")], statuses: null);

        var status = FleetStatus.Build(snapshot, [], [], history: null);

        Assert.False(status.ModelStatesKnown);
        Assert.Equal(new ModelCounts(0, 0, 0, 0, 0, Unknown: 2), status.Models);
        Assert.Empty(status.Attention);
    }

    [Fact]
    public void Ready_IsTheReadyState_NotAKpiReading()
    {
        // "stopped" still has a KPI reading (the old status bar counted it as Ready); "quiet" is Ready with none.
        var kpis = new ModelKpis(new ModelMetrics(0, 0, 0, 10, 0), 0, null, null, null, null, null, null, 0, new Dictionary<string, double>(), 0);
        var snapshot = Snapshot(
            [Model("stopped", "n"), Model("quiet", "n")],
            [new ModelStatus("stopped", ModelState.Stopped), new ModelStatus("quiet", ModelState.Ready)],
            latest: new Dictionary<string, ModelKpis> { ["stopped"] = kpis });

        Assert.Equal(1, FleetStatus.CountModels(snapshot).Ready);
    }

    // ---------- Attention ----------

    [Theory]
    [InlineData(ModelState.Starting)]
    [InlineData(ModelState.Stopping)]
    [InlineData(ModelState.Stopped)]
    [InlineData(ModelState.Ready)]
    public void AModelThatIsOnlyStartingOrStopping_OrIsHealthy_IsNotAnAttentionItem(ModelState state)
    {
        var snapshot = Snapshot([Model("m", "n")], [new ModelStatus("m", state)]);

        var status = FleetStatus.Build(snapshot, [Node("n", NodeState.Online)], [], new FakeMetricsHistory());

        Assert.Equal(0, status.AttentionCount);
    }

    [Fact]
    public void AStalledOrSlowReadyModel_IsAnAttentionItem_WithItsCause()
    {
        var history = new FakeMetricsHistory();
        history.ModelSamplesById["stalled"] = Samples(running: 2, generation: 0);
        history.ModelSamplesById["slow"] = Samples(running: 2, generation: 1.5);
        history.ModelSamplesById["busy"] = Samples(running: 2, generation: 80);
        var snapshot = Snapshot(
            [Model("stalled", "n"), Model("slow", "n"), Model("busy", "n")],
            [new ModelStatus("stalled", ModelState.Ready), new ModelStatus("slow", ModelState.Ready), new ModelStatus("busy", ModelState.Ready)]);

        var status = FleetStatus.Build(snapshot, [], [], history);

        Assert.Equal([("stalled", "Stalled"), ("slow", "Slow")], status.Attention.Select(a => (a.Id, a.Reason)).ToArray());
        Assert.StartsWith("Stalled:", status.Attention[0].Detail, StringComparison.Ordinal);
        Assert.All(status.Attention, a => Assert.Equal(AttentionKind.Model, a.Kind));
        // The rule is ModelProgress's, unchanged: without the history nothing reads as stalled.
        Assert.Empty(FleetStatus.Build(snapshot, [], [], history: null).Attention);
        Assert.Equal(3, status.Models.Ready); // a stalled model is still in the Ready state
    }

    [Fact]
    public void NodeProblems_AreListedInPlainWords_APendingNodeIsCounted_ARevokedOneIsNot()
    {
        Nodes.NodeRow[] nodes =
        [
            Node("ok", NodeState.Online),
            Node("drain", NodeState.Online, draining: true),
            Node("deg", NodeState.Degraded, draining: true),
            Node("off", NodeState.Offline),
            Node("old", NodeState.Incompatible),
            Node("take", NodeState.PendingTakeover),
            Node("new", NodeState.PendingApproval),
            Node("gone", NodeState.Revoked),
        ];

        var status = FleetStatus.Build(Snapshot([], []), nodes, [], history: null);

        Assert.Equal(
            [
                ("drain", "Draining"), ("deg", "Degraded · Draining"), ("off", "Offline"), ("old", "Incompatible"),
                ("take", "Pending takeover"), ("new", "Pending approval"),
            ],
            status.AttentionOf(AttentionKind.Node).Select(a => (a.Id, a.Reason)).ToArray());
        Assert.Equal(6, status.AttentionCount);
        Assert.DoesNotContain(status.Nodes, n => n.Id is "gone" or "new");
        Assert.Equal(["new"], status.PendingNodes.Select(n => n.Id).ToArray());
    }

    [Fact]
    public void ANodesReasons_ReadAsSentences_WithoutADoubleStop_OrTheMastersCodeWord()
    {
        Nodes.NodeRow[] nodes =
        [
            Node("off", NodeState.Offline, reasons: ["No contact for more than 30 s (last contact 2026-12-23 15:09:41Z).", "Last error: connection refused"]),
            Node("deg", NodeState.Degraded, reasons:
            [
                "The models volume has 3.3 % free (below 5 %).",
                "placed_gpu_missing: model 'qwen' is placed on GPU(s) GPU-zz, which the node no longer reports; its start is refused until its GPUs are selected again.",
            ]),
        ];

        var status = FleetStatus.Build(Snapshot([], []), nodes, [], history: null);

        var details = status.AttentionOf(AttentionKind.Node).Select(a => a.Detail!).ToArray();
        // The master writes main's "u" stamp (the API and MCP read it); the page says it in the console's date form (XC-09).
        string contact = MirbadLLM.Web.UiFormat.ShortDate(new DateTimeOffset(2026, 12, 23, 15, 9, 41, TimeSpan.Zero));
        Assert.Equal($"No contact for more than 30 s (last contact {contact}). Last error: connection refused.", details[0]);
        Assert.Equal("The models volume has 3.3 % free (below 5 %). Model 'qwen' is placed on GPU(s) GPU-zz, which the node no longer reports; " +
            "its start is refused until its GPUs are selected again.", details[1]);
        Assert.All(details, d => Assert.DoesNotContain(".;", d, StringComparison.Ordinal));
    }

    [Fact]
    public void AFleetWhoseOnlyProblemIsAPendingNode_ReadsOne()
    {
        var snapshot = Snapshot([Model("m", "a")], [new ModelStatus("m", ModelState.Ready)]);

        var status = FleetStatus.Build(snapshot, [Node("a", NodeState.Online), Node("d", NodeState.PendingApproval)], [], history: null);

        var item = Assert.Single(status.Attention);
        Assert.Equal((AttentionKind.Node, "d", "Pending approval", "nodes/d"), (item.Kind, item.Id, item.Reason, item.Href));
    }

    [Fact]
    public void AJobThatNeedsRecovery_IsCounted_AndLinksToItsEvidenceBoard()
    {
        var status = FleetStatus.Build(Snapshot([], []), [],
            [new JobRecovery("abc123", "Game build suite · 2026-12-09 13:00 UTC", "node-a", "planner-3b did not return to Ready within 300 s")], history: null);

        var item = Assert.Single(status.Attention);
        Assert.Equal(AttentionKind.Job, item.Kind);
        Assert.Equal("abc123", item.Id);
        Assert.Equal("Game build suite · 2026-12-09 13:00 UTC", item.Name);
        Assert.Equal("Needs recovery", item.Reason);
        Assert.Equal("jobs?job=abc123", item.Href);
        Assert.Equal(ObjectLinks.Job("abc123"), item.Href);
    }

    // ---------- Which jobs need recovery ----------

    [Fact]
    public void JobRecovery_ListsOnlyJobsTheEvidenceBoardLabelsNeedsRecovery()
    {
        var models = new[] { Model("on-a", "node-a"), Model("on-b", "node-b") };
        Guid failed = Guid.NewGuid(), verified = Guid.NewGuid(), handed = Guid.NewGuid(), restoring = Guid.NewGuid(), running = Guid.NewGuid(),
            interrupted = Guid.NewGuid(), queuedUntouched = Guid.NewGuid(), outsidePlan = Guid.NewGuid();
        ScenarioJob[] jobs =
        [
            Job(failed, ["on-a"], "Failed", JobRecovery.RecoveryRequired, "node-a", unverified: ["on-a"], note: "on-a did not return to Ready",
                startedAt: Now.AddHours(-1)),
            Job(verified, ["on-a"], "Completed", "Verified", "node-a"),
            Job(handed, ["on-a"], "Completed", "Operator takeover", "node-a"),
            Job(restoring, ["on-a"], "Interrupted", "Restoring", "node-a"),
            // Saved as running with a live runner: trials are running, nothing to recover.
            Job(running, ["on-a"], "Running", "Pending", "node-a"),
            // Saved as running with no runner (controller restart): the board reads "Needs recovery" until recovery proves otherwise.
            Job(interrupted, ["on-a"], "Running", "Pending", "node-a", startedAt: Now.AddHours(-2)),
            // Interrupted before it touched a node: nothing to restore.
            Job(queuedUntouched, ["on-a"], "Queued", "No changes", node: null),
            // Restoration failed for a model the job paused but did not test: no deployment row says so, the job header does.
            Job(outsidePlan, ["on-a"], "Completed", JobRecovery.RecoveryRequired, "node-a", unverified: ["bystander"], startedAt: Now.AddHours(-3)),
        ];

        var needing = JobRecovery.From(jobs, id => id == running, models);

        Assert.Equal([failed.ToString("N"), interrupted.ToString("N"), outsidePlan.ToString("N")], needing.Select(j => j.Key).ToArray()); // newest first
        Assert.Equal("on-a did not return to Ready", needing[0].Note);
        Assert.Equal("node-a", needing[0].NodeId);
        Assert.StartsWith("Unverified:", needing[1].Note, StringComparison.Ordinal);
        Assert.StartsWith("Benchmark job · ", needing[1].Name, StringComparison.Ordinal);

        // The reading is the Evidence Board's own.
        var board = BenchmarkJobResults.Build(jobs, [], [], [], id => id == running, _ => false, models.ToDictionary(m => m.Id));
        var labelled = board.Where(g => g.Models.Any(m => m.Restoration == RestorationState.Failed)).Select(g => g.Key);
        Assert.Equal(labelled.Order(), needing.Select(j => j.Key).Where(k => k != outsidePlan.ToString("N")).Order());
    }

    [Fact]
    public async Task JobRecoveryWatch_ReadsTheSavedJobsOncePerCacheWindow_HoweverManyAsk()
    {
        var time = new ManualTime(Now);
        var saved = new List<ScenarioJob> { SampleJob() };
        int reads = 0;
        var watch = new JobRecoveryWatch(_ => { reads++; return Task.FromResult<IReadOnlyList<ScenarioJob>>([.. saved]); }, _ => false, time);

        for (int i = 0; i < 20; i++)
        {
            Assert.Single(await watch.GetAsync(null));
        }

        Assert.Equal(1, reads);
        Assert.Equal(1, watch.Reads);

        // Recovered meanwhile: seen at the next read, not before.
        saved[0] = saved[0] with { Restoration = "Verified", Roster = null };
        time.Advance(JobRecoveryWatch.CacheFor - TimeSpan.FromSeconds(1));
        Assert.Single(await watch.GetAsync(null));
        time.Advance(TimeSpan.FromSeconds(1));
        Assert.Empty(await watch.GetAsync(null));
        Assert.Equal(2, reads);
    }

    [Fact]
    public async Task JobRecoveryWatch_AFailedRead_AnswersEmpty_AndIsNotRetriedBeforeTheNextWindow()
    {
        var time = new ManualTime(Now);
        int reads = 0;
        bool broken = true;
        var watch = new JobRecoveryWatch(_ =>
        {
            reads++;
            return broken ? throw new IOException("disk gone") : Task.FromResult<IReadOnlyList<ScenarioJob>>([SampleJob()]);
        }, _ => false, time);

        Assert.Empty(await watch.GetAsync(null));
        Assert.Empty(await watch.GetAsync(null));
        Assert.Equal(1, reads);

        broken = false;
        time.Advance(JobRecoveryWatch.CacheFor);
        Assert.Single(await watch.GetAsync(null));
    }

    // ---------- Reading through the services ----------

    [Fact]
    public async Task ReadAsync_ListsThePendingNodeAndTheJob_WhileTheNodeViewsOfOtherCallersStayAsTheyWere()
    {
        var snapshot = SampleSnapshot();
        var registry = new ListOnlyNodeRegistry(
            Record("node-a"), Record("node-b"), Record("node-c"), Record("node-d", approved: false), Record("node-x", revoked: true));
        var cache = new StubNodeCache(Live("node-a", NodeState.Online), Live("node-b", NodeState.Degraded), Live("node-c", NodeState.Online));
        await using var services = new ServiceCollection()
            .AddSingleton<INodeRegistry>(registry)
            .AddSingleton<INodeStatusCache>(cache)
            .AddSingleton(new JobRecoveryWatch(_ => Task.FromResult<IReadOnlyList<ScenarioJob>>([SampleJob()]), _ => false))
            .BuildServiceProvider();

        var status = await FleetStatus.ReadAsync(services, snapshot, TestContext.Current.CancellationToken);

        Assert.True(status.NodesKnown);
        Assert.Equal(3, status.Models.Ready);
        Assert.Equal(6, status.Models.Total);
        Assert.Equal(4, status.AttentionCount);
        Assert.Equal([GameBuildJob.ToString("N"), "vision-12b", "node-b", "node-d"], status.Attention.Select(a => a.Id).ToArray());
        Assert.Equal(["node-a", "node-b", "node-c"], status.Nodes.Select(n => n.Id).ToArray());

        // The Overview, the Models list and the node filter still read the nodes without the pending one.
        var others = await FleetNodes.ReadAsync(cache, registry, snapshot.Models!, TestContext.Current.CancellationToken);
        Assert.Equal(["node-a", "node-b", "node-c"], others.Rows.Select(n => n.Id).ToArray());
        var all = await FleetNodes.ReadWithPendingAsync(cache, registry, snapshot.Models!, TestContext.Current.CancellationToken);
        Assert.Equal(["node-a", "node-b", "node-c", "node-d"], all.Rows.Select(n => n.Id).ToArray());
    }

    [Fact]
    public async Task ReadAsync_AFailedNodeOrJobRead_DoesNotThrow_AndLeavesThatPartEmpty()
    {
        var snapshot = SampleSnapshot();
        await using var services = new ServiceCollection()
            .AddSingleton<INodeStatusCache>(new StubNodeCache { Fail = true })
            .AddSingleton(new JobRecoveryWatch(_ => throw new UnauthorizedAccessException("no access"), _ => false))
            .BuildServiceProvider();

        var status = await FleetStatus.ReadAsync(services, snapshot, TestContext.Current.CancellationToken);

        Assert.False(status.NodesKnown);
        Assert.Empty(status.Nodes);
        Assert.Equal(["vision-12b"], status.Attention.Select(a => a.Id).ToArray()); // what could be read is still counted
        Assert.Equal(3, status.Models.Ready);
    }

    [Fact]
    public async Task ReadAsync_ARegistryThatCannotBeRead_KeepsTheCachedNodes_AndSaysTheNodeCountIsNotKnown()
    {
        await using var services = new ServiceCollection()
            .AddSingleton<INodeRegistry>(new ThrowingNodeRegistry())
            .AddSingleton<INodeStatusCache>(new StubNodeCache(Live("node-b", NodeState.Offline)))
            .BuildServiceProvider();

        var status = await FleetStatus.ReadAsync(services, SampleSnapshot(), TestContext.Current.CancellationToken);

        Assert.False(status.NodesKnown);
        Assert.Equal(["vision-12b", "node-b"], status.Attention.Select(a => a.Id).ToArray());
    }

    [Fact]
    public async Task ReadAsync_WithoutAnyService_IsCalm()
    {
        await using var services = new ServiceCollection().BuildServiceProvider();
        var nothing = new LiveSnapshot(Now, LiveNeeds.Models | LiveNeeds.Statuses, null, null, null, new Dictionary<string, ModelKpis>(), null, null, null);

        var status = await FleetStatus.ReadAsync(services, nothing, TestContext.Current.CancellationToken);

        Assert.Equal(0, status.AttentionCount);
        Assert.Equal(0, status.Models.Total);
        Assert.False(status.ModelStatesKnown);
        Assert.False(status.NodesKnown);
    }

    // ---------- Builders ----------

    private static ModelDefinition Model(string id, string? node, string? servedName = null) => new()
    {
        Id = id,
        ServedName = servedName ?? id,
        ModelPath = "checkpoint",
        MemoryBudgetGiB = 8,
        Placement = node is null ? null : new ModelPlacement(node, null),
    };

    private static LiveSnapshot Snapshot(IReadOnlyList<ModelDefinition> models, IEnumerable<ModelStatus>? statuses,
        IReadOnlyDictionary<string, ModelKpis>? latest = null) =>
        new(Now, LiveNeeds.Models | LiveNeeds.Statuses, models, statuses?.ToDictionary(s => s.Id, StringComparer.Ordinal), null,
            latest ?? new Dictionary<string, ModelKpis>(), null, null, null);

    private static Nodes.NodeRow Node(string id, NodeState state, bool draining = false, IReadOnlyList<string>? reasons = null) =>
        new() { Id = id, Name = id, State = state, Draining = draining, Reasons = reasons ?? [] };

    private static NodeRecord Record(string id, bool approved = true, bool revoked = false) =>
        ListOnlyNodeRegistry.Node(id, revoked) with { Approved = approved };

    private static NodeLiveStatus Live(string id, NodeState state) => new() { NodeId = id, NodeUid = id + "-uid", State = state, LastContact = Now };

    private static ScenarioJob Job(Guid id, string[] models, string evaluation, string restoration, string? node,
        string[]? unverified = null, string? suite = null, string? note = null, DateTimeOffset? startedAt = null) =>
        new(id, new ScenarioPlan([Guid.NewGuid()], models, [8192], 3, PresetProtocol: false), [], startedAt ?? Now.AddDays(-1),
            Evaluation: evaluation, Restoration: restoration, NodeId: node,
            Roster: unverified is null ? null : new ScenarioRoster([], [], unverified, unverified),
            RecoveryNote: note, SuiteName: suite);

    /// <summary>Five minutes of samples, every 5 s, with requests running the whole time (<see cref="MirbadLLM.Orchestration.ModelProgress"/>).</summary>
    private static List<ModelSample> Samples(double running, double generation)
    {
        var kpis = new ModelKpis(new ModelMetrics(running, 0, 0.1, generation, 0), 0, null, null, null, null, null, null, 0, new Dictionary<string, double>(), 0);
        return [.. Enumerable.Range(0, 73).Select(i => new ModelSample(Now.AddMinutes(-6).AddSeconds(i * 5), kpis))];
    }

    private sealed class ManualTime(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }

    private sealed class StubNodeCache(params NodeLiveStatus[] nodes) : INodeStatusCache
    {
        public bool Fail { get; init; }

        public long Version => 1;

        public IReadOnlyList<NodeLiveStatus> ListNodes() => Fail ? throw new InvalidOperationException("cache down") : nodes;

        public NodeLiveStatus? GetNode(string nodeId) => nodes.FirstOrDefault(n => n.NodeId == nodeId);

        public NodeModelRuntime? GetRuntime(string modelId) => null;

        public IReadOnlyList<NodeModelRuntime> ListRuntimes(string? nodeId = null) => [];

        public ServedModelRoute? ResolveServedName(string servedName) => null;

        public Task RefreshModelAsync(string modelId, CancellationToken ct = default) => Task.CompletedTask;

        public Task RefreshNodeAsync(string nodeId, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class ThrowingNodeRegistry : INodeRegistry
    {
        public Task<IReadOnlyList<NodeRecord>> ListAsync(CancellationToken ct = default) => throw new IOException("nodes.json is locked");

        public Task<NodeRecord?> GetAsync(string id, CancellationToken ct = default) => throw new NotSupportedException();

        public Task UpsertAsync(NodeRecord node, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<NodeRecord?> UpdateAsync(string id, Func<NodeRecord, NodeRecord> update, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<bool> RevokeAsync(string id, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<bool> DeleteAsync(string id, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<JoinTokenIssue> CreateJoinTokenAsync(string nodeId, TimeSpan lifetime, JoinTokenPurpose purpose, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<JoinTokenConsumption> TryConsumeJoinTokenAsync(string token, string nodeId, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<JoinTokenRecord>> ListJoinTokensAsync(CancellationToken ct = default) => throw new NotSupportedException();
    }
}
