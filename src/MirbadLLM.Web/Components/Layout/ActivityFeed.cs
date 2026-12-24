using System.Globalization;
using System.Runtime.CompilerServices;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.Orchestration.Recovery;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.Web.Components.Layout;

/// <summary>How a line of the Activity panel is coloured: its icon, never the text alone.</summary>
public enum ActivityTone
{
    /// <summary>Failed.</summary>
    Bad,

    /// <summary>Needs a look, or ended without finishing.</summary>
    Warn,

    /// <summary>In progress.</summary>
    Run,

    /// <summary>Done.</summary>
    Ok,
}

/// <summary>One line of the Activity panel under "Running" or "Finished today".</summary>
/// <param name="Key">Stable key of the line (a job id, a model id), for the renderer and the tests.</param>
/// <param name="Tone">The icon's colour.</param>
/// <param name="Icon">The icon's name (<see cref="IconPaths"/>).</param>
/// <param name="What">The sentence: what runs or what ended, with the object's name.</param>
public sealed record ActivityEntry(string Key, ActivityTone Tone, string Icon, string What)
{
    /// <summary>When it ended; printed after <see cref="What"/> as "at 03:00" in the viewer's time.</summary>
    public DateTimeOffset? At { get; init; }

    /// <summary>A second sentence in plain words: what the job pauses, or where the cause is.</summary>
    public string? Why { get; init; }

    /// <summary>Printed after <see cref="Why"/> as "until about 14:05" in the viewer's time.</summary>
    public DateTimeOffset? Until { get; init; }

    /// <summary>Figures of the line: the phase, the time left, a file name.</summary>
    public string? Meta { get; init; }

    /// <summary>Since when it is in progress; printed as a running clock, "1:42 elapsed".</summary>
    public DateTimeOffset? Since { get; init; }

    /// <summary>How far a job is, 0 to 1; null when the product does not know.</summary>
    public double? Progress { get; init; }

    /// <summary>The line's buttons.</summary>
    public IReadOnlyList<AttentionAction> Actions { get; init; } = [];
}

/// <summary>
/// What the Activity panel lists beyond the attention list, read from memory and from the saved job records. A
/// composition without the job and backup services (a test) can register one of these and it is used as it is.
/// </summary>
public sealed record ActivitySources
{
    /// <summary>The running benchmark and tuning jobs (<see cref="ModelJobService.Running"/>).</summary>
    public IReadOnlyList<JobSnapshot> Jobs { get; init; } = [];

    /// <summary>Saved suite jobs that run or started today (<see cref="ActivitySuites"/>).</summary>
    public IReadOnlyList<ScenarioJob> Suites { get; init; } = [];

    /// <summary>Whether a runner is live for a suite job (<see cref="ModelJobService.IsScenarioPlanRunning"/>).</summary>
    public Func<Guid, bool> IsSuiteRunning { get; init; } = _ => false;

    /// <summary>How the last benchmark or tuning job of each node ended (<see cref="ModelJobService.LastOutcomeOnNode"/>).</summary>
    public IReadOnlyList<JobOutcome> Outcomes { get; init; } = [];

    /// <summary>The last backup run since the master started (<see cref="BackupScheduler.LastRun"/>).</summary>
    public BackupRunResult? LastBackup { get; init; }
}

/// <summary>
/// The saved suite jobs the Activity panel can name, cheap enough to ask on every refresh: one read of the job records
/// (the files under <c>scenario-jobs</c>) at most every <see cref="CacheFor"/> for the whole process, however many tabs
/// ask. No agent is called. A failed read answers an empty list until the next read.
/// </summary>
public sealed class ActivitySuites
{
    /// <summary>How long one read of the saved jobs is reused.</summary>
    public static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(15);

    private static readonly ConditionalWeakTable<BenchmarkStore, ActivitySuites> PerStore = [];

    private readonly Func<CancellationToken, Task<IReadOnlyList<ScenarioJob>>> _readJobs;
    private readonly TimeProvider _time;
    private readonly Lock _gate = new();
    private Task<IReadOnlyList<ScenarioJob>>? _read;
    private DateTimeOffset _readAt;

    /// <param name="readJobs">Reads the saved jobs (<see cref="BenchmarkStore.ScenarioJobsAsync"/>).</param>
    /// <param name="time">Clock for the cache; the system clock when null.</param>
    public ActivitySuites(Func<CancellationToken, Task<IReadOnlyList<ScenarioJob>>> readJobs, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(readJobs);
        _readJobs = readJobs;
        _time = time ?? TimeProvider.System;
    }

