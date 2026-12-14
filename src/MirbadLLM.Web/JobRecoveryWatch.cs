using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;

namespace MirbadLLM.Web;

/// <summary>
/// A benchmark job whose serving restoration needs the operator: the Evidence Board prints "Needs recovery" for one of
/// its deployments, or its header reads "Recovery required" and offers "Retry serving restoration".
/// </summary>
/// <param name="Key">The job's key on the Evidence Board (its id in "N" format).</param>
/// <param name="Name">The job's title as the Evidence Board prints it.</param>
/// <param name="NodeId">The node whose serving set is not restored; null when the job recorded none.</param>
/// <param name="Note">Why restoration did not finish, when the job recorded it.</param>
public sealed record JobRecovery(string Key, string Name, string? NodeId, string? Note)
{
    /// <summary><see cref="ScenarioJob.Restoration"/> of a job whose restoration failed.</summary>
    public const string RecoveryRequired = "Recovery required";

    /// <summary>"Game build suite · 2026-12-09 13:00": the job's title on the Evidence Board and wherever a job is named.</summary>
    public static string Title(ScenarioJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        return $"{job.SuiteName ?? "Benchmark job"} · {UiFormat.RunTime(job.StartedAt)}";
    }

    /// <summary>
    /// The saved job whose serving set awaits recovery on the node of <paramref name="model"/>, by the job service's own
    /// rule (<see cref="ModelJobService.RecoveryHoldingAsync"/>): while it holds the node, Run benchmark and Start tuning
    /// are off (owner decision 2 on phase 3). Null when none, and when the jobs cannot be read: the service still refuses.
    /// </summary>
    public static async Task<ScenarioJob?> HoldingAsync(ModelJobService jobs, ModelDefinition? model)
    {
        ArgumentNullException.ThrowIfNull(jobs);
        if (model is null)
        {
            return null;
        }

        try
        {
            return await jobs.RecoveryHoldingAsync(jobs.NodeOf(model)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            return null;
        }
    }

    /// <summary>Why Run benchmark or Start tuning is off while <paramref name="job"/> holds the node, in a few words.</summary>
    public static string HeldReason(ScenarioJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        return $"{job.NodeId ?? "The node"} needs recovery after a job. Recover it on the job's page.";
    }

    /// <summary>
    /// True for the only saved jobs that can read "Needs recovery": restoration recorded as failed, or the job saved as
    /// queued or running (it is interrupted when no runner is live). Every other job is settled, so it is not looked at.
    /// </summary>
    public static bool MayNeedRecovery(ScenarioJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        return job.Restoration == RecoveryRequired || job.Evaluation is "Queued" or "Running";
    }

    /// <summary>
    /// The jobs of <paramref name="jobs"/> that need recovery, newest first. The reading is
    /// <see cref="BenchmarkJobResults"/>'s own (the Evidence Board's): a deployment in the state the board labels
    /// "Needs recovery" (<see cref="RestorationState.Failed"/>), or a job whose restoration is recorded as
    /// "Recovery required" (the unverified deployment may be one the job paused, outside its plan).
    /// </summary>
    /// <param name="jobs">Saved jobs.</param>
    /// <param name="isRunning">Whether a runner is live for a job id (<see cref="ModelJobService.IsScenarioPlanRunning"/>).</param>
    /// <param name="models">The registered models, for the node of each deployment; null when unknown.</param>
    public static IReadOnlyList<JobRecovery> From(IEnumerable<ScenarioJob> jobs, Func<Guid, bool> isRunning, IReadOnlyList<ModelDefinition>? models)
    {
        ArgumentNullException.ThrowIfNull(jobs);
        ArgumentNullException.ThrowIfNull(isRunning);
        var candidates = jobs.Where(MayNeedRecovery).ToList();
        if (candidates.Count == 0)
        {
            return [];
        }

        var byId = (models ?? []).GroupBy(m => m.Id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Last(), StringComparer.Ordinal);
        // No executions are read: a job's restoration is decided by the job record and each deployment's node.
        var groups = BenchmarkJobResults.Build(candidates, [], [], [], isRunning, _ => false, byId);
        var result = new List<JobRecovery>();
        foreach (var group in groups)
        {
            if (group.Job is not { } job)
            {
                continue;
            }

            var failed = group.Models.FirstOrDefault(m => m.Restoration == RestorationState.Failed);
            if (failed is null && job.Restoration != RecoveryRequired)
            {
                continue;
            }

            result.Add(new JobRecovery(group.Key, Title(job), job.NodeId, job.RecoveryNote ?? failed?.RestorationNote));
        }

        return result;
    }
}

/// <summary>
/// Which benchmark jobs need recovery, cheap enough for the status bar to ask every refresh. One instance serves the
/// whole process: it reads the saved jobs (the files under <c>scenario-jobs</c>) at most once per
/// <see cref="CacheFor"/>, however many tabs ask, keeps only the few jobs that can need recovery, and never calls an
/// agent. A failed read answers an empty list until the next read; nothing is thrown to the caller.
/// <para>Standalone sweeps (records outside a durable job) are not covered: finding them means reading every saved
/// execution with its trials.</para>
/// </summary>
public sealed class JobRecoveryWatch
{
    /// <summary>How long one read of the saved jobs is reused.</summary>
    public static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(15);

