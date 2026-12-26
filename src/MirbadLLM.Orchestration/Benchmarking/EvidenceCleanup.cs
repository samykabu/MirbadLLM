using System.Text.Json;
using System.Text.Json.Nodes;
using MirbadLLM.Core;

namespace MirbadLLM.Orchestration.Benchmarking;

/// <summary>What is deleted: one result (a scenario execution), one job, the records without a job, the whole board, or a scenario.</summary>
public enum EvidenceKind { Result, Job, Standalone, Board, Scenario }

/// <param name="Id">The execution, job or scenario id; unused for <see cref="EvidenceKind.Standalone"/> and <see cref="EvidenceKind.Board"/>.</param>
public readonly record struct EvidenceTarget(EvidenceKind Kind, Guid Id = default);

/// <summary>What a delete removes (or removed), and what of it is in use and therefore stays.</summary>
/// <param name="Results">Scenario runs (one scenario on one deployment).</param>
/// <param name="Evidence">Trials with their answers, reviews and baseline measurements.</param>
/// <param name="Jobs">Jobs removed with them.</param>
/// <param name="Revisions">Scenario revisions removed.</param>
/// <param name="Suites">Suites the scenario is taken out of, or that go because nothing is left in them.</param>
/// <param name="Published">Removed trials whose publication is still active; the publication stays.</param>
/// <param name="InUse">Jobs and sweeps that run or wait for recovery: a single delete is refused, clearing the board keeps them.</param>
public sealed record EvidenceRemoval(int Results, int Evidence, int Jobs, int Revisions, int Suites, int Published, int InUse)
{
    public bool Nothing => Results + Evidence + Jobs + Revisions == 0;
}

public sealed partial class BenchmarkStore
{
    // One writer at a time over records that name each other, so a delete never races a queue, an archive or another delete.
    private static readonly SemaphoreSlim EvidenceGate = new(1, 1);

    private string DeletionsFolder => Path.Combine(_root, "deletions");

    /// <summary>
    /// One delete, written before anything is touched: from then on it is finished, by this process or by the next one
    /// (<see cref="FinishDeletionsAsync"/>), so no item is left half deleted.
    /// </summary>
    private sealed record Deletion(IReadOnlyList<string> Files, IReadOnlyDictionary<string, JsonElement> Rewrites);

    private sealed record EvidenceSnapshot(IReadOnlyList<ScenarioJob> Jobs, IReadOnlyList<ScenarioExecution> Runs,
        IReadOnlyList<ScenarioRevision> Revisions, IReadOnlyList<ScenarioSuite> Suites,
        IReadOnlyList<(string Path, Guid Revision, ReviewBallot? Ballot)> Reviews, IReadOnlyList<PublicationRecord> Publications);

    /// <summary>Completes deletes a stopped process left behind. Runs at start, and before every new delete.</summary>
    public async Task FinishDeletionsAsync(CancellationToken ct = default)
    {
        await EvidenceGate.WaitAsync(ct).ConfigureAwait(false);
        try { await FinishDeletionsLockedAsync().ConfigureAwait(false); }
        finally { EvidenceGate.Release(); }
    }

    private async Task FinishDeletionsLockedAsync()
    {
        if (!Directory.Exists(DeletionsFolder)) return;
        foreach (string journal in Directory.EnumerateFiles(DeletionsFolder, "*.json").ToArray())
        {
            var deletion = JsonSerializer.Deserialize<Deletion>(await File.ReadAllTextAsync(journal).ConfigureAwait(false), JsonOptions)!;
            foreach (var (path, content) in deletion.Rewrites)
            {
                string target = Path.Combine(_root, path);
                await WriteAsync(Path.GetDirectoryName(target)!, Path.GetFileNameWithoutExtension(target), content, CancellationToken.None).ConfigureAwait(false);
            }

            foreach (string path in deletion.Files)
            {
                string target = Path.Combine(_root, path);
                if (File.Exists(target)) File.Delete(target);
            }

            File.Delete(journal);
        }
    }

    /// <summary>What <see cref="RemoveEvidenceAsync"/> would remove now. Changes nothing.</summary>
    /// <param name="jobLive">Whether a job has a live runner.</param>
    /// <param name="sweepLive">Whether a sweep without a job still runs.</param>
    public async Task<EvidenceRemoval> PreviewRemovalAsync(EvidenceTarget target, Func<Guid, bool> jobLive, Func<ScenarioExecution, bool> sweepLive, CancellationToken ct = default) =>
        PlanRemoval(target, await ReadEvidenceAsync(ct).ConfigureAwait(false), jobLive, sweepLive).Removal;

