using System.Globalization;
using MirbadLLM.Core;

namespace MirbadLLM.Orchestration.Benchmarking;

/// <summary>State of one planned or recorded trial cell.</summary>
public enum TrialCellState { Done, Running, Queued, Failed, Skipped, NotRun }

/// <summary>Whether the serving set was put back the way the job found it, as far as the saved records say.</summary>
public enum RestorationState { NotNeeded, Clear, Pending, Restoring, Restored, Settled, Handover, Failed }

/// <summary>Overall reading of a job for the job list.</summary>
public enum JobOutcomeState { Running, Complete, Attention }

/// <summary>
/// One trial cell: a recorded <see cref="ScenarioTrial"/>, or a planned trial that has not produced a record (queued while
/// the job runs, not run once it stopped). Repetition 0 is a whole window that never ran (skipped or failed to start).
/// </summary>
public sealed record TrialCell(int Window, int Repetition, TrialCellState State, ScenarioTrial? Trial, string? Reason, bool Published)
{
    public double? DecodeTokensPerSecond => Trial?.Sample?.DecodeTokensPerSecond;
}

/// <summary>Medians of the completed trials at one window (never mixed across windows).</summary>
public sealed record WindowSummary(int Window, int Completed, int? Planned, double? DecodeMedian, double? DecodeMin, double? DecodeMax,
    double? ElapsedMedian, double? FirstTokenMedian, string State);

/// <summary>One scenario revision run on one deployment within a job (or one standalone execution).</summary>
public sealed record ScenarioGroup(string Key, Guid Revision, string Title, ScenarioExecution? Execution, string Outcome,
    IReadOnlyList<TrialCell> Cells, IReadOnlyList<WindowSummary> Windows)
{
    public int Done => Cells.Count(c => c.State == TrialCellState.Done);
}

/// <summary>One deployment within a job, with the two questions kept apart: restoration and publication.</summary>
public sealed record ModelGroup(string ModelId, string ServedName, string? NodeId, RuntimeKind? Runtime,
    RestorationState Restoration, string RestorationNote, IReadOnlyList<ScenarioGroup> Scenarios)
{
    public int PublishedTrials => Scenarios.Sum(s => s.Cells.Count(c => c.Published));
    public int CompletedTrials => Scenarios.Sum(s => s.Done);
}

/// <summary>A durable benchmark job (<see cref="ScenarioJob"/>) or the standalone records outside any job.</summary>
public sealed record JobGroup(string Key, ScenarioJob? Job, DateTimeOffset StartedAt, IReadOnlyList<string> ScenarioTitles,
    JobOutcomeState State, IReadOnlyList<ModelGroup> Models)
{
    public bool Standalone => Job is null;

    /// <summary>Saved as queued or running, but no runner is live: shown as interrupted until recovery proves otherwise.</summary>
    public bool Stale { get; init; }
    public int TrialsDone => Models.Sum(m => m.CompletedTrials);
    public int TrialsTotal => Models.Sum(m => m.Scenarios.Sum(s => s.Cells.Count));
    /// <summary>Deployments with nothing pending or failed: restored, settled, handed over, untouched or with nothing to restore.</summary>
    public int SettledModels => Models.Count(m => m.Restoration is not (RestorationState.Pending or RestorationState.Restoring or RestorationState.Failed));

    /// <summary>Deployments whose serving state the records show as restored and verified.</summary>
    public int RestoredModels => Models.Count(m => m.Restoration == RestorationState.Restored);

    /// <summary>Deployments the job never changed (or never reached): nothing to restore, so not counted as restored.</summary>
    public int UnchangedModels => Models.Count(m => m.Restoration is RestorationState.NotNeeded or RestorationState.Clear);
    public int PublishedModels => Models.Count(m => m.PublishedTrials > 0);
}