    private readonly Func<CancellationToken, Task<IReadOnlyList<ScenarioJob>>> _readJobs;
    private readonly Func<Guid, bool> _isRunning;
    private readonly TimeProvider _time;
    private readonly Lock _gate = new();
    private Task<IReadOnlyList<ScenarioJob>>? _read;
    private DateTimeOffset _readAt;

    /// <param name="readJobs">Reads the saved jobs (<see cref="BenchmarkStore.ScenarioJobsAsync"/>).</param>
    /// <param name="isRunning">Whether a runner is live for a job id (in memory, asked on every call).</param>
    /// <param name="time">Clock for the cache; the system clock when null.</param>
    public JobRecoveryWatch(Func<CancellationToken, Task<IReadOnlyList<ScenarioJob>>> readJobs, Func<Guid, bool> isRunning, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(readJobs);
        ArgumentNullException.ThrowIfNull(isRunning);
        _readJobs = readJobs;
        _isRunning = isRunning;
        _time = time ?? TimeProvider.System;
    }

    /// <summary>Reads through the job store and the job service.</summary>
    public JobRecoveryWatch(BenchmarkStore store, ModelJobService jobs, TimeProvider? time = null)
        : this(RequireStore(store).ScenarioJobsAsync, RequireJobs(jobs).IsScenarioPlanRunning, time)
    {
    }

    /// <summary>Disk reads so far (for tests).</summary>
    public int Reads { get; private set; }

    /// <summary>The jobs that need recovery, newest first; empty when the saved jobs cannot be read.</summary>
    /// <param name="models">The registered models, for the node of each deployment; null when unknown.</param>
    public async Task<IReadOnlyList<JobRecovery>> GetAsync(IReadOnlyList<ModelDefinition>? models)
    {
        try
        {
            var candidates = await CandidatesAsync().ConfigureAwait(false);
            return candidates.Count == 0 ? [] : JobRecovery.From(candidates, _isRunning, models);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return []; // the shell never fails over the job list; the Evidence Board reports a read problem itself
        }
    }

    /// <summary>One shared read per <see cref="CacheFor"/>; a failed read is kept as long, so a bad disk is not hammered.</summary>
    private Task<IReadOnlyList<ScenarioJob>> CandidatesAsync()
    {
        lock (_gate)
        {
            var now = _time.GetUtcNow();
            if (_read is null || now - _readAt >= CacheFor)
            {
                _readAt = now;
                Reads++;
                // Off the caller's thread and not under its cancellation: the read is shared by every tab.
                _read = Task.Run(ReadAsync);
            }

            return _read;
        }
    }

    private async Task<IReadOnlyList<ScenarioJob>> ReadAsync()
    {
        var jobs = await _readJobs(CancellationToken.None).ConfigureAwait(false);
        return [.. jobs.Where(JobRecovery.MayNeedRecovery)];
    }

    private static BenchmarkStore RequireStore(BenchmarkStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        return store;
    }

    private static ModelJobService RequireJobs(ModelJobService jobs)
    {
        ArgumentNullException.ThrowIfNull(jobs);
        return jobs;
    }
}
