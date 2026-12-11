using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.Orchestration.Recovery;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Layout;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// What the Activity button counts and the Activity panel lists (redesign changes.md shell items 2 and 3; review SH-03,
/// SH-05): the attention list, then what runs and what finished today, read only from sources that call no agent.
/// The fleet is the design's sample (KIT.md).
/// </summary>
public sealed class ActivityFeedTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 14, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Today = new(2026, 12, 10, 0, 0, 0, TimeSpan.Zero);
    private static readonly Guid Invoice = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private static readonly Guid GameBuild = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");

    private static readonly (string Id, string ServedName, string Node, ModelState State)[] SampleModels =
    [
        ("example-8b", "example-8b-instruct", "node-a", ModelState.Ready),
        ("coder-30b", "example-coder-30b", "node-a", ModelState.Ready),
        ("planner-3b", "example-planner-3b", "node-a", ModelState.Starting),
        ("embed-small", "example-embed-small", "node-b", ModelState.Ready),
        ("vision-12b", "example-vision-12b", "node-b", ModelState.Failed),
        ("chat-4b-mlx", "example-4b-mlx", "node-c", ModelState.Stopped),
    ];

    private static ModelDefinition Model(string id, string? node, string? servedName = null) => new()
    {
        Id = id,
        ServedName = servedName ?? id,
        ModelPath = "checkpoint",
        MemoryBudgetGiB = 8,
        Placement = node is null ? null : new ModelPlacement(node, null),
    };

    private static LiveSnapshot Snapshot(IReadOnlyList<MaintenanceState>? windows = null, DateTimeOffset? startingSince = null) => new(
        Now, LiveNeeds.Models | LiveNeeds.Statuses,
        [.. SampleModels.Select(m => Model(m.Id, m.Node, m.ServedName))],
        SampleModels.ToDictionary(m => m.Id,
            m => new ModelStatus(m.Id, m.State, Since: m.State == ModelState.Starting ? startingSince ?? Now.AddSeconds(-102) : null,
                Error: m.State == ModelState.Failed ? "CUDA out of memory on GPU 1" : null), StringComparer.Ordinal),
        null, new Dictionary<string, ModelKpis>(), null, windows is { Count: > 0 } ? windows[0] : null, null, windows);

    private static Nodes.NodeRow Node(string id, NodeState state, IReadOnlyList<string>? reasons = null) =>
        new() { Id = id, Name = id, State = state, Reasons = reasons ?? [] };

    private static Nodes.NodeRow[] SampleNodes() =>
    [
        Node("node-a", NodeState.Online),
        Node("node-b", NodeState.Degraded, ["agent outdated (0.9.2, master 0.9.4)"]),
        Node("node-c", NodeState.Online),
        Node("node-d", NodeState.PendingApproval),
    ];

    private static ScenarioJob Suite(Guid id, string name, string evaluation, DateTimeOffset startedAt, string[] models, string? node = null,
        string? activeModel = null, string restoration = "No changes") =>
        new(id, new ScenarioPlan([Guid.NewGuid()], models, [8192], 3, PresetProtocol: false), [], startedAt,
            Evaluation: evaluation, Restoration: restoration, NodeId: node, ActiveModel: activeModel, SuiteName: name,
            Roster: restoration == JobRecovery.RecoveryRequired ? new ScenarioRoster([], [], ["planner-3b"], ["planner-3b"]) : null,
            RecoveryNote: restoration == JobRecovery.RecoveryRequired ? "planner-3b did not return to Ready within 300 s" : null);

    private static JobSnapshot Job(string jobId, JobKind kind, string model, string node, string phase = "Benchmarking: N=8, run 2 of 3",
        int step = 7, int total = 15, bool cancelling = false) =>
        new(jobId, kind, model, Now.AddMinutes(-6), Now.AddMinutes(9), phase, step, total, null, 0, 0, [], null, cancelling, NodeId: node);

    private static ActivityFeed Feed(ActivitySources sources, LiveSnapshot? snapshot = null, IEnumerable<JobRecovery>? recovery = null)
    {
        snapshot ??= Snapshot();
        var status = FleetStatus.Build(snapshot, SampleNodes(), recovery ?? [], history: null);
        return ActivityFeed.Build(status, snapshot, sources, Now, Today);
    }

    private static string Href(ActivityEntry entry, string label) => entry.Actions.Single(a => a.Label == label).Href;

    // ---------- The count and its words ----------

    [Fact]
    public void TheSampleFleet_NeedsYouFour_AndTheStartingModelIsRunning()
    {
        var failedJob = Suite(GameBuild, "Game build suite", "Failed", Now.AddDays(-1), ["coder-30b"], "node-a", restoration: JobRecovery.RecoveryRequired);
        var recovery = JobRecovery.From([failedJob], _ => false, Snapshot().Models);
        var running = Suite(Invoice, "Invoice suite", "Running", Now.AddMinutes(-25), ["example-8b", "coder-30b", "chat-4b-mlx"], "node-a", "example-8b-instruct");

        var feed = Feed(new ActivitySources { Suites = [running, failedJob], IsSuiteRunning = id => id == Invoice }, recovery: recovery);

        Assert.Equal(4, feed.NeedsYou);
        Assert.True(feed.AnyFailed);
        Assert.Equal("4 need you", feed.NeedsYouLabel);
        Assert.Equal("Activity: 4 need you, 2 running", feed.Summary);

        // The model that is only Starting is under Running, with its clock, and not on the attention list.
        Assert.DoesNotContain(feed.Status.Attention, a => a.Id == "planner-3b");
        var starting = feed.Running.Single(e => e.Key == "model-planner-3b");
        Assert.Equal("example-planner-3b is starting on node-a", starting.What);
        Assert.Equal(Now.AddSeconds(-102), starting.Since);
        Assert.Equal("models/planner-3b/logs", Href(starting, "Logs"));

        // The job that needs recovery is said once, under Needs you; it is not also "finished".
        Assert.DoesNotContain(feed.Finished, e => e.Key == $"suite-{GameBuild:N}");
        Assert.DoesNotContain(feed.Running, e => e.Key == $"suite-{GameBuild:N}");
    }

    [Theory]
    [InlineData(0, "Nothing needs you", "Activity: nothing needs you, nothing running")]
    [InlineData(1, "1 needs you", "Activity: 1 needs you, nothing running")]
    [InlineData(3, "3 need you", "Activity: 3 need you, nothing running")]
    public void TheLabel_SaysZeroOneAndSeveral(int count, string label, string summary)
    {
        var attention = Enumerable.Range(0, count)
            .Select(i => new AttentionItem(AttentionKind.Node, $"n{i}", $"n{i}", "Degraded", ObjectLinks.Node($"n{i}"))).ToList();
        var feed = new ActivityFeed(new FleetStatus { Attention = attention }, [], []);

        Assert.Equal(count, feed.NeedsYou);
        Assert.Equal(label, feed.NeedsYouLabel);
        Assert.Equal(summary, feed.Summary);
        Assert.False(feed.AnyFailed); // degraded nodes are warnings: the count is not drawn as a failure
    }

    // ---------- Running ----------

    [Fact]
    public void ARunningSuite_IsOneLine_WithItsNodeJobFoldedIn_AndOpensTheEvidenceBoard()
    {
        var suite = Suite(Invoice, "Invoice suite", "Running", Now.AddMinutes(-25), ["example-8b", "coder-30b", "chat-4b-mlx"], "node-a", "example-8b-instruct");
        var nodeJob = Job("j-1", JobKind.Benchmark, "example-8b", "node-a", phase: "Trial 7 of 15");
        var window = new MaintenanceState("j-1", MaintenanceJobKinds.Benchmark, "example-8b", Now.AddMinutes(-6), Now.AddMinutes(9), "node-a");

        var feed = Feed(new ActivitySources { Suites = [suite], IsSuiteRunning = _ => true, Jobs = [nodeJob] }, Snapshot([window]));

        var line = feed.Running.Single(e => e.Key == $"suite-{Invoice:N}");
        Assert.Equal(JobRecovery.Title(suite), line.What);
        Assert.Equal("3 deployments · now example-8b-instruct · Trial 7 of 15", line.Meta);
        Assert.Equal("node-a is paused", line.Why);
        Assert.Equal(Now.AddMinutes(9), line.Until);
        Assert.Equal($"jobs?job={Invoice:N}", Href(line, "Watch"));
        Assert.Equal(ActivityTone.Run, line.Tone);

        // The suite's benchmark job and its pause are part of that line, not lines of their own.
        Assert.DoesNotContain(feed.Running, e => e.Key == "job-j-1" || e.Key == "pause-j-1");
    }

    [Fact]
    public void ASuiteSavedAsRunningWithNoRunner_IsNotRunning()
    {
        var stale = Suite(Invoice, "Invoice suite", "Running", Now.AddHours(-2), ["example-8b"], "node-a");

        var feed = Feed(new ActivitySources { Suites = [stale], IsSuiteRunning = _ => false });

        Assert.DoesNotContain(feed.Running, e => e.Key.StartsWith("suite-", StringComparison.Ordinal));
        Assert.EndsWith(" was interrupted", feed.Finished.Single(e => e.Key == $"suite-{Invoice:N}").What, StringComparison.Ordinal);
    }

    [Fact]
    public void ABenchmarkAndATuningJob_NameTheModelTheNodeThePhaseAndTheTimeLeft()
    {
        var bench = Job("j-b", JobKind.Benchmark, "embed-small", "node-b");
        var tune = Job("j-t", JobKind.Tuning, "example-8b", "node-a", phase: "Starting MTP × 2", step: 2, total: 8);
        var window = new MaintenanceState("j-t", MaintenanceJobKinds.Tuning, "example-8b", Now.AddMinutes(-6), Now.AddMinutes(9));

        var feed = Feed(new ActivitySources { Jobs = [bench, tune] }, Snapshot([window]));

        var b = feed.Running.Single(e => e.Key == "job-j-b");
        Assert.Equal("Benchmark of example-embed-small on node-b", b.What);
        Assert.Equal("Benchmarking: N=8, run 2 of 3 · about 9 min left", b.Meta);
        Assert.Equal(7d / 15, b.Progress!.Value, 3);
        Assert.Null(b.Why); // no window holds this job's id
        Assert.Equal("models/embed-small/benchmark", Href(b, "Watch"));

        var t = feed.Running.Single(e => e.Key == "job-j-t");
        Assert.Equal("Tuning of example-8b-instruct on node-a", t.What);
        Assert.Equal("The API is paused", t.Why); // a window without a node pauses everything
        Assert.Equal("models/example-8b/tune", Href(t, "Watch"));
    }

    [Fact]
    public void AJobThatIsBeingStopped_SaysSo_AndGivesNoTimeLeft()
    {
        var feed = Feed(new ActivitySources { Jobs = [Job("j-b", JobKind.Benchmark, "embed-small", "node-b", cancelling: true)] });

        Assert.Equal("Stopping", feed.Running.Single(e => e.Key == "job-j-b").Meta);
    }

    [Fact]
    public void EveryOpenPause_IsListed_ARestoreAndAJobWaitingForItsRestorationToo()
    {
        var restore = new MaintenanceState("restore-1", MaintenanceJobKinds.Restore, "", Now.AddMinutes(-1), Now.AddMinutes(4));
        var waiting = new MaintenanceState($"{ModelJobService.ScenarioRecoveryWindowPrefix}{GameBuild:N}", MaintenanceJobKinds.Benchmark,
            "serving restoration", Now.AddHours(-1), Now.AddHours(-1), "node-a");

        var feed = Feed(new ActivitySources(), Snapshot([restore, waiting]));

        var first = feed.Running.Single(e => e.Key == "pause-restore-1");
        Assert.Equal("A backup is being restored", first.What);
        Assert.Equal("The API is paused", first.Why);
        Assert.Equal("backup?tab=restore", Href(first, "Open Restore"));

        var second = feed.Running.Single(e => e.Key == $"pause-recover-{GameBuild:N}");
        Assert.Equal("A job waits for its serving restoration", second.What);
        Assert.Equal("node-a is paused", second.Why);
        Assert.Null(second.Until); // it lasts until the operator acts
        Assert.Equal($"jobs?job={GameBuild:N}", Href(second, "Open job"));
        Assert.Equal(ActivityTone.Warn, second.Tone);
    }

    [Fact]
    public void AStoppingModel_IsRunningToo()
    {
        var snapshot = Snapshot() with
        {
            Statuses = new Dictionary<string, ModelStatus> { ["coder-30b"] = new("coder-30b", ModelState.Stopping) },
        };

        var feed = Feed(new ActivitySources(), snapshot);

        var line = Assert.Single(feed.Running);
        Assert.Equal("example-coder-30b is stopping on node-a", line.What);
        Assert.Equal("models/coder-30b/overview", Href(line, "Open model"));
    }

    [Fact]
    public void WithOneNode_TheNodeIsNotNamed()
    {
        var snapshot = Snapshot();
        var status = FleetStatus.Build(snapshot, [Node("node-a", NodeState.Online)], [], history: null);

        var feed = ActivityFeed.Build(status, snapshot, new ActivitySources { Jobs = [Job("j-b", JobKind.Benchmark, "example-8b", "node-a")] }, Now, Today);

        Assert.Equal("Benchmark of example-8b-instruct", feed.Running.Single(e => e.Key == "job-j-b").What);
        Assert.Equal("example-planner-3b is starting", feed.Running.Single(e => e.Key == "model-planner-3b").What);
    }

    // ---------- Finished today ----------

    [Fact]
    public void TodaysBackup_IsListedWithItsFile_AndAFailedOneLeadsToBackups()
    {
        var ok = new BackupRunResult(Today.AddHours(3), true, "mirbadllm-backup-node-a-20261210-030000.json", 2_516_582, HasSecrets: true, Pruned: 1, Error: null);
        var done = Feed(new ActivitySources { LastBackup = ok }).Finished.Single(e => e.Key == "backup");
        Assert.Equal("Backup succeeded", done.What);
        Assert.Equal(Today.AddHours(3), done.At);
        Assert.Equal($"mirbadllm-backup-node-a-20261210-030000.json · {UiFormat.Bytes(2_516_582)}", done.Meta);
        Assert.Equal(ActivityTone.Ok, done.Tone);
        Assert.Empty(done.Actions);

        var bad = new BackupRunResult(Today.AddHours(3), false, null, 0, false, 0, "System.IO.IOException: The device is not ready");
        var failed = Feed(new ActivitySources { LastBackup = bad }).Finished.Single(e => e.Key == "backup");
        Assert.Equal("Backup failed", failed.What);
        Assert.Equal(ActivityTone.Bad, failed.Tone);
        Assert.Equal("backup", Href(failed, "Open Backups"));
        Assert.DoesNotContain("IOException", $"{failed.What} {failed.Why} {failed.Meta}", StringComparison.Ordinal); // never the raw error

        var yesterday = ok with { At = Today.AddHours(-21) };
        Assert.Empty(Feed(new ActivitySources { LastBackup = yesterday }).Finished);
    }

    [Fact]
    public void TheLastJobsOfToday_AreListedNewestFirst_EachWithItsPage()
    {
        var tuned = new JobOutcome("j-t", JobKind.Tuning, "example-8b", "run-1", "Completed", Today.AddHours(9), null);
        var failed = new JobOutcome("j-b", JobKind.Benchmark, "embed-small", "run-2", "Failed", Today.AddHours(11), "Traceback (most recent call last)…");
        var cancelled = new JobOutcome("j-c", JobKind.Benchmark, "coder-30b", "run-3", "Cancelled", Today.AddHours(10), null);
        var old = new JobOutcome("j-o", JobKind.Benchmark, "coder-30b", "run-0", "Completed", Today.AddHours(-2), null);

        var finished = Feed(new ActivitySources { Outcomes = [tuned, failed, cancelled, old] }).Finished;

        Assert.Equal(["outcome-j-b", "outcome-j-c", "outcome-j-t"], finished.Select(e => e.Key).ToArray());
        Assert.Equal("Benchmark of example-embed-small failed", finished[0].What);
        Assert.Equal(ActivityTone.Bad, finished[0].Tone);
        Assert.Equal("The model's Benchmark page shows the cause.", finished[0].Why);
        Assert.Equal("models/embed-small/benchmark", Href(finished[0], "Open"));
        Assert.Equal("Benchmark of example-coder-30b was cancelled", finished[1].What);
        Assert.Equal(ActivityTone.Warn, finished[1].Tone);
        Assert.Equal("Tuning of example-8b-instruct completed", finished[2].What);
        Assert.Equal(Today.AddHours(9), finished[2].At);
        Assert.Equal("models/example-8b/tune", Href(finished[2], "Results"));
    }

    [Theory]
    [InlineData("Completed", "completed", ActivityTone.Ok)]
    [InlineData("Partial", "completed in part", ActivityTone.Warn)]
    [InlineData("Failed", "failed", ActivityTone.Bad)]
    [InlineData("Cancelled", "was cancelled", ActivityTone.Warn)]
    [InlineData("Interrupted", "was interrupted", ActivityTone.Warn)]
    public void ASuiteThatStartedTodayAndEnded_IsListedWithItsOutcome(string evaluation, string word, ActivityTone tone)
    {
        var suite = Suite(Invoice, "Invoice suite", evaluation, Today.AddHours(8), ["example-8b"]);
        var before = Suite(Guid.NewGuid(), "Old suite", "Completed", Today.AddHours(-3), ["example-8b"]);

        var line = Assert.Single(Feed(new ActivitySources { Suites = [suite, before] }).Finished);

        Assert.Equal($"{JobRecovery.Title(suite)} {word}", line.What);
        Assert.Equal(tone, line.Tone);
        Assert.Equal($"jobs?job={Invoice:N}", Href(line, "Open job"));
    }

    // ---------- The saved jobs are read once for every tab ----------

    [Fact]
    public async Task TheSavedJobs_AreReadAtMostOncePerCacheTime_AndAFailedReadAnswersEmpty()
    {
        var time = new ManualTime(Now);
        var open = Suite(Invoice, "Invoice suite", "Running", Now.AddDays(-2), ["example-8b"]);
        var today = Suite(Guid.NewGuid(), "Morning suite", "Completed", Today.AddHours(8), ["example-8b"]);
        var old = Suite(Guid.NewGuid(), "Old suite", "Completed", Today.AddDays(-3), ["example-8b"]);
        bool fail = false;
        var suites = new ActivitySuites(_ => fail ? throw new IOException("disk") : Task.FromResult<IReadOnlyList<ScenarioJob>>([open, today, old]), time);

        var first = await suites.GetAsync(Today);
        var second = await suites.GetAsync(Today);

        // A job that is still open is kept whatever its age; a settled one only when it started today.
        Assert.Equal([open.Id, today.Id], first.Select(j => j.Id).ToArray());
        Assert.Equal(first.Count, second.Count);
        Assert.Equal(1, suites.Reads);

        time.Advance(ActivitySuites.CacheFor);
        fail = true;
        Assert.Empty(await suites.GetAsync(Today));
        Assert.Equal(2, suites.Reads);
    }

    private sealed class ManualTime(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}