/// <summary>
/// Groups saved scenario records for the private Jobs screen: durable job → deployment → scenario → trial, from the
/// records on disk only. Planned trials without a record are shown as queued or not run; nothing is synthesized as a
/// measurement. Executions outside any saved job (single sweeps, records older than durable jobs) form one standalone
/// group, so no historical record disappears.
/// </summary>
public static partial class BenchmarkJobResults
{
    public const string StandaloneKey = "standalone";

    /// <summary>
    /// The one cleanup of a saved note, reason or error before a page shows it (review XC-05, owner decision 3 on phase 3):
    /// records saved before jobs stopped saving exception messages can hold one. It drops stack lines ("at …"), an
    /// inner-exception chain ("---&gt; …") and exception type names ("System.IO.IOException: "), and "The model returned
    /// HTTP 503: {json body}" keeps the status and the body's own message ("…HTTP 503: The model is still loading"), never
    /// the raw body. A plain sentence passes unchanged; text that was nothing but a stack reads "The server log has the details.".
    /// </summary>
    public static string? PlainReason(string? error)
    {
        if (string.IsNullOrWhiteSpace(error))
        {
            return error;
        }

        error = WithoutExceptionText(error);
        if (HttpBody().Match(error) is not { Success: true } match)
        {
            return error;
        }

        try
        {
            using var body = System.Text.Json.JsonDocument.Parse(match.Groups["body"].Value);
            var root = body.RootElement;
            string? message = root.ValueKind != System.Text.Json.JsonValueKind.Object ? null
                : root.TryGetProperty("error", out var e) && e.ValueKind == System.Text.Json.JsonValueKind.Object && e.TryGetProperty("message", out var m) && m.ValueKind == System.Text.Json.JsonValueKind.String ? m.GetString()
                : root.TryGetProperty("error", out e) && e.ValueKind == System.Text.Json.JsonValueKind.String ? e.GetString()
                : root.TryGetProperty("message", out m) && m.ValueKind == System.Text.Json.JsonValueKind.String ? m.GetString()
                : root.TryGetProperty("detail", out m) && m.ValueKind == System.Text.Json.JsonValueKind.String ? m.GetString()
                : null;
            string head = match.Groups["head"].Value;
            return string.IsNullOrWhiteSpace(message) ? head : $"{head}: {message.Trim()}"; // the page ends the sentence, as with any saved error
        }
        catch (System.Text.Json.JsonException)
        {
            return error; // not JSON after all: the saved text is all there is
        }
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"^(?<head>.*\bHTTP \d{3})\s*:\s*(?<body>[\{\[].*)$", System.Text.RegularExpressions.RegexOptions.Singleline | System.Text.RegularExpressions.RegexOptions.CultureInvariant, 1000)]
    private static partial System.Text.RegularExpressions.Regex HttpBody();

    /// <summary>A .NET exception type name, with its namespace and an HRESULT when printed ("System.Net.Http.HttpRequestException (0x80004005): ").</summary>
    [System.Text.RegularExpressions.GeneratedRegex(@"(?:\b[A-Za-z_]\w*\.)*\b\w*Exception\b(?:\s*\(0x[0-9A-Fa-f]+\))?\s*:?[ \t]*", System.Text.RegularExpressions.RegexOptions.CultureInvariant, 1000)]
    private static partial System.Text.RegularExpressions.Regex ExceptionType();

    /// <summary>A stack frame ("   at Namespace.Type.Method(Args) in file:line 12") or a stack marker ("--- End of stack trace …").</summary>
    [System.Text.RegularExpressions.GeneratedRegex(@"^\s*(?:at\s+\S+\(.*|at\s+[\w.`<>$]+\.[\w`<>$]+.*|---\s*End of .*)$", System.Text.RegularExpressions.RegexOptions.CultureInvariant, 1000)]
    private static partial System.Text.RegularExpressions.Regex StackLine();

    private static string WithoutExceptionText(string text)
    {
        int inner = text.IndexOf("--->", StringComparison.Ordinal);
        if (inner >= 0)
        {
            text = text[..inner]; // an inner-exception chain is never shown; its outer message is
        }

        var lines = text.Split('\n')
            .Where(line => !StackLine().IsMatch(line))
            .Select(line => ExceptionType().Replace(line, "").Trim())
            .Where(line => line.Length > 0)
            .ToList();
        return lines.Count == 0 ? "The server log has the details." : string.Join("\n", lines);
    }

    /// <summary>
    /// What a job saves instead of an exception's message (owner decision 3 on phase 3): the cause in plain words. An
    /// exception the product throws itself (an <see cref="InvalidOperationException"/>, an <see cref="ArgumentException"/> or a MirbadLLM exception type,
    /// raised from MirbadLLM code) carries the product's own sentence, such as a start refusal, and keeps it through
    /// <see cref="PlainReason"/>; any other exception (a file, a network, a parser, a bug) is named by its kind only. The
    /// caller logs the exception itself.
    /// </summary>
    public static string PlainCause(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        if (IsProductSentence(exception) && PlainReason(exception.Message) is { Length: > 0 } own)
        {
            return own;
        }

        return exception switch
        {
            TimeoutException or OperationCanceledException => "A call did not answer in time.",
            HttpRequestException { StatusCode: { } status } => string.Create(CultureInfo.InvariantCulture, $"A call was answered with HTTP {(int)status}."),
            HttpRequestException or System.Net.Sockets.SocketException => "A node or the model could not be reached.",
            UnauthorizedAccessException or IOException => "A file on this host could not be read or written.",
            System.Text.Json.JsonException or FormatException => "An answer or a saved record could not be read.",
            _ => "An unexpected error stopped it. The server log has the details.",
        };
    }

    private static bool IsProductSentence(Exception exception)
    {
        var type = exception.GetType();
        bool productType = exception is InvalidOperationException or ArgumentException || IsProductAssembly(type.Assembly);
        // The place it was thrown, so a framework InvalidOperationException ("Sequence contains no elements") is not taken for the product's words.
        return productType && exception.TargetSite?.DeclaringType?.Assembly is { } thrownIn && IsProductAssembly(thrownIn);
    }

    private static bool IsProductAssembly(System.Reflection.Assembly assembly) =>
        assembly.GetName().Name?.StartsWith("MirbadLLM", StringComparison.Ordinal) == true;

    /// <summary>
    /// A saved job with its note, recovery note, outcome reasons and baseline errors through <see cref="PlainReason"/>: a
    /// record saved before jobs stopped saving exception messages reads without stack or type names. The file is not changed.
    /// </summary>
    public static ScenarioJob Plain(ScenarioJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        return job with
        {
            Note = PlainReason(job.Note),
            RecoveryNote = PlainReason(job.RecoveryNote),
            Outcomes = job.Outcomes?.Select(o => o with { Reason = PlainReason(o.Reason) }).ToList(),
            Baselines = job.Baselines?.Select(b => b with { Error = PlainReason(b.Error) }).ToList(),
        };
    }

    /// <summary>A saved execution with its note through <see cref="PlainReason"/> (trial errors are cleaned per cell).</summary>
    public static ScenarioExecution Plain(ScenarioExecution run)
    {
        ArgumentNullException.ThrowIfNull(run);
        return run.Note is null ? run : run with { Note = PlainReason(run.Note) };
    }

    public static IReadOnlyList<JobGroup> Build(IReadOnlyList<ScenarioJob> jobs, IReadOnlyList<ScenarioExecution> runs,
        IReadOnlyList<ScenarioRevision> revisions, IReadOnlyList<PublicationRecord> publications,
        Func<Guid, bool> jobRunning, Func<ScenarioExecution, bool> standaloneLive, IReadOnlyDictionary<string, ModelDefinition>? models = null)
    {
        ArgumentNullException.ThrowIfNull(jobs);
        ArgumentNullException.ThrowIfNull(runs);
        ArgumentNullException.ThrowIfNull(revisions);
        ArgumentNullException.ThrowIfNull(publications);
        ArgumentNullException.ThrowIfNull(jobRunning);
        ArgumentNullException.ThrowIfNull(standaloneLive);
        models ??= new Dictionary<string, ModelDefinition>(StringComparer.Ordinal);
        jobs = [.. jobs.Select(Plain)];
        runs = [.. runs.Select(Plain)];
        var published = publications.Where(p => p.Active).Select(p => p.ScenarioTrial).OfType<(Guid, int, int)>().ToHashSet();
        var byRevision = revisions.GroupBy(r => r.Revision).ToDictionary(g => g.Key, g => g.First());
        var jobIds = jobs.Select(j => j.Id).ToHashSet();

        var groups = new List<JobGroup>();
        foreach (var job in jobs.OrderByDescending(j => j.StartedAt))
            groups.Add(BuildJob(job, runs.Where(r => r.JobId == job.Id).ToList(), byRevision, published, jobRunning(job.Id), models));

        var standalone = runs.Where(r => r.JobId is not { } id || !jobIds.Contains(id)).ToList();
        if (standalone.Count > 0)
            groups.Add(BuildStandalone(standalone, published, standaloneLive));
        return groups;
    }

    private static JobGroup BuildJob(ScenarioJob job, List<ScenarioExecution> runs, Dictionary<Guid, ScenarioRevision> revisions,
        HashSet<(Guid, int, int)> published, bool running, IReadOnlyDictionary<string, ModelDefinition> models)
    {
        // Only a live runner makes a job active. A record saved as Queued or Running without one (controller restart,
        // crash) reads as interrupted until recovery resumes it and the runner proves it live.
        bool active = running;
        bool stale = !running && job.Evaluation is "Queued" or "Running";
        var modelIds = job.Plan.ModelIds.Concat(runs.Select(r => r.Model.Id)).Distinct(StringComparer.Ordinal).ToList();
        var revisionOrder = job.Plan.Revisions.Concat(runs.Select(r => r.Scenario.Revision)).Distinct().ToList();

        var result = new List<ModelGroup>();
        foreach (string modelId in modelIds)
        {
            var modelRuns = runs.Where(r => r.Model.Id == modelId).ToList();
            var definition = modelRuns.LastOrDefault()?.Model ?? models.GetValueOrDefault(modelId);
            string? node = NodeOf(modelId, runs, models);
            var scenarios = new List<ScenarioGroup>();
            foreach (var revision in revisionOrder)
            {
                var executions = modelRuns.Where(r => r.Scenario.Revision == revision).OrderBy(r => r.StartedAt).ToList();
                var saved = executions.LastOrDefault()?.Scenario ?? revisions.GetValueOrDefault(revision);
                string title = saved?.Title ?? $"Scenario revision {revision.ToString("N")[..8]}";
                var catalog = saved is null ? null : ScenarioCatalog.Find(saved.Id);
                var plannedWindows = job.Plan.PresetProtocol && catalog is not null ? catalog.RecommendedWindows : job.Plan.Windows;
                int plannedReps = job.Plan.PresetProtocol && catalog is not null ? 3 : job.Plan.Repetitions;
                if (executions.Count == 0)
                {
                    if (job.Removed?.Contains(ScenarioJob.CellKey(modelId, revision)) == true) continue;
                    var state = active ? TrialCellState.Queued : TrialCellState.NotRun;
                    var cells = plannedWindows.SelectMany(w => Enumerable.Range(1, plannedReps).Select(r =>
                        new TrialCell(w, r, state, null, active ? null
                            : stale ? "No live runner: the job was interrupted before this trial." : "The job stopped before this trial.", false))).ToList();
                    scenarios.Add(new ScenarioGroup($"{modelId}|{revision:N}", revision, title, null, active ? "Queued" : "Not run", cells, Summaries(cells, plannedReps, queued: active)));
                    continue;
                }
                foreach (var execution in executions)
                {
                    var windows = execution.Protocol?.Windows ?? plannedWindows;
                    int reps = execution.Protocol?.Repetitions ?? plannedReps;
                    bool live = active && execution.FinishedAt is null;
                    scenarios.Add(Scenario(execution, title, windows, reps, live, published));
                }
            }

            // Every result of this deployment was deleted: only its baseline measurements keep it on the board.
            if (scenarios.Count == 0 && revisionOrder.Count > 0 && job.Baselines?.Any(b => b.ModelId == modelId) != true) continue;
            var (restoration, note) = stale ? StaleRestoration(job, modelId, node) : JobRestoration(job, modelId, node, active);
            result.Add(new ModelGroup(modelId, definition?.ServedName ?? modelId, node, definition?.Runtime, restoration, note, scenarios));
        }

        var state2 = active ? JobOutcomeState.Running
            : stale || job.Evaluation is "Failed" or "Cancelled" or "Interrupted" or "Partial" || job.Restoration == "Recovery required" ||
              result.Any(m => m.Restoration == RestorationState.Failed || m.Scenarios.Any(s => s.Cells.Any(c => c.State == TrialCellState.Failed)))
                ? JobOutcomeState.Attention : JobOutcomeState.Complete;
        var scenarioTitles = result.SelectMany(m => m.Scenarios).Select(s => s.Title).Distinct(StringComparer.Ordinal).ToList();
        if (scenarioTitles.Count == 0) scenarioTitles = [.. revisionOrder.Select(r => revisions.GetValueOrDefault(r)?.Title ?? $"Scenario revision {r.ToString("N")[..8]}")];
        return new JobGroup(job.Id.ToString("N"), job, job.StartedAt, scenarioTitles, state2, result) { Stale = stale };
    }

    /// <summary>
    /// A job saved as queued or running with no live runner: nothing proves the serving set was put back, so a deployment
    /// the job reached reads as needing recovery, and one it had not reached as unchanged.
    /// </summary>
    private static (RestorationState, string) StaleRestoration(ScenarioJob job, string modelId, string? node)
    {
        if (job.NodeId is null)
            return (RestorationState.NotNeeded, "The job was interrupted before touching any deployment.");
        if (node is not null && node != job.NodeId)
            return string.CompareOrdinal(node, job.NodeId) < 0
                ? (RestorationState.Settled, $"Serving on {node} was settled before the job moved on to {job.NodeId}; the job was interrupted later.")
                : (RestorationState.NotNeeded, $"Not reached: the job was interrupted on {job.NodeId} before {node}.");
        if (job.Restoration is "No changes")
            return (RestorationState.NotNeeded, "The job was interrupted; it recorded no paused or relaunched deployment on this node.");
        if (job.Restoration is "Verified")
            return (RestorationState.Restored, job.RecoveryNote ?? "The serving set found before the job is back and verified.");
        if (job.Restoration is "Operator takeover")
            return (RestorationState.Handover, job.RecoveryNote ?? "A deployment changed during the job and was left with the operator.");
        return (RestorationState.Failed, job.RecoveryNote ??
            $"Unverified: the job was interrupted while restoration was {job.Restoration.ToLowerInvariant()}. Recovery runs when the controller and node reconnect.");
    }

    private static JobGroup BuildStandalone(List<ScenarioExecution> runs, HashSet<(Guid, int, int)> published, Func<ScenarioExecution, bool> live)
    {
        var models = new List<ModelGroup>();
        foreach (var byModel in runs.GroupBy(r => r.Model.Id, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var scenarios = new List<ScenarioGroup>();
            var states = new List<(RestorationState State, string Note)>();
            foreach (var run in byModel.OrderByDescending(r => r.StartedAt))
            {
                bool isLive = run.FinishedAt is null && live(run);
                var windows = run.Protocol?.Windows ?? run.Trials.Select(t => t.Window).Distinct().ToList();
                int reps = run.Protocol?.Repetitions ?? Math.Max(1, run.Trials.Select(t => t.Repetition).DefaultIfEmpty(1).Max());
                scenarios.Add(Scenario(run, run.Scenario.Title, windows, reps, isLive, published));
                states.Add(StandaloneRestoration(run, isLive));
            }
            var worst = states.OrderByDescending(s => Severity(s.State)).First();
            var latest = byModel.OrderByDescending(r => r.StartedAt).First().Model;
            models.Add(new ModelGroup(byModel.Key, latest.ServedName, latest.Placement?.NodeId, latest.Runtime, worst.State, worst.Note, scenarios));
        }

        var state = runs.Any(r => r.FinishedAt is null && live(r)) ? JobOutcomeState.Running
            : models.Any(m => m.Restoration == RestorationState.Failed) ? JobOutcomeState.Attention : JobOutcomeState.Complete;
        return new JobGroup(StandaloneKey, null, runs.Max(r => r.StartedAt),
            [.. runs.Select(r => r.Scenario.Title).Distinct(StringComparer.Ordinal)], state, models);
    }

    private static int Severity(RestorationState state) => state switch
    {
        RestorationState.Failed => 6,
        RestorationState.Pending => 5,
        RestorationState.Restoring => 4,
        RestorationState.Handover => 3,
        RestorationState.Settled => 2,
        RestorationState.Restored => 2,
        RestorationState.Clear => 1,
        _ => 0,
    };

    private static ScenarioGroup Scenario(ScenarioExecution run, string title, IReadOnlyList<int> windows, int reps, bool live,
        HashSet<(Guid, int, int)> published)
    {
        var cells = new List<TrialCell>();
        bool runningAssigned = false;
        TrialCell Missing(int window, int repetition)
        {
            if (run.Status == "Skipped") return new(window, repetition, TrialCellState.Skipped, null, run.Note, false);
            if (!live) return new(window, repetition, TrialCellState.NotRun, null, "No record: the execution ended before this trial.", false);
            var state = runningAssigned ? TrialCellState.Queued : TrialCellState.Running;
            runningAssigned = true;
            return new(window, repetition, state, null, null, false);
        }

        foreach (int window in windows.Concat(run.Trials.Select(t => t.Window)).Distinct())
        {
            var recorded = run.Trials.Where(t => t.Window == window).ToList();
            if (recorded.FirstOrDefault(t => t.Repetition == 0) is { } whole)
            {
                cells.Add(new(window, 0, PublicationEvidence.IsSkip(whole) ? TrialCellState.Skipped : TrialCellState.Failed, whole, PlainReason(whole.Error), false));
                continue;
            }
            int last = Math.Max(reps, recorded.Select(t => t.Repetition).DefaultIfEmpty(0).Max());
            for (int r = 1; r <= last; r++)
            {
                if (recorded.FirstOrDefault(t => t.Repetition == r) is { } trial)
                    cells.Add(new(window, r, trial.Sample is null ? TrialCellState.Failed : TrialCellState.Done, trial, PlainReason(trial.Error),
                        trial.Sample is not null && published.Contains((run.Id, window, r))));
                else
                    cells.Add(Missing(window, r));
            }
        }

        string outcome = live ? "Running" : run.FinishedAt is null ? "Interrupted" : run.Status;
        return new ScenarioGroup(run.Id.ToString("N"), run.Scenario.Revision, title, run, outcome, cells, Summaries(cells, reps, run));
    }

    private static List<WindowSummary> Summaries(IReadOnlyList<TrialCell> cells, int? planned, ScenarioExecution? run = null, bool queued = false) =>
        [.. cells.GroupBy(c => c.Window).Select(g =>
        {
            var done = g.Where(c => c.Trial?.Sample is not null).Select(c => c.Trial!.Sample!).ToList();
            var decode = done.Select(s => s.DecodeTokensPerSecond).OfType<double>().ToList();
            string state = run is null ? queued ? "queued" : PublicationEvidence.NotRun : PublicationEvidence.Coverage(run, g.Key).State;
            if (run is not null && g.Any(c => c.State is TrialCellState.Running or TrialCellState.Queued)) state = "running";
            return new WindowSummary(g.Key, done.Count, planned, PrefillSweepPoint.MedianOf(decode.Select(d => (double?)d)),
                decode.Count == 0 ? null : decode.Min(), decode.Count == 0 ? null : decode.Max(),
                PrefillSweepPoint.MedianOf(done.Select(s => (double?)s.ElapsedSeconds)), PrefillSweepPoint.MedianOf(done.Select(s => s.FirstTokenSeconds)), state);
        })];

    private static string? NodeOf(string modelId, IReadOnlyList<ScenarioExecution> runs, IReadOnlyDictionary<string, ModelDefinition> models) =>
        runs.LastOrDefault(r => r.Model.Id == modelId)?.Model.Placement?.NodeId ?? models.GetValueOrDefault(modelId)?.Placement?.NodeId;

    /// <summary>
    /// A job restores node by node in node order and only moves on once a node's serving set is settled, so a deployment
    /// on an earlier node than the job's current one was settled, one on a later node was not reached (yet).
    /// </summary>
    private static (RestorationState, string) JobRestoration(ScenarioJob job, string modelId, string? node, bool active)
    {
        if (job.NodeId is { } current && node is not null && node != current)
        {
            bool earlier = string.CompareOrdinal(node, current) < 0;
            // The job moves on only once a node is verified or handed to the operator; which of the two is not kept per node.
            if (earlier) return (RestorationState.Settled, $"Serving on {node} was settled (verified, or handed to the operator) before the job moved on to {current}.");
            return active ? (RestorationState.Pending, $"Waiting: the job reaches {node} after {current}.")
                : (RestorationState.NotNeeded, $"Not reached: the job stopped on {current} before {node}.");
        }
        if (job.NodeId is null)
            return active ? (RestorationState.Pending, "Queued: nothing on the node has changed yet.")
                : (RestorationState.NotNeeded, "The job stopped before touching any deployment.");

        return job.Restoration switch
        {
            "Pending" => (RestorationState.Pending, "Trials are running. The serving set is restored and verified when this node's trials end."),
            "Restoring" => (RestorationState.Restoring, "Restoring the serving set found before the job."),
            "Verified" => (RestorationState.Restored, job.RecoveryNote ?? "The serving set found before the job is back and verified."),
            "Operator takeover" => (RestorationState.Handover, job.RecoveryNote ?? "A deployment changed during the job and was left with the operator."),
            "Recovery required" when job.Roster?.Unverified is { } unverified && !unverified.Contains(modelId, StringComparer.Ordinal) =>
                job.Roster.Touched.Contains(modelId, StringComparer.Ordinal)
                    ? (RestorationState.Settled, "Not listed as needing recovery, but not verified: another deployment on the node still needs recovery.")
                    : (RestorationState.NotNeeded, "Not paused or relaunched by the job; another deployment on the node still needs recovery."),
            "Recovery required" => (RestorationState.Failed, job.RecoveryNote ?? "Serving restoration needs a retry."),
            _ => (RestorationState.NotNeeded, "No deployment was paused or relaunched for this job."),
        };
    }

    private static (RestorationState, string) StandaloneRestoration(ScenarioExecution run, bool live)
    {
        if (run.Status == "Restore required") return (RestorationState.Failed, run.Note ?? "Restore the deployment's saved settings.");
        if (run.RestorePending)
            return live ? (RestorationState.Pending, "The sweep changed the deployment; it is restored when the sweep ends.")
                : (RestorationState.Failed, "Restoration was pending when the sweep was interrupted. Recovery runs when the node reconnects.");
        // UnloadAfterJob records the intent only; the unload itself is not recorded, so it is not claimed.
        return (RestorationState.Clear, run.UnloadAfterJob
            ? "No restoration is pending. The sweep asked to unload its candidate afterwards; whether the unload succeeded is not recorded."
            : "No restoration is pending for this sweep.");
    }
}