    /// <summary>
    /// Deletes for good. A single item in use is refused with <see cref="InvalidOperationException"/>; clearing the board
    /// keeps those. Returns what was removed (<see cref="EvidenceRemoval.Nothing"/> when the item is already gone).
    /// </summary>
    public async Task<EvidenceRemoval> RemoveEvidenceAsync(EvidenceTarget target, Func<Guid, bool> jobLive, Func<ScenarioExecution, bool> sweepLive, CancellationToken ct = default)
    {
        RoleGate.Demand(UserRole.Operator);
        await EvidenceGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await FinishDeletionsLockedAsync().ConfigureAwait(false);
            var (removal, deletions) = PlanRemoval(target, await ReadEvidenceAsync(ct).ConfigureAwait(false), jobLive, sweepLive);
            if (removal.InUse > 0 && target.Kind != EvidenceKind.Board)
            {
                throw new InvalidOperationException(target.Kind == EvidenceKind.Scenario
                    ? "A job that uses this scenario is running or waits for recovery. Wait for it, cancel it or retry its restoration, then delete the scenario."
                    : "It is running or waits for recovery. Wait for it, cancel it or retry its restoration, then delete it.");
            }

            if (target.Kind == EvidenceKind.Scenario && !removal.Nothing && ScenarioCatalog.Find(target.Id) is not null)
            {
                ArchiveScenario(target.Id); // InstallScenarioSuiteAsync does not bring back a built-in scenario with this mark
            }

            foreach (var deletion in deletions)
            {
                ct.ThrowIfCancellationRequested(); // between items, never inside one
                await WriteAsync(DeletionsFolder, Guid.NewGuid().ToString("N"), deletion, CancellationToken.None).ConfigureAwait(false);
                await FinishDeletionsLockedAsync().ConfigureAwait(false);
            }

            return removal;
        }
        finally { EvidenceGate.Release(); }
    }

    private async Task<EvidenceSnapshot> ReadEvidenceAsync(CancellationToken ct)
    {
        var reviews = new List<(string, Guid, ReviewBallot?)>();
        string root = Path.Combine(_root, "scenario-reviews");
        foreach (string folder in Directory.Exists(root) ? Directory.EnumerateDirectories(root) : [])
        {
            if (!Guid.TryParseExact(Path.GetFileName(folder), "N", out var revision)) continue;
            foreach (string file in Directory.EnumerateFiles(folder, "*.json", SearchOption.AllDirectories))
            {
                ReviewBallot? ballot = null;
                try { ballot = JsonSerializer.Deserialize<ReviewBallot>(await File.ReadAllTextAsync(file, ct).ConfigureAwait(false), JsonOptions); }
                catch (JsonException) { /* unreadable: it goes only with its scenario */ }
                reviews.Add((Path.GetRelativePath(_root, file), revision, ballot));
            }
        }

        var publications = await PublicationsAsync(ct).ConfigureAwait(false);
        return new(await ScenarioJobsAsync(ct).ConfigureAwait(false), await ScenarioExecutionsAsync(ct).ConfigureAwait(false),
            await AllScenarioRevisionsAsync(ct).ConfigureAwait(false), await ScenarioSuitesAsync(ct).ConfigureAwait(false), reviews, publications);
    }

    private static (EvidenceRemoval Removal, IReadOnlyList<Deletion> Deletions) PlanRemoval(EvidenceTarget target, EvidenceSnapshot all,
        Func<Guid, bool> jobLive, Func<ScenarioExecution, bool> sweepLive)
    {
        var jobs = all.Jobs.ToDictionary(j => j.Id);
        ScenarioJob? JobOf(ScenarioExecution run) => run.JobId is { } id ? jobs.GetValueOrDefault(id) : null;
        bool JobInUse(ScenarioJob job) => jobLive(job.Id) || job.Evaluation is "Queued" or "Running" || job.Roster is not null;
        bool RunInUse(ScenarioExecution run) => JobOf(run) is { } job ? JobInUse(job) : run.RestorePending || run.FinishedAt is null && sweepLive(run);

        var deletions = new List<Deletion>();
        var gone = new HashSet<string>(StringComparer.Ordinal);
        int results = 0, evidence = 0, removedJobs = 0, published = 0;

        // The runs and jobs of one item with their reviews, as one delete.
        void Remove(IReadOnlyCollection<ScenarioExecution> runs, IReadOnlyCollection<ScenarioJob> with, IEnumerable<string>? more = null, IReadOnlyDictionary<string, JsonElement>? rewrites = null,
            Func<Guid, bool>? reviewsOf = null)
        {
            var ids = runs.Select(r => r.Id).ToHashSet();
            var reviews = all.Reviews.Where(r => reviewsOf?.Invoke(r.Revision) == true || r.Ballot is { } b && (ids.Contains(b.Run) || b.Opponent is { } o && ids.Contains(o)))
                .Select(r => r.Path).Where(gone.Add).ToList();
            results += runs.Count;
            evidence += runs.Sum(r => r.Trials.Count) + reviews.Count + with.Sum(j => j.Baselines?.Count ?? 0);
            removedJobs += with.Count;
            published += all.Publications.Count(p => p.Active && p.ScenarioTrial is { } trial && ids.Contains(trial.Execution));
            string[] files = [.. runs.Select(r => RecordPath("scenario-executions", r.Id)), .. reviews, .. with.Select(j => RecordPath("scenario-jobs", j.Id)), .. more ?? []];
            if (files.Length > 0 || rewrites is { Count: > 0 }) deletions.Add(new(files, rewrites ?? new Dictionary<string, JsonElement>()));
        }

        var standalone = all.Runs.Where(r => JobOf(r) is null).ToList();
        int inUse = 0, revisions = 0, suites = 0;
        switch (target.Kind)
        {
            case EvidenceKind.Job when jobs.TryGetValue(target.Id, out var job):
                inUse = JobInUse(job) ? 1 : 0;
                Remove([.. all.Runs.Where(r => r.JobId == job.Id)], [job]);
                break;
            case EvidenceKind.Standalone:
                inUse = standalone.Count(RunInUse);
                Remove(standalone, []);
                break;
            case EvidenceKind.Board:
                foreach (var job in all.Jobs)
                {
                    if (JobInUse(job)) inUse++;
                    else Remove([.. all.Runs.Where(r => r.JobId == job.Id)], [job]);
                }
                foreach (var run in standalone)
                {
                    if (RunInUse(run)) inUse++;
                    else Remove([run], []);
                }
                break;
            case EvidenceKind.Result when all.Runs.FirstOrDefault(r => r.Id == target.Id) is { } run:
                inUse = RunInUse(run) ? 1 : 0;
                if (JobOf(run) is not { } owner) Remove([run], []);
                else if (owner.Baselines is not { Count: > 0 } && all.Runs.All(r => r.Id == run.Id || r.JobId != owner.Id)) Remove([run], [owner]);
                else Remove([run], [], rewrites: Rewrite("scenario-jobs", owner.Id, owner with { Removed = [.. owner.Removed ?? [], ScenarioJob.CellKey(run.Model.Id, run.Scenario.Revision)] }));
                break;
            case EvidenceKind.Scenario:
                (inUse, revisions, suites) = RemoveScenario();
                break;
        }

        return (new(results, evidence, removedJobs, revisions, suites, published, inUse), deletions);

        (int InUse, int Revisions, int Suites) RemoveScenario()
        {
            var own = all.Revisions.Where(r => r.Id == target.Id).ToList();
            var runs = all.Runs.Where(r => r.Scenario.Id == target.Id).ToList();
            var ids = own.Select(r => r.Revision).Concat(runs.Select(r => r.Scenario.Revision)).ToHashSet();
            var planned = all.Jobs.Where(j => j.Plan.Revisions.Any(ids.Contains)).ToList();
            var used = all.Suites.Where(s => s.Revisions.Any(ids.Contains)).ToList();
            if (own.Count + runs.Count == 0) return (0, 0, 0);

            // A job or suite that also holds other scenarios stays without this one; a job's baseline measurements stay too.
            var rewrites = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            var emptied = new List<ScenarioJob>();
            foreach (var job in planned)
            {
                Guid[] left = [.. job.Plan.Revisions.Where(r => !ids.Contains(r))];
                if (left.Length == 0 && job.Baselines is not { Count: > 0 }) emptied.Add(job);
                else foreach (var (path, content) in Rewrite("scenario-jobs", job.Id, job with { Plan = job.Plan with { Revisions = left } })) rewrites[path] = content;
            }

            var files = own.Select(r => RecordPath("scenario-revisions", r.Revision)).ToList();
            foreach (var suite in used)
            {
                Guid[] left = [.. suite.Revisions.Where(r => !ids.Contains(r))];
                if (left.Length == 0) files.Add(RecordPath("scenario-suites", suite.Id));
                else foreach (var (path, content) in Rewrite("scenario-suites", suite.Id, suite with { Revisions = left })) rewrites[path] = content;
            }

            // An input file can be shared: with another scenario's revision or run it stays.
            var kept = all.Revisions.Where(r => r.Id != target.Id).Concat(all.Runs.Where(r => r.Scenario.Id != target.Id).Select(r => r.Scenario))
                .SelectMany(r => r.Inputs ?? []).Select(i => i.Id).ToHashSet();
            files.AddRange(own.Concat(runs.Select(r => r.Scenario)).SelectMany(r => r.Inputs ?? []).Select(i => i.Id).Distinct()
                .Where(id => !kept.Contains(id)).Select(id => RecordPath("scenario-inputs", id)));

            // The mark of a built-in scenario stays (RemoveEvidenceAsync), or the next start would install it again.
            if (ScenarioCatalog.Find(target.Id) is null) files.Add(Path.Combine("scenario-archive", target.Id.ToString("N")));
            Remove(runs, emptied, files, rewrites, ids.Contains);
            return (planned.Count(JobInUse) + runs.Count(r => JobOf(r) is null && RunInUse(r)), own.Count, used.Count);
        }
    }

    private static string RecordPath(string folder, Guid id) => Path.Combine(folder, id.ToString("N") + ".json");

    private static Dictionary<string, JsonElement> Rewrite<T>(string folder, Guid id, T value) =>
        new(StringComparer.Ordinal) { [RecordPath(folder, id)] = JsonSerializer.SerializeToElement(value, JsonOptions) };

    /// <summary>Saves a new job, unless a scenario of its plan was deleted or archived since it was checked.</summary>
    internal async Task SaveQueuedJobAsync(ScenarioJob job, CancellationToken ct)
    {
        await EvidenceGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            RequireRunnable(await AllScenarioRevisionsAsync(ct).ConfigureAwait(false), job.Plan.Revisions);
            await SaveScenarioJobAsync(job).ConfigureAwait(false);
        }
        finally { EvidenceGate.Release(); }
    }

    /// <summary>The planned revisions in plan order; refuses one that is gone or whose scenario is archived.</summary>
    internal ScenarioRevision[] RequireRunnable(IReadOnlyList<ScenarioRevision> all, IReadOnlyList<Guid> planned)
    {
        var byRevision = all.ToDictionary(s => s.Revision);
        ScenarioRevision[] scenarios = [.. planned.Distinct().Select(id => byRevision.GetValueOrDefault(id)
            ?? throw new InvalidOperationException("A selected scenario revision is unavailable."))];
        return scenarios.FirstOrDefault(s => IsScenarioArchived(s.Id)) is { } archived
            ? throw new InvalidOperationException($"The scenario \"{archived.Title}\" is archived. Unarchive it in Scenarios to run it.")
            : scenarios;
    }

    public bool IsScenarioArchived(Guid id) => File.Exists(ArchiveMark(id));

    private string ArchiveMark(Guid id) => Path.Combine(_root, "scenario-archive", id.ToString("N"));

    /// <summary>Brings an archived scenario back to the default lists; it can be run again.</summary>
    public void UnarchiveScenario(Guid id)
    {
        RoleGate.Demand(UserRole.Operator);
        if (File.Exists(ArchiveMark(id))) File.Delete(ArchiveMark(id));
    }

    /// <summary>
    /// Archives or unarchives a saved benchmark or tuning run: the flag is in the run's own file, so backups carry it.
    /// Returns false when there is no such run.
    /// </summary>
    public async Task<bool> SetRunArchivedAsync(string modelId, string runId, bool tuning, bool archived, CancellationToken ct = default)
    {
        RoleGate.Demand(UserRole.Operator);
        ArgumentNullException.ThrowIfNull(modelId);
        ArgumentNullException.ThrowIfNull(runId);
        if (!PlainName(modelId) || !PlainName(runId)) return false;
        string folder = Path.Combine(_root, tuning ? "tuning" : "benchmarks", modelId);
        string path = Path.Combine(folder, runId + ".json");
        await EvidenceGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (!File.Exists(path)) return false;
            // The file is edited, not read into the record and written back, so nothing a newer version saved is lost.
            var run = JsonNode.Parse(await File.ReadAllTextAsync(path, ct).ConfigureAwait(false))!.AsObject();
            run.Remove("archived");
            if (archived) run["archived"] = true;
            await WriteAsync(folder, runId, run, ct).ConfigureAwait(false);
            return true;
        }
        finally { EvidenceGate.Release(); }
    }
}