    /// <summary>Disk reads so far (for tests).</summary>
    public int Reads { get; private set; }

    /// <summary>The one reader of <paramref name="store"/> in this process.</summary>
    public static ActivitySuites For(BenchmarkStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        return PerStore.GetValue(store, s => new ActivitySuites(s.ScenarioJobsAsync));
    }

    /// <summary>The saved jobs that are queued or running, and those that started at or after <paramref name="since"/>.</summary>
    public async Task<IReadOnlyList<ScenarioJob>> GetAsync(DateTimeOffset since)
    {
        try
        {
            var jobs = await ReadAsync().ConfigureAwait(false);
            return [.. jobs.Where(j => IsOpen(j) || j.StartedAt >= since)];
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return []; // the shell never fails over the job list; the Evidence Board reports a read problem itself
        }
    }

    /// <summary>True for a job saved as queued or running.</summary>
    public static bool IsOpen(ScenarioJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        return job.Evaluation is "Queued" or "Running";
    }

    private Task<IReadOnlyList<ScenarioJob>> ReadAsync()
    {
        lock (_gate)
        {
            var now = _time.GetUtcNow();
            if (_read is null || now - _readAt >= CacheFor)
            {
                _readAt = now;
                Reads++;
                // Off the caller's thread and not under its cancellation: the read is shared by every tab.
                _read = Task.Run(() => _readJobs(CancellationToken.None));
            }

            return _read;
        }
    }
}

/// <summary>
/// What the Activity button counts and the Activity panel lists (redesign changes.md shell items 2 and 3; review SH-03,
/// SH-05): what needs the operator (<see cref="FleetStatus.Attention"/>), what is running, and what finished today.
/// <para>Only sources that cost no agent call are read: the running benchmark and tuning jobs and their last outcomes
/// (memory), the open maintenance windows (memory), the model states of the shared snapshot, the last backup run
/// (memory) and the saved suite jobs (<see cref="ActivitySuites"/>). Downloads are not listed: a node's downloads are
/// known only to its agent.</para>
/// </summary>
/// <param name="Status">The counts and the attention list.</param>
/// <param name="Running">Jobs, open pauses and models that are starting or stopping.</param>
/// <param name="Finished">The backup, the jobs and the suites that ended since the master's local midnight.</param>
public sealed record ActivityFeed(FleetStatus Status, IReadOnlyList<ActivityEntry> Running, IReadOnlyList<ActivityEntry> Finished)
{
    /// <summary>Nothing read yet.</summary>
    public static readonly ActivityFeed Empty = new(FleetStatus.Empty, [], []);

    /// <summary>
    /// Needs you's "In progress" line (phase 9, common change 14): <see cref="Running"/> without the lines of a job that is
    /// already on the attention list (a suite, or the pause of a job that waits for its serving restoration), so a job is
    /// told once. Starting models keep their clock (<see cref="ActivityEntry.Since"/>).
    /// </summary>
    public IReadOnlyList<ActivityEntry> InProgress
    {
        get
        {
            var told = Status.AttentionOf(AttentionKind.Job)
                .SelectMany(a => new[] { $"suite-{a.Id}", $"pause-{ModelJobService.ScenarioRecoveryWindowPrefix}{a.Id}" })
                .ToHashSet(StringComparer.Ordinal);
            return [.. Running.Where(e => !told.Contains(e.Key))];
        }
    }

    /// <summary>The count on the Activity button.</summary>
    public int NeedsYou => Status.AttentionCount;

    /// <summary>True when an item on the attention list is a failure; the count is then drawn in the failed colour.</summary>
    public bool AnyFailed => Status.Attention.Any(a => AttentionWords.ToneOf(a) == Tone.Failed);

    /// <summary>"Nothing needs you", "1 needs you", "4 need you".</summary>
    public string NeedsYouLabel => NeedsYou switch
    {
        0 => "Nothing needs you",
        1 => "1 needs you",
        _ => string.Create(CultureInfo.InvariantCulture, $"{NeedsYou} need you"),
    };

    /// <summary>The button's full name: "Activity: 4 need you, 3 running".</summary>
    public string Summary
    {
        get
        {
            string needs = NeedsYou == 0 ? "nothing needs you" : NeedsYouLabel;
            string running = Running.Count == 0 ? "nothing running" : string.Create(CultureInfo.InvariantCulture, $"{Running.Count} running");
            return $"Activity: {needs}, {running}";
        }
    }

    /// <summary>
    /// Reads the fleet status and the sources, then builds the feed. Safe to call on every refresh; never throws over a
    /// failed read (that part is then empty).
    /// </summary>
    public static async Task<ActivityFeed> ReadAsync(IServiceProvider services, LiveSnapshot snapshot, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(snapshot);
        return await ReadAsync(services, snapshot, await FleetStatus.ReadAsync(services, snapshot, ct), ct);
    }

    /// <summary>
    /// The feed over a status the caller already built (the Overview builds its own from its node rows). Never throws over
    /// a failed read of the sources (that part is then empty). <paramref name="ct"/> stops the caller's wait, not the shared
    /// read of the saved jobs, which other tabs use too.
    /// </summary>
    public static async Task<ActivityFeed> ReadAsync(IServiceProvider services, LiveSnapshot snapshot, FleetStatus status, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(status);
        var time = services.GetService<TimeProvider>() ?? TimeProvider.System;
        var local = time.GetLocalNow();
        var today = new DateTimeOffset(local.Date, local.Offset);
        ActivitySources sources;
        try
        {
            sources = services.GetService<ActivitySources>() ?? await ReadSourcesAsync(services, status, today, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            sources = new ActivitySources(); // the shell never fails over a list; the pages report their own read problems
        }

        return Build(status, snapshot, sources, time.GetUtcNow(), today);
    }

    private static async Task<ActivitySources> ReadSourcesAsync(IServiceProvider services, FleetStatus status, DateTimeOffset today, CancellationToken ct)
    {
        var jobs = services.GetService<ModelJobService>();
        var outcomes = new List<JobOutcome>();
        if (jobs is not null)
        {
            foreach (string node in status.Nodes.Select(n => n.Id).Append(jobs.BootstrapNodeId).Distinct(StringComparer.Ordinal))
            {
                if (jobs.LastOutcomeOnNode(node) is { } outcome && outcomes.TrueForAll(o => o.JobId != outcome.JobId))
                {
                    outcomes.Add(outcome);
                }
            }
        }

        return new ActivitySources
        {
            Jobs = jobs?.Running ?? [],
            Suites = services.GetService<BenchmarkStore>() is { } store ? await ActivitySuites.For(store).GetAsync(today).WaitAsync(ct) : [],
            IsSuiteRunning = jobs is null ? _ => false : jobs.IsScenarioPlanRunning,
            Outcomes = outcomes,
            LastBackup = services.GetService<BackupScheduler>()?.LastRun,
        };
    }

    /// <summary>The feed from what was already read. Never calls a service.</summary>
    /// <param name="status">The counts and the attention list.</param>
    /// <param name="snapshot">Models, their states and the open maintenance windows.</param>
    /// <param name="sources">Jobs, suites, outcomes and the last backup.</param>
    /// <param name="now">The time the clocks and "left" figures are measured against.</param>
    /// <param name="today">The start of today: what ended before it is not listed.</param>
    public static ActivityFeed Build(FleetStatus status, LiveSnapshot snapshot, ActivitySources sources, DateTimeOffset now, DateTimeOffset today)
    {
        ArgumentNullException.ThrowIfNull(status);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(sources);
        var models = new Dictionary<string, ModelDefinition>(StringComparer.Ordinal);
        foreach (var model in snapshot.Models ?? [])
        {
            models[model.Id] = model;
        }

        bool several = status.Nodes.Count > 1;
        string Served(string id) => models.TryGetValue(id, out var m) ? m.ServedName : id;
        string NodeName(string id) => status.Nodes.FirstOrDefault(n => string.Equals(n.Id, id, StringComparison.Ordinal))?.Name ?? id;
        string On(string? nodeId) => several && !string.IsNullOrEmpty(nodeId) ? $" on {NodeName(nodeId)}" : "";
        string Pause(MaintenanceState window) => window.NodeId is { } node ? $"{NodeName(node)} is paused" : "The API is paused";

        var windows = snapshot.Windows;
        MaintenanceState? WindowOf(string? jobId) =>
            jobId is null ? null : windows.FirstOrDefault(w => string.Equals(w.JobId, jobId, StringComparison.Ordinal));

        var running = new List<ActivityEntry>();
        var listed = new HashSet<string>(StringComparer.Ordinal); // ids of the jobs a line already names

        // Suites: a suite holds one node at a time through a benchmark job; that job is part of the suite's line.
        var liveSuites = sources.Suites.Where(s => ActivitySuites.IsOpen(s) && sources.IsSuiteRunning(s.Id)).OrderBy(s => s.StartedAt).ToList();
        foreach (var suite in liveSuites)
        {
            var nodeJob = suite.NodeId is { } node
                ? sources.Jobs.FirstOrDefault(j => j.Kind == JobKind.Benchmark && string.Equals(j.NodeId, node, StringComparison.Ordinal))
                : null;
            if (nodeJob is not null)
            {
                listed.Add(nodeJob.JobId);
            }

            int deployments = suite.Plan.ModelIds.Count;
            var meta = new List<string> { deployments == 1 ? "1 deployment" : string.Create(CultureInfo.InvariantCulture, $"{deployments} deployments") };
            if (!string.IsNullOrEmpty(suite.ActiveModel))
            {
                meta.Add($"now {suite.ActiveModel}");
            }
            else if (nodeJob is null)
            {
                meta.Add("waiting to start");
            }

            if (nodeJob is { Phase.Length: > 0 })
            {
                meta.Add(nodeJob.Phase);
            }

            var window = WindowOf(nodeJob?.JobId);
            running.Add(new ActivityEntry($"suite-{suite.Id:N}", ActivityTone.Run, "state-starting", JobRecovery.Title(suite))
            {
                Meta = string.Join(" · ", meta),
                Why = window is null ? null : Pause(window),
                Until = window?.EstimatedEnd,
                Actions = [new("Watch", ObjectLinks.Job(suite.Id))],
            });
        }

        foreach (var job in sources.Jobs.Where(j => !listed.Contains(j.JobId)))
        {
            listed.Add(job.JobId);
            bool tuning = job.Kind == JobKind.Tuning;
            var meta = new List<string>();
            if (job.Cancelling)
            {
                meta.Add("Stopping");
            }
            else if (!string.IsNullOrEmpty(job.Phase))
            {
                meta.Add(job.Phase);
            }

            if (!job.Cancelling && job.EstimatedEnd > now)
            {
                meta.Add($"{UiFormat.About(job.EstimatedEnd - now)} left");
            }

            var window = WindowOf(job.JobId);
            running.Add(new ActivityEntry($"job-{job.JobId}", ActivityTone.Run, "state-starting",
                $"{(tuning ? "Tuning" : "Benchmark")} of {Served(job.ModelId)}{On(job.NodeId)}")
            {
                Meta = meta.Count == 0 ? null : string.Join(" · ", meta),
                Progress = job.TotalSteps > 0 ? Math.Clamp((double)job.Step / job.TotalSteps, 0, 1) : null,
                Why = window is null ? null : Pause(window),
                Until = window?.EstimatedEnd,
                Actions = [new("Watch", ObjectLinks.ModelJob(job.ModelId, tuning))],
            });
        }

        // A pause no running job above holds: a restore, or a job that waits for its serving restoration.
        foreach (var window in windows.Where(w => !listed.Contains(w.JobId)))
        {
            string href = ObjectLinks.Paused(window);
            if (string.Equals(window.JobKind, MaintenanceJobKinds.Restore, StringComparison.Ordinal))
            {
                running.Add(new ActivityEntry($"pause-{window.JobId}", ActivityTone.Run, "pause", "A backup is being restored")
                {
                    Why = Pause(window),
                    Until = window.EstimatedEnd,
                    Actions = [new("Open Restore", href)],
                });
            }
            else if (window.JobId.StartsWith(ModelJobService.ScenarioRecoveryWindowPrefix, StringComparison.Ordinal))
            {
                running.Add(new ActivityEntry($"pause-{window.JobId}", ActivityTone.Warn, "pause", "A job waits for its serving restoration")
                {
                    Why = Pause(window),
                    Actions = [new("Open job", href)],
                });
            }
            else
            {
                bool tuning = string.Equals(window.JobKind, MaintenanceJobKinds.Tuning, StringComparison.Ordinal);
                running.Add(new ActivityEntry($"pause-{window.JobId}", ActivityTone.Run, "pause",
                    $"{(tuning ? "Tuning" : "Benchmark")} of {Served(window.ModelId)}{On(window.NodeId)}")
                {
                    Why = Pause(window),
                    Until = window.EstimatedEnd,
                    Actions = [new("Watch", href)],
                });
            }
        }

        // Models on their way: Starting is listed here and not under "Needs you" (owner's rule, 11 Dec 2026); Stopping
        // is the same kind of passing state.
        foreach (var model in snapshot.Models ?? [])
        {
            if (snapshot.Statuses?.GetValueOrDefault(model.Id) is not { } state)
            {
                continue;
            }

            if (state.State == ModelState.Starting)
            {
                running.Add(new ActivityEntry($"model-{model.Id}", ActivityTone.Run, "state-starting", $"{model.ServedName} is starting{On(model.Placement?.NodeId)}")
                {
                    Since = state.Since,
                    Actions = [new("Logs", ObjectLinks.ModelLogs(model.Id))],
                });
            }
            else if (state.State == ModelState.Stopping)
            {
                running.Add(new ActivityEntry($"model-{model.Id}", ActivityTone.Run, "state-stopping", $"{model.ServedName} is stopping{On(model.Placement?.NodeId)}")
                {
                    Actions = [new("Open model", ObjectLinks.Model(model.Id))],
                });
            }
        }

        var finished = new List<ActivityEntry>();
        if (sources.LastBackup is { } backup && backup.At >= today)
        {
            finished.Add(backup.Succeeded
                ? new ActivityEntry("backup", ActivityTone.Ok, "state-ready", "Backup succeeded")
                {
                    At = backup.At,
                    Meta = backup.FileName is { Length: > 0 } file ? $"{file} · {UiFormat.Bytes(backup.Bytes)}" : null,
                }
                : new ActivityEntry("backup", ActivityTone.Bad, "state-failed", "Backup failed")
                {
                    At = backup.At,
                    Why = "Backups shows the cause.",
                    Actions = [new("Open Backups", BackupsHref)],
                });
        }

        foreach (var outcome in sources.Outcomes.Where(o => o.FinishedAt >= today).OrderByDescending(o => o.FinishedAt))
        {
            bool tuning = outcome.Kind == JobKind.Tuning;
            var (tone, icon, word) = outcome.Status switch
            {
                "Completed" => (ActivityTone.Ok, "state-ready", "completed"),
                "Cancelled" => (ActivityTone.Warn, "warning", "was cancelled"),
                _ => (ActivityTone.Bad, "state-failed", "failed"),
            };
            finished.Add(new ActivityEntry($"outcome-{outcome.JobId}", tone, icon, $"{(tuning ? "Tuning" : "Benchmark")} of {Served(outcome.ModelId)} {word}")
            {
                At = outcome.FinishedAt,
                Why = tone == ActivityTone.Bad ? $"The model's {(tuning ? "Tune" : "Benchmark")} page shows the cause." : null,
                Actions = [new(tone == ActivityTone.Ok ? "Results" : "Open", ObjectLinks.ModelJob(outcome.ModelId, tuning))],
            });
        }

        // A suite that needs recovery is on the attention list; it is not said twice.
        var attention = status.AttentionOf(AttentionKind.Job).Select(a => a.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var suite in sources.Suites.Where(s => s.StartedAt >= today && !liveSuites.Contains(s)).OrderByDescending(s => s.StartedAt))
        {
            string key = suite.Id.ToString("N");
            if (attention.Contains(key))
            {
                continue;
            }

            var (tone, icon, word) = suite.Evaluation switch
            {
                "Completed" => (ActivityTone.Ok, "state-ready", "completed"),
                "Partial" => (ActivityTone.Warn, "warning", "completed in part"),
                "Failed" => (ActivityTone.Bad, "state-failed", "failed"),
                "Cancelled" => (ActivityTone.Warn, "warning", "was cancelled"),
                _ => (ActivityTone.Warn, "warning", "was interrupted"), // Interrupted, or saved as running with no runner left
            };
            finished.Add(new ActivityEntry($"suite-{key}", tone, icon, $"{JobRecovery.Title(suite)} {word}")
            {
                Actions = [new("Open job", ObjectLinks.Job(suite.Id))],
            });
        }

        return new ActivityFeed(status, running, finished);
    }

    /// <summary>The Backups page (<see cref="NavMap.Operate"/>).</summary>
    private static string BackupsHref => NavMap.Operate.Items.First(i => i.Key == "backup").Href;
}
