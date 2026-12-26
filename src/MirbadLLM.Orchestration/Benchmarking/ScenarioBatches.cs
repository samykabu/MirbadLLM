using MirbadLLM.Core;
using MirbadLLM.Orchestration.Audit;

namespace MirbadLLM.Orchestration.Benchmarking;

public sealed record ScenarioPlan(IReadOnlyList<Guid> Revisions, IReadOnlyList<string> ModelIds, IReadOnlyList<int> Windows,
    int Repetitions, bool PresetProtocol, bool UseMemoryReserve = false, Guid? SuiteId = null, bool IncludeBaseline = false);
public sealed record ScenarioPause(string Id, string Name, string ConfigHash, long PlacementGeneration);
public sealed record ScenarioPreflight(string NodeId, IReadOnlyList<string> Serving, IReadOnlyList<ScenarioPause> Pauses,
    IReadOnlyList<string> Capacity, string? Blocker);
public sealed record ScenarioJob(Guid Id, ScenarioPlan Plan, IReadOnlyList<ScenarioPreflight> Preview, DateTimeOffset StartedAt,
    string Evaluation = "Queued", string Restoration = "No changes", string? NodeId = null, string? Note = null,
    ScenarioRoster? Roster = null, string? RecoveryNote = null, bool AllowPauses = false, string? ActiveModel = null, IReadOnlyList<ScenarioBaseline>? Baselines = null, string? SuiteName = null,
    IReadOnlyList<ScenarioModelOutcome>? Outcomes = null)
{
    /// <summary>The <see cref="CellKey"/> of each result deleted from this finished job, so it does not read as "not run".</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? Removed { get; init; }

    internal static string CellKey(string modelId, Guid revision) => $"{modelId}|{revision:N}";
}

/// <summary>How one deployment of a job ended: Completed, Partial or Failed, with the reason and what to do next when it did not complete.</summary>
public sealed record ScenarioModelOutcome(string ModelId, string Name, string State, string? Reason = null, string? Next = null);
public sealed record ScenarioRoster(IReadOnlyList<ModelDefinition> Serving, IReadOnlyList<ModelDefinition> Controlled,
    IReadOnlyList<string> Touched, IReadOnlyList<string>? Unverified = null);

public sealed partial class BenchmarkStore
{
    public async Task<IReadOnlyList<ScenarioJob>> ScenarioJobsAsync(CancellationToken ct = default) =>
        (await ReadAllAsync<ScenarioJob>(Path.Combine(_root, "scenario-jobs"), ct).ConfigureAwait(false))
            .OrderByDescending(j => j.StartedAt).ToArray();

    internal Task SaveScenarioJobAsync(ScenarioJob job) =>
        WriteAsync(Path.Combine(_root, "scenario-jobs"), job.Id.ToString("N"), job, CancellationToken.None);
}

public sealed partial class ModelJobService
{
    /// <summary>
    /// Job id prefix of the maintenance window held while a scenario job's serving restoration is unresolved; the job's
    /// id in "N" format follows it.
    /// </summary>
    public const string ScenarioRecoveryWindowPrefix = "recover-";

    private readonly Dictionary<Guid, CancellationTokenSource> _scenarioJobs = [];
    private readonly HashSet<Guid> _scenarioRecovering = [];

    public async Task<IReadOnlyList<ScenarioPreflight>> PreviewScenarioPlanAsync(ScenarioPlan plan, CancellationToken ct = default)
    {
        var (scenarios, targets, _) = await ResolveScenarioPlanAsync(plan, ct).ConfigureAwait(false);
        return await PreviewScenarioPlanAsync(plan, scenarios, targets, ct).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<ScenarioPreflight>> PreviewScenarioPlanAsync(ScenarioPlan plan,
        IReadOnlyList<ScenarioRevision> scenarios, IReadOnlyList<ModelDefinition> targets, CancellationToken ct)
    {
        var result = new List<ScenarioPreflight>();
        foreach (var group in targets.GroupBy(NodeOf))
        {
            var (preview, _) = await InspectScenarioNodeAsync(group.Key, group.ToArray(), scenarios, plan, ct).ConfigureAwait(false);
            lock (_gate)
            {
                if (_jobs.ContainsKey(group.Key))
                    preview = preview with { Blocker = $"A job is already running on {group.Key}." };
            }
            if (scenarioAdmissions?.StartInProgress(group.Key) == true)
                preview = preview with { Blocker = $"A model start is in progress on {group.Key}. Check serving impact again after it settles." };
            if (await RecoveryHoldingAsync(group.Key, ct).ConfigureAwait(false) is not null)
                preview = preview with { Blocker = $"A job on {group.Key} is awaiting serving restoration." };
            result.Add(preview);
        }
        return result;
    }

    public async Task<Guid> QueueScenarioPlanAsync(ScenarioPlan plan, IReadOnlyList<ScenarioPause> approved, CancellationToken ct = default)
    {
        RoleGate.Demand(UserRole.Operator);
        var (scenarios, targets, suiteName) = await ResolveScenarioPlanAsync(plan, ct).ConfigureAwait(false);
        var previews = await PreviewScenarioPlanAsync(plan, scenarios, targets, ct).ConfigureAwait(false);
        foreach (var preview in previews)
            CheckScenarioConsent(preview, approved);

        var job = new ScenarioJob(Guid.NewGuid(), plan, previews, _time.GetUtcNow(), AllowPauses: approved.Count > 0, SuiteName: suiteName);
        var stop = new CancellationTokenSource();
        lock (_gate) _scenarioJobs.Add(job.Id, stop);
        try { await store.SaveQueuedJobAsync(job, ct).ConfigureAwait(false); }
        catch
        {
            lock (_gate) _scenarioJobs.Remove(job.Id);
            stop.Dispose();
            throw;
        }
        lock (_gate)
        {
            _runners.RemoveAll(t => t.IsCompleted);
            _runners.Add(Task.Run(async () =>
            {
                using (stop)
                using (AuditScope.Begin(AuditActors.SystemJob))
                {
                    try { await RunScenarioBatchAsync(job, scenarios, targets, stop.Token).ConfigureAwait(false); }
                    catch (Exception ex) { JobLog.JobFailed(logger, ex, job.Id.ToString("N")); }
                    finally { lock (_gate) _scenarioJobs.Remove(job.Id); }
                }
            }, CancellationToken.None));
        }
        return job.Id;
    }

    public bool CancelScenarioPlan(Guid id)
    {
        RoleGate.Demand(UserRole.Operator);
        lock (_gate)
        {
            if (!_scenarioJobs.TryGetValue(id, out var stop)) return false;
            stop.Cancel();
            return true;
        }
    }

    private async Task<(ScenarioRevision[] Scenarios, ModelDefinition[] Targets, string? SuiteName)> ResolveScenarioPlanAsync(ScenarioPlan plan, CancellationToken ct)
    {
        if ((plan.Revisions.Count == 0 && !plan.IncludeBaseline) || plan.Revisions.Count > 32 || plan.ModelIds.Count is < 1 or > 8 || !ScenarioSuite.ValidSettings(plan.Windows, plan.Repetitions))
            throw new ArgumentException("Choose 1–32 scenarios, 1–8 models, 1–8 windows between 256 and 2097152 tokens, and 1–10 repetitions.");

        string? suiteName = null;
        if (plan.SuiteId is { } suiteId)
        {
            var saved = (await store.ScenarioSuitesAsync(ct).ConfigureAwait(false)).FirstOrDefault(s => s.Id == suiteId);
            if (saved is null || !saved.Revisions.SequenceEqual(plan.Revisions) || !saved.Windows.SequenceEqual(plan.Windows) ||
                saved.Repetitions != plan.Repetitions || saved.PresetProtocol != plan.PresetProtocol)
                throw new InvalidOperationException("This plan does not match the saved suite.");
            suiteName = saved.Name;
        }
        var scenarios = store.RequireRunnable(await store.AllScenarioRevisionsAsync(ct).ConfigureAwait(false), plan.Revisions);
        var models = (await registry.ListAsync(ct).ConfigureAwait(false)).ToDictionary(m => m.Id, StringComparer.Ordinal);
        var targets = plan.ModelIds.Distinct(StringComparer.Ordinal).Select(id =>
            models.GetValueOrDefault(id) is { Placement: not null } model && ScenarioInputs.Supports(model)
                ? model : throw new InvalidOperationException($"Deployment {id} is unavailable or incompatible."))
            .OrderBy(NodeOf, StringComparer.Ordinal).ThenBy(m => m.Id, StringComparer.Ordinal).ToArray();
        return (scenarios, targets, suiteName);
    }

    private async Task<(ScenarioPreflight Preview, ScenarioRoster Roster)> InspectScenarioNodeAsync(string node,
        IReadOnlyList<ModelDefinition> targets, IReadOnlyList<ScenarioRevision> scenarios, ScenarioPlan plan, CancellationToken ct, Guid? reservation = null, IReadOnlySet<string>? futureTargets = null,
        IReadOnlyList<DeploymentProbeEvidence>? evidenceSnapshot = null)
    {
        var definitions = (await registry.ListAsync(ct).ConfigureAwait(false)).Where(m => NodeOf(m) == node).ToArray();
        var statuses = (await runtime.ListStatusAsync(ct).ConfigureAwait(false)).ToDictionary(s => s.Id, StringComparer.Ordinal);
        var serving = definitions.Where(m => statuses.GetValueOrDefault(m.Id)?.State == ModelState.Ready).ToArray();
        var servingNames = serving.Select(m => m.ServedName).ToArray();
        if (definitions.Any(m => statuses.GetValueOrDefault(m.Id)?.State is ModelState.Starting or ModelState.Stopping))
            return (new(node, servingNames, [], [], "A deployment is starting or stopping. Check serving impact again after it settles."),
                new(serving, [], []));

        var fit = new List<string>();
        var pauses = new Dictionary<string, ScenarioPause>(StringComparer.Ordinal);
        string? blocked = null;
        var ordered = targets.OrderByDescending(m => serving.Any(s => s.Id == m.Id)).ThenBy(m => m.Id, StringComparer.Ordinal).ToArray();
        for (int index = 0; index < ordered.Length; index++)
        {
            var model = ordered[index];
            if (definitions.FirstOrDefault(m => m.Id == model.Id) is not { } saved || saved.Placement?.Generation != model.Placement?.Generation ||
                await launcher.ComputeConfigHashAsync(saved, ct).ConfigureAwait(false) != await launcher.ComputeConfigHashAsync(model, ct).ConfigureAwait(false))
            {
                blocked = $"{model.ServedName} changed. Refresh the preview.";
                break;
            }

            bool count = serving.Any(m => m.Id == model.Id);
            var evidence = evidenceSnapshot ?? await ThrowIfProbeFailedAsync(model, ct).ConfigureAwait(false);
            if (plan.IncludeBaseline)
            {
                foreach (var unsupported in plan.Windows.Where(w => !ScenarioWindowSupported(model, null, w)))
                    fit.Add($"{model.ServedName}: technical baseline at {unsupported} tokens exceeds the advertised context and will be skipped.");
            }
            var windows = scenarios.Where(s => ScenarioInputs.SupportsVisionInputs(
                    s.Inputs ?? [], evidence, ModelCapabilities.Vision(model)))
                .SelectMany(s => ScenarioWindows(plan, s).Where(w => ScenarioWindowSupported(model, ScenarioCatalog.Find(s.Id), w)))
                .Concat(BaselineWindows(plan, model)).Distinct().ToArray();
            if (windows.Length == 0)
            {
                fit.Add($"{model.ServedName}: no compatible trials.");
                continue;
            }
            var hash = await launcher.ComputeConfigHashAsync(model, ct).ConfigureAwait(false);
            var runningHash = count ? await launcher.GetLaunchedConfigHashAsync(model.Id, ct).ConfigureAwait(false) : null;
            if (count && runningHash != hash)
            {
                blocked = $"{model.ServedName} is serving with different settings. Reconcile the deployment first.";
                break;
            }

            bool changes = !count;
            foreach (int window in windows)
            {
                if (await launcher.ComputeConfigHashAsync(ScenarioSettings(model, window), ct).ConfigureAwait(false) != hash)
                    changes = true;
            }
            if (!changes)
            {
                fit.Add($"{model.ServedName}: reuse the ready deployment.");
                continue;
            }

            if (statuses.TryGetValue(model.Id, out var status) && status.State is not (ModelState.Ready or ModelState.Stopped))
            {
                blocked = $"{model.ServedName} must be ready or stopped.";
                break;
            }
            if (count)
            {
                if (scenarioRouterStats is null)
                {
                    blocked = $"Request activity for {model.ServedName} is unavailable. Check serving impact again.";
                    break;
                }
                pauses[model.Id] = new(model.Id, model.ServedName, hash, model.Placement?.Generation ?? 0);
            }

            var capacity = scenarioFit is null ? null : await scenarioFit(node,
                new NodeFitRequest { Definition = ScenarioSettings(model, windows.Max()), UseMemoryReserve = plan.UseMemoryReserve }, ct).ConfigureAwait(false);
            fit.Add($"{model.ServedName}: {capacity?.Message ?? "available capacity unknown."}" +
                (capacity is { Fits: false, MeasuredAt: { } measured } ? $" (memory reading from {measured.UtcDateTime:HH:mm:ss} UTC)" : ""));
            if (capacity?.Fits == true) continue;
            if (capacity is null || Deficits(capacity) is not { } missing)
            {
                blocked = capacity?.FitsPhysicalCapacity == false
                    ? $"{model.ServedName} exceeds the physical capacity of this placement."
                    : $"Available capacity for {model.ServedName} is unknown.";
                break;
            }

            var pending = futureTargets ?? ordered.Skip(index + 1).Select(m => m.Id).ToHashSet(StringComparer.Ordinal);
            foreach (var victim in serving.Where(m => m.Id != model.Id && !pending.Contains(m.Id) && m.StopToMakeRoom && !m.KeepServingDuringJobs)
                .OrderBy(m => scenarioRouterStats?.LastRequestAt(m.ServedName) ?? DateTimeOffset.MinValue).ThenBy(m => m.Id, StringComparer.Ordinal))
            {
                if (missing.Values.All(n => n <= 0)) break;
                if (scenarioRouterStats is null || scenarioRouterStats.InUse(victim.ServedName)) continue;
                var holder = ownership is null ? null : await ownership.GetForModelAsync(victim.Id, ct).ConfigureAwait(false);
                if (holder is not null && (reservation is null || holder.Id != ScenarioOwnershipId(reservation.Value, victim.Id))) continue;

                var reclaimed = await ReclaimableScenarioMemoryAsync(node, capacity.Model, victim, ct).ConfigureAwait(false);
                if (!missing.Any(pool => pool.Value > 0 && reclaimed.GetValueOrDefault(pool.Key) > 0)) continue;

                string victimHash = await launcher.ComputeConfigHashAsync(victim, ct).ConfigureAwait(false);
                if (await launcher.GetLaunchedConfigHashAsync(victim.Id, ct).ConfigureAwait(false) != victimHash) continue;
                pauses[victim.Id] = new(victim.Id, victim.ServedName, victimHash, victim.Placement?.Generation ?? 0);
                foreach (var pool in reclaimed)
                    if (missing.ContainsKey(pool.Key)) missing[pool.Key] -= pool.Value;
            }
            if (missing.Values.Any(n => n > 0))
            {
                blocked = $"Eligible idle deployments cannot free enough memory for {model.ServedName} in the required pools.";
                break;
            }
        }

        if (!_allowScenarioPauses && pauses.Count > 0)
            blocked = "Pauses of serving deployments are disabled by the node-job policy.";

        return (new(node, servingNames, pauses.Values.ToArray(), fit, blocked),
            new(serving, targets.Concat(definitions.Where(m => pauses.ContainsKey(m.Id))).DistinctBy(m => m.Id).ToArray(), []));
    }

    private static Dictionary<string, double>? Deficits(NodeFitResult capacity)
    {
        if (capacity.Fits != false || capacity.FitsPhysicalCapacity != true) return null;
        if (capacity.Model == MemoryModel.Unified)
            return capacity.FreeGiB is { } free ? new(StringComparer.Ordinal) { ["host"] = capacity.NeedGiB - free } : null;

        if (capacity.Host is not { FreeGiB: { } hostFree } host || capacity.Gpus.Count == 0 ||
            capacity.Gpus.Any(g => g.FreeGiB is null || g.Index is null)) return null;
        var missing = capacity.Gpus.ToDictionary(g => g.Uuid, g => g.NeedGiB - g.FreeGiB!.Value, StringComparer.Ordinal);
        missing.Add("host", host.NeedGiB - hostFree);
        return missing;
    }

    private async Task<Dictionary<string, double>> ReclaimableScenarioMemoryAsync(string node, MemoryModel memory,
        ModelDefinition victim, CancellationToken ct)
    {
        if (memory == MemoryModel.Unified)
            return new(StringComparer.Ordinal) { ["host"] = victim.MemoryBudgetGiB };

        if (victim.Placement?.GpuUuids is not { Count: > 0 } || scenarioFit is null) return [];
        var fit = await scenarioFit(node, new NodeFitRequest { Definition = victim }, ct).ConfigureAwait(false);
        if (fit is null) return [];
        var reclaimable = fit.Gpus.Where(g => g.Index is not null && victim.Placement.GpuUuids.Contains(g.Uuid, StringComparer.Ordinal))
            .ToDictionary(g => g.Uuid, g => g.NeedGiB, StringComparer.Ordinal);
        if (fit.Host is { Estimated: false } host) reclaimable["host"] = host.NeedGiB;
        return reclaimable;
    }

    private static IEnumerable<int> BaselineWindows(ScenarioPlan plan, ModelDefinition model) =>
        plan.IncludeBaseline ? plan.Windows.Distinct().Where(w => ScenarioWindowSupported(model, null, w)) : [];

    private static IReadOnlyList<int> ScenarioWindows(ScenarioPlan plan, ScenarioRevision scenario) =>
        (plan.PresetProtocol ? ScenarioCatalog.Find(scenario.Id)?.RecommendedWindows : null) ?? plan.Windows;

    private static void CheckScenarioConsent(ScenarioPreflight preview, IReadOnlyList<ScenarioPause> approved)
    {
        if (preview.Blocker is { } blocker) throw new InvalidOperationException(blocker);
        if (preview.Pauses.Except(approved).Any())
            throw new InvalidOperationException($"Review and explicitly approve the listed pauses on {preview.NodeId}.");
    }

    private async Task RunScenarioBatchAsync(ScenarioJob batch, IReadOnlyList<ScenarioRevision> scenarios,
        IReadOnlyList<ModelDefinition> targets, CancellationToken ct)
    {
        bool partial = false;
        var groups = targets.GroupBy(NodeOf).ToArray();
        try
        {
            for (int groupIndex = 0; groupIndex < groups.Length; groupIndex++)
            {
                ct.ThrowIfCancellationRequested();
                var group = groups[groupIndex];
                string node = group.Key;
                bool last = groupIndex == groups.Length - 1;
                ScenarioRoster roster;
                IReadOnlyList<ScenarioPause> approved;
                JobState job;
                try
                {
                    (var preview, roster) = await InspectScenarioNodeAsync(node, group.ToArray(), scenarios, batch.Plan, ct).ConfigureAwait(false);
                    approved = batch.AllowPauses ? batch.Preview.Single(p => p.NodeId == node).Pauses : [];
                    ThrowIfScenarioBlocked(preview, TimeSpan.Zero);
                    CheckScenarioConsent(preview, approved);
                    job = await BeginAsync(JobKind.Benchmark, group.First(), node, jobOptions.DefaultBenchmarkDuration,
                        null, ct, scenarioReservation: true).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException && !ct.IsCancellationRequested)
                {
                    // Nothing was touched on this node: record its deployments and go on to the next node.
                    JobLog.StepFailed(logger, ex, node, "start");
                    partial = true;
                    batch = WithScenarioResult(batch with
                    {
                        Outcomes = [.. batch.Outcomes ?? [], .. group.Select(m => new ScenarioModelOutcome(m.Id, m.ServedName, "Failed",
                            $"The job could not start on {node}. {BenchmarkJobResults.PlainCause(ex)}", $"Nothing was loaded on {node}. Clear the cause, then run the suite again for this node."))]
                    }, last, partial);
                    await store.SaveScenarioJobAsync(batch).ConfigureAwait(false);
                    continue;
                }
                bool reserved = false;
                bool admissionReserved = false;
                try
                {
                    if (scenarioAdmissions is not null) await scenarioAdmissions.PrimeAsync(ct).ConfigureAwait(false);
                    if (scenarioAdmissions?.TryReserve(node, batch.Id) == false)
                        throw new InvalidOperationException($"A model start on {node} is in progress. Check serving impact again after it settles.");
                    admissionReserved = true;
                    job.ScenarioAdmissionId = batch.Id;
                    job.UseMemoryReserve = batch.Plan.UseMemoryReserve;
                    using var cancel = ct.Register(() => CancelJob(job.JobId));
                    var trialToken = job.Cts.Token;
                    batch = batch with { NodeId = node, Roster = roster, Evaluation = "Running", Restoration = "Pending" };
                    await store.SaveScenarioJobAsync(batch).ConfigureAwait(false);
                    reserved = true;
                    foreach (var model in roster.Controlled)
                    {
                        await AcquireScenarioOwnershipAsync(batch.Id, model, trialToken).ConfigureAwait(false);
                        var saved = await registry.GetAsync(model.Id, trialToken).ConfigureAwait(false);
                        if (saved is null || NodeOf(saved) != node || saved.Placement?.Generation != model.Placement?.Generation ||
                            saved.StopToMakeRoom != model.StopToMakeRoom || saved.KeepServingDuringJobs != model.KeepServingDuringJobs ||
                            await launcher.ComputeConfigHashAsync(saved, trialToken).ConfigureAwait(false) != await launcher.ComputeConfigHashAsync(model, trialToken).ConfigureAwait(false))
                            throw new InvalidOperationException($"{model.ServedName} changed since preflight.");

                        var actual = await runtime.GetStatusAsync(model.Id, trialToken).ConfigureAwait(false);
                        bool wasServing = roster.Serving.Any(m => m.Id == model.Id);
                        if (wasServing ? actual.State != ModelState.Ready || !await BaselineIsRunningAsync(model, trialToken).ConfigureAwait(false)
                            : actual.State != ModelState.Stopped)
                            throw new InvalidOperationException($"{model.ServedName} changed state since preflight.");
                    }

                    var baselineEvidence = new Dictionary<string, IReadOnlyList<DeploymentProbeEvidence>>(StringComparer.Ordinal);
                    foreach (var target in group)
                        baselineEvidence[target.Id] = await ThrowIfProbeFailedAsync(target, trialToken).ConfigureAwait(false);

                    var ordered = group.OrderByDescending(m => roster.Serving.Any(s => s.Id == m.Id))
                        .ThenBy(m => m.Id, StringComparer.Ordinal).ToArray();
                    var pausedRoutes = new HashSet<string>(StringComparer.Ordinal);
                    var outcomes = new List<ScenarioModelOutcome>(batch.Outcomes ?? []);
                    DateTimeOffset? unloadedAt = null;
                    for (int index = 0; index < ordered.Length; index++)
                    {
                        var model = ordered[index];
                        trialToken.ThrowIfCancellationRequested();
                        bool modelPartial = false, launched = false;
                        string? failure = null;
                        // One deployment that cannot start or fails is recorded and the job moves on to the next one.
                        try
                        {
                            var planWindows = scenarios.SelectMany(s => ScenarioWindows(batch.Plan, s)
                                    .Where(w => ScenarioWindowSupported(model, ScenarioCatalog.Find(s.Id), w)))
                                .Concat(BaselineWindows(batch.Plan, model)).ToArray();
                            var largest = planWindows.Length == 0 ? model : ScenarioSettings(model, planWindows.Max());
                            var waited = unloadedAt is { } since
                                ? await SettleScenarioMemoryAsync(job, largest, since, trialToken).ConfigureAwait(false) : TimeSpan.Zero;
                            var future = ordered.Skip(index + 1).Select(m => m.Id).ToHashSet(StringComparer.Ordinal);
                            var (planned, _) = await InspectScenarioNodeAsync(node, [model], scenarios, batch.Plan, trialToken, batch.Id, future,
                                baselineEvidence[model.Id]).ConfigureAwait(false);
                            ThrowIfScenarioBlocked(planned, waited);
                            CheckScenarioConsent(planned, approved);
                            if (!roster.Serving.Any(s => s.Id == model.Id)) pausedRoutes.Add(model.Id);
                            void UpdateRoutes(IEnumerable<string> pauses) => maintenance.Enter(new(job.JobId, MaintenanceJobKinds.Benchmark,
                                model.Id, job.StartedAt, job.EstimatedEnd, node, pausedRoutes.Concat(pauses).Distinct(StringComparer.Ordinal).ToArray()));
                            UpdateRoutes(planned.Pauses.Select(p => p.Id));

                            var selectedPauses = planned.Pauses.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
                            await DrainScenarioModelsAsync(roster.Serving.Where(m => selectedPauses.Contains(m.Id)), trialToken).ConfigureAwait(false);
                            var (current, _) = await InspectScenarioNodeAsync(node, [model], scenarios, batch.Plan, trialToken, batch.Id, future,
                                baselineEvidence[model.Id]).ConfigureAwait(false);
                            ThrowIfScenarioBlocked(current, waited);
                            CheckScenarioConsent(current, planned.Pauses);
                            var pauseIds = current.Pauses.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
                            UpdateRoutes(pauseIds);
                            foreach (var pause in roster.Serving.Where(m => pauseIds.Contains(m.Id) && m.Id != model.Id))
                            {
                                if (!roster.Controlled.Any(m => m.Id == pause.Id) || scenarioRouterStats!.InUse(pause.ServedName))
                                    throw new InvalidOperationException($"{pause.ServedName} is no longer eligible to pause.");
                                batch = await TouchScenarioModelAsync(batch, pause.Id).ConfigureAwait(false);
                                await StopAndConfirmAsync(pause, trialToken).ConfigureAwait(false);
                                pausedRoutes.Add(pause.Id);
                                unloadedAt = _time.GetUtcNow();
                            }
                            if (pauseIds.Count > 0 && unloadedAt is { } paused)
                                await SettleScenarioMemoryAsync(job, largest, paused, trialToken).ConfigureAwait(false);

                            batch = batch with { ActiveModel = model.ServedName };
                            await store.SaveScenarioJobAsync(batch).ConfigureAwait(false);
                            async Task BeforeLaunch()
                            {
                                if (roster.Serving.Any(m => m.Id == model.Id) &&
                                    (!pauseIds.Contains(model.Id) || scenarioRouterStats?.InUse(model.ServedName) != false))
                                    throw new InvalidOperationException($"The ready deployment {model.ServedName} cannot safely pause.");
                                batch = await TouchScenarioModelAsync(batch, model.Id).ConfigureAwait(false);
                                launched = true;
                                if ((await runtime.GetStatusAsync(model.Id, trialToken).ConfigureAwait(false)).State != ModelState.Stopped)
                                {
                                    await StopAndConfirmAsync(model, trialToken).ConfigureAwait(false);
                                    unloadedAt = _time.GetUtcNow();
                                    await SettleScenarioMemoryAsync(job, largest, unloadedAt.Value, trialToken).ConfigureAwait(false);
                                }
                            }

                            // A context window whose start failed is not started again for this deployment; its other windows still run.
                            var failedWindows = new HashSet<int>();
                            string? startError = null;
                            bool ranAny = false;
                            foreach (var scenario in scenarios)
                            {
                                var windows = ScenarioWindows(batch.Plan, scenario);
                                var remaining = windows.Where(w => !failedWindows.Contains(w)).ToArray();
                                if (windows.Count > 0 && remaining.Length == 0)
                                {
                                    modelPartial = true;
                                    continue;
                                }
                                var result = await RunScenarioWindowsAsync(job, model, scenario, remaining,
                                    batch.Plan.PresetProtocol && ScenarioCatalog.Find(scenario.Id) is not null ? 3 : batch.Plan.Repetitions,
                                    unload: true, BeforeLaunch, batch.Id, qualifiedEvidence: baselineEvidence[model.Id]).ConfigureAwait(false);
                                trialToken.ThrowIfCancellationRequested();
                                if (result.Status == "Failed") throw new InvalidOperationException(result.Note);
                                foreach (var notStarted in result.Trials.Where(t => t.Repetition == 0 && t.Error?.StartsWith("Skipped", StringComparison.Ordinal) == false))
                                {
                                    failedWindows.Add(notStarted.Window);
                                    startError ??= notStarted.Error;
                                }
                                ranAny |= result.Trials.Any(t => t.Repetition > 0);
                                modelPartial |= result.Status is "Partial" or "Skipped";
                            }

                            if (batch.Plan.IncludeBaseline)
                            {
                                foreach (var window in batch.Plan.Windows.Distinct())
                                {
                                    trialToken.ThrowIfCancellationRequested();
                                    var baseline = failedWindows.Contains(window) ? new ScenarioBaseline(model.Id, window, null, startError)
                                        : await MeasureScenarioBaselineAsync(job, model, window, BeforeLaunch, trialToken).ConfigureAwait(false);
                                    batch = batch with { Baselines = [.. batch.Baselines ?? [], baseline] };
                                    await store.SaveScenarioJobAsync(batch).ConfigureAwait(false);
                                    ranAny |= baseline.Result is not null;
                                    startError ??= baseline.Result is null && baseline.Error?.StartsWith("Skipped", StringComparison.Ordinal) == false ? baseline.Error : null;
                                    modelPartial |= baseline.Error is not null || baseline.Result?.Levels.Any(l => l.Errors > 0) == true ||
                                        baseline.Result?.PrefillSweep?.Points.Any(p => p.Errors > 0) == true;
                                }
                            }
                            if (!ranAny && startError is not null) throw new InvalidOperationException(startError);
                        }
                        catch (Exception ex) when (ex is not OperationCanceledException and not ScenarioUnloadException && !trialToken.IsCancellationRequested)
                        {
                            JobLog.StepFailed(logger, ex, model.Id, "run");
                            failure = BenchmarkJobResults.PlainCause(ex);
                        }

                        partial |= modelPartial || failure is not null;
                        outcomes.Add(new(model.Id, model.ServedName, failure is not null ? "Failed" : modelPartial ? "Partial" : "Completed", failure,
                            failure is null ? null
                            : launched ? $"Check the log of {model.ServedName} for the start or request error, then run the suite again for this deployment."
                            : $"Nothing was loaded for {model.ServedName}. Clear the cause, then run the suite again for this deployment."));
                        batch = batch with { Outcomes = [.. outcomes] };
                        await store.SaveScenarioJobAsync(batch).ConfigureAwait(false);

                        // The next deployment starts only after this one is gone. A stop that cannot be confirmed ends the job.
                        if (batch.Roster!.Touched.Contains(model.Id))
                        {
                            if (await UnloadScenarioCandidateAsync(model, roster, trialToken).ConfigureAwait(false)) unloadedAt = _time.GetUtcNow();
                            pausedRoutes.Add(model.Id);
                        }
                    }
                    batch = WithScenarioResult(batch, last, partial);
                }
                catch (OperationCanceledException) { batch = batch with { Evaluation = "Cancelled", ActiveModel = null }; }
                catch (Exception ex) { JobLog.StepFailed(logger, ex, node, "run"); batch = batch with { Evaluation = "Failed", Note = BenchmarkJobResults.PlainCause(ex), ActiveModel = null }; }
                finally
                {
                    try
                    {
                        if (reserved) batch = await RestoreScenarioRosterAsync(batch).ConfigureAwait(false);
                        else
                        {
                            batch = batch with { Roster = null, Restoration = "No changes" };
                            await store.SaveScenarioJobAsync(batch).ConfigureAwait(false);
                        }
                    }
                    finally
                    {
                        if (admissionReserved && (!reserved || batch.Roster is null)) scenarioAdmissions?.Release(node, batch.Id);
                        await FinishAsync(job, new(job.JobId, job.Kind, job.ModelId, batch.Id.ToString("N"),
                            batch.Evaluation, _time.GetUtcNow(), batch.Note)).ConfigureAwait(false);
                    }
                }
                if (batch.Roster is not null && batch.Evaluation == "Running")
                {
                    batch = batch with { Evaluation = "Interrupted", Note = "Serving restoration paused the remaining nodes." };
                    await store.SaveScenarioJobAsync(batch).ConfigureAwait(false);
                }
                if (batch.Roster is not null || batch.Evaluation is "Failed" or "Cancelled") return;
            }
        }
        catch (OperationCanceledException) { batch = batch with { Evaluation = "Cancelled" }; }
        catch (Exception ex) { JobLog.StepFailed(logger, ex, batch.Id.ToString("N"), "run"); batch = batch with { Evaluation = "Failed", Note = BenchmarkJobResults.PlainCause(ex) }; }
        await store.SaveScenarioJobAsync(batch).ConfigureAwait(false);
    }

    private async Task<ScenarioBaseline> MeasureScenarioBaselineAsync(JobState job, ModelDefinition model, int window,
        Func<Task> beforeLaunch, CancellationToken ct)
    {
        if (!ScenarioWindowSupported(model, null, window))
            return new(model.Id, window, null, "Skipped: unsupported context window.");
        Update(job, j => j.Phase = $"Technical baseline · {window} tokens");
        var settings = ScenarioSettings(model, window);
        var status = await runtime.GetStatusAsync(model.Id, ct).ConfigureAwait(false);
        if (status.State != ModelState.Ready || await launcher.GetLaunchedConfigHashAsync(model.Id, ct).ConfigureAwait(false)
            != await launcher.ComputeConfigHashAsync(settings, ct).ConfigureAwait(false))
        {
            await beforeLaunch().ConfigureAwait(false);
            var started = _time.GetUtcNow();
            var (failure, _) = await LaunchCandidateAsync(job, settings, ct).ConfigureAwait(false);
            if (failure is null)
                (status, failure) = await WaitForReadyAsync(model.Id, started, ct, _scenarioStartupTimeout).ConfigureAwait(false);
            if (failure is not null || status is null)
                return new(model.Id, window, null, failure ?? "Deployment did not become ready.");
        }
        var target = await TargetAsync(job, settings, status, ct).ConfigureAwait(false);
        try
        {
            var result = await suite.RunAsync(target with { PrefillSweep = true }, null, ct).ConfigureAwait(false);
            return new(model.Id, window, result, null, target.MeasuredProvenance);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            JobLog.StepFailed(logger, ex, model.Id, "baseline");
            return new(model.Id, window, null, BenchmarkJobResults.PlainCause(ex), target.MeasuredProvenance);
        }
    }

    private async Task AcquireScenarioOwnershipAsync(Guid id, ModelDefinition model, CancellationToken ct)
    {
        if (ownership is null) return;
        var now = _time.GetUtcNow();
        var result = await ownership.TryAcquireAsync(new OwnershipRecord
        {
            Id = ScenarioOwnershipId(id, model.Id), Kind = OwnershipKind.Job, ModelId = model.Id,
            PlacementGeneration = model.Placement?.Generation ?? 0, Stage = "benchmark", StartedAt = now, UpdatedAt = now,
            Actor = AuditActors.SystemJob, Description = "a benchmark scenario plan", ReferenceId = id.ToString("N")
        }, ct).ConfigureAwait(false);
        if (!result.Acquired) throw new InvalidOperationException($"{model.ServedName} is held by another operation.");
    }

    private static string ScenarioOwnershipId(Guid id, string modelId) => $"scenario-{id:N}-{modelId}";

    private async Task DrainScenarioModelsAsync(IEnumerable<ModelDefinition> models, CancellationToken ct)
    {
        var paused = models.ToArray();
        if (paused.Length == 0) return;
        if (scenarioRouterStats is null) throw new InvalidOperationException("Request activity is unavailable.");
        var deadline = _time.GetUtcNow() + jobOptions.DrainTimeout;
        while (paused.Any(m => scenarioRouterStats.InUse(m.ServedName)))
        {
            if (_time.GetUtcNow() >= deadline) throw new InvalidOperationException("A deployment is still serving requests.");
            await Task.Delay(TimeSpan.FromMilliseconds(250), _time, ct).ConfigureAwait(false);
        }
    }

    private async Task<ScenarioJob> TouchScenarioModelAsync(ScenarioJob job, string modelId)
    {
        var roster = job.Roster!;
        if (roster.Touched.Contains(modelId)) return job;
        job = job with { Roster = roster with { Touched = [.. roster.Touched, modelId] } };
        await store.SaveScenarioJobAsync(job).ConfigureAwait(false);
        return job;
    }

    private async Task StopScenarioCandidateAsync(ModelDefinition model, ScenarioRoster roster, CancellationToken ct)
    {
        if (roster.Serving.Any(m => m.Id == model.Id) && await BaselineIsRunningAsync(model, ct).ConfigureAwait(false)) return;
        if ((await runtime.GetStatusAsync(model.Id, ct).ConfigureAwait(false)).State != ModelState.Stopped)
            await runtime.StopAsync(model.Id, ct).ConfigureAwait(false);
    }

    /// <summary>A stop the job could not confirm. Nothing else may start on that node, so the job ends and restoration takes over.</summary>
    private sealed class ScenarioUnloadException(string message) : InvalidOperationException(message);

    /// <summary>Unloads the job's candidate before the next deployment; false when it was already stopped or is a warm original left serving.</summary>
    private async Task<bool> UnloadScenarioCandidateAsync(ModelDefinition model, ScenarioRoster roster, CancellationToken ct)
    {
        if (roster.Serving.Any(m => m.Id == model.Id) && await BaselineIsRunningAsync(model, ct).ConfigureAwait(false)) return false;
        if ((await runtime.GetStatusAsync(model.Id, ct).ConfigureAwait(false)).State == ModelState.Stopped) return false;
        await StopAndConfirmAsync(model, ct).ConfigureAwait(false);
        return true;
    }

    /// <summary>Stops a deployment for the job and waits, up to the cleanup timeout, until the node reports it stopped.</summary>
    private async Task StopAndConfirmAsync(ModelDefinition model, CancellationToken ct)
    {
        try
        {
            await runtime.StopAsync(model.Id, ct).ConfigureAwait(false);
            var deadline = _time.GetUtcNow() + jobOptions.CleanupTimeout;
            while ((await runtime.GetStatusAsync(model.Id, ct).ConfigureAwait(false)).State != ModelState.Stopped)
            {
                if (_time.GetUtcNow() >= deadline) throw new ScenarioUnloadException($"{model.ServedName} is still loaded after its stop, so the remaining deployments were not started.");
                await Task.Delay(jobOptions.PollInterval, _time, ct).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not ScenarioUnloadException)
        {
            JobLog.StepFailed(logger, ex, model.Id, "stop");
            throw new ScenarioUnloadException($"{model.ServedName} could not be stopped, so the remaining deployments were not started. {BenchmarkJobResults.PlainCause(ex)}");
        }
    }

    /// <summary>The job's evaluation and note from its per-deployment outcomes; "Running" until the last node is done.</summary>
    private static ScenarioJob WithScenarioResult(ScenarioJob batch, bool last, bool partial)
    {
        var outcomes = batch.Outcomes ?? [];
        var failed = outcomes.Where(o => o.State == "Failed").ToArray();
        return batch with
        {
            Evaluation = !last ? "Running" : failed.Length > 0 && failed.Length == outcomes.Count ? "Failed" : partial ? "Partial" : "Completed",
            Note = failed.Length == 0 ? batch.Note
                : $"{failed.Length} of {outcomes.Count} deployments did not complete: {string.Join(", ", failed.Select(o => o.Name))}.",
            ActiveModel = null
        };
    }

    /// <summary>
    /// A stop reports success once the container is gone; nobody measures memory at that point, and the fit check reads
    /// the node's last telemetry sample (the agent sends one every 2 s). Waits, up to the settle timeout, for a reading
    /// received after <paramref name="since"/> that has room for <paramref name="next"/>, and returns how long it waited.
    /// A reading without a timestamp cannot be waited on. When a serving deployment holds the memory this waits the whole
    /// timeout before the pause logic gets its turn.
    /// </summary>
    private async Task<TimeSpan> SettleScenarioMemoryAsync(JobState job, ModelDefinition next, DateTimeOffset since, CancellationToken ct)
    {
        if (scenarioFit is null) return TimeSpan.Zero;
        var started = _time.GetUtcNow();
        while (true)
        {
            var fit = await scenarioFit(job.NodeId, new NodeFitRequest { Definition = next, UseMemoryReserve = job.UseMemoryReserve }, ct).ConfigureAwait(false);
            bool wait = fit is not null && fit.FitsPhysicalCapacity != false &&
                (fit.MeasuredAt is { } at ? at <= since || fit.Fits != true : fit.Fits is null);
            var waited = _time.GetUtcNow() - started;
            if (!wait || waited >= _scenarioMemorySettle) return waited;
            Update(job, j => j.Phase = $"Waiting for memory on {job.NodeId} after an unload");
            await Task.Delay(jobOptions.PollInterval, _time, ct).ConfigureAwait(false);
        }
    }

    /// <summary>A blocker found while the job runs, with the capacity numbers and the wait behind it.</summary>
    private static void ThrowIfScenarioBlocked(ScenarioPreflight preview, TimeSpan waited)
    {
        if (preview.Blocker is not { } blocker) return;
        throw new InvalidOperationException(string.Join(" ", new[] { blocker }.Concat(preview.Capacity.Select(c => c.TrimEnd('.') + "."))
            .Concat(waited >= TimeSpan.FromSeconds(1) ? [$"Waited {waited.TotalSeconds:0} s for memory after the previous unload."] : Array.Empty<string>())));
    }

    private async Task<ScenarioJob> RestoreScenarioRosterAsync(ScenarioJob batch)
    {
        var roster = batch.Roster!;
        batch = batch with { Restoration = "Restoring" };
        HoldScenarioRecoveryWindow(batch);
        await store.SaveScenarioJobAsync(batch).ConfigureAwait(false);
        using var timeout = new CancellationTokenSource(_scenarioStartupTimeout *
            Math.Max(1, roster.Controlled.Count) + TimeSpan.FromSeconds(30));
        var ct = timeout.Token;
        try
        {
            var controlled = new HashSet<string>(StringComparer.Ordinal);
            foreach (var model in roster.Controlled)
            {
                var record = ownership is null ? null : await ownership.GetForModelAsync(model.Id, ct).ConfigureAwait(false);
                if (ownership is null || record?.Id == ScenarioOwnershipId(batch.Id, model.Id)) controlled.Add(model.Id);
            }
            var touched = roster.Controlled.Where(m => controlled.Contains(m.Id) && roster.Touched.Contains(m.Id)).ToArray();
            if (controlled.Count > 0 && scenarioRecoveryGate is not null)
            {
                using var reconcile = CancellationTokenSource.CreateLinkedTokenSource(ct);
                reconcile.CancelAfter(TimeSpan.FromSeconds(15));
                try { await scenarioRecoveryGate.WaitUntilNodeReconciledAsync(batch.NodeId!, reconcile.Token).ConfigureAwait(false); }
                catch (OperationCanceledException) when (reconcile.IsCancellationRequested && !ct.IsCancellationRequested)
                {
                    throw new InvalidOperationException($"{batch.NodeId} has not reconciled its runtime operations.");
                }
            }

            var failures = new Dictionary<string, string>(StringComparer.Ordinal);
            var observations = new List<string>();
            var takenOver = new HashSet<string>(StringComparer.Ordinal);
            async Task<bool> DefinitionMatchesAsync(ModelDefinition model, bool removeOwnedCandidate)
            {
                var saved = await registry.GetAsync(model.Id, ct).ConfigureAwait(false);
                if (saved is not null && NodeOf(saved) == batch.NodeId && saved.Placement?.Generation == model.Placement?.Generation &&
                    await launcher.ComputeConfigHashAsync(saved, ct).ConfigureAwait(false) ==
                    await launcher.ComputeConfigHashAsync(model, ct).ConfigureAwait(false))
                    return true;

                if (removeOwnedCandidate && saved is not null && NodeOf(saved) == batch.NodeId &&
                    (await launcher.ListTuningContainersAsync(ct).ConfigureAwait(false)).Contains(model.Id, StringComparer.Ordinal))
                {
                    await runtime.StopAsync(model.Id, ct).ConfigureAwait(false);
                    if ((await launcher.ListTuningContainersAsync(ct).ConfigureAwait(false)).Contains(model.Id, StringComparer.Ordinal))
                        throw new InvalidOperationException("The benchmark candidate is still loaded.");
                }

                takenOver.Add(model.Id);
                observations.Add($"{model.ServedName} changed since the reservation. Its current deployment was left with the operator.");
                return false;
            }

            foreach (var model in touched)
            {
                try
                {
                    if (!await DefinitionMatchesAsync(model, removeOwnedCandidate: true).ConfigureAwait(false)) continue;
                    if (roster.Serving.Any(m => m.Id == model.Id) &&
                        (await runtime.GetStatusAsync(model.Id, ct).ConfigureAwait(false)).State == ModelState.Starting &&
                        await launcher.GetLaunchedConfigHashAsync(model.Id, ct).ConfigureAwait(false) ==
                        await launcher.ComputeConfigHashAsync(model, ct).ConfigureAwait(false))
                        continue;
                    await StopScenarioCandidateAsync(model, roster, ct).ConfigureAwait(false);
                    if (!roster.Serving.Any(m => m.Id == model.Id) &&
                        ((await runtime.GetStatusAsync(model.Id, ct).ConfigureAwait(false)).State != ModelState.Stopped ||
                            await launcher.GetLaunchedConfigHashAsync(model.Id, ct).ConfigureAwait(false) is not null))
                        throw new InvalidOperationException("The benchmark candidate is still loaded.");
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    JobLog.StepFailed(logger, ex, model.Id, "serving restoration");
                    failures[model.Id] = $"{model.ServedName}: {BenchmarkJobResults.PlainCause(ex)}";
                }
            }

            foreach (var original in roster.Serving.Where(m => !failures.ContainsKey(m.Id) && !takenOver.Contains(m.Id)))
            {
                try
                {
                    var status = await runtime.GetStatusAsync(original.Id, ct).ConfigureAwait(false);
                    if (!controlled.Contains(original.Id))
                    {
                        if (status.State != ModelState.Ready) observations.Add($"{original.ServedName} is no longer serving.");
                        continue;
                    }

                    if (!await DefinitionMatchesAsync(original, removeOwnedCandidate: false).ConfigureAwait(false)) continue;
                    if (await BaselineIsRunningAsync(original, ct).ConfigureAwait(false)) continue;
                    bool baselineStarting = status.State == ModelState.Starting &&
                        await launcher.GetLaunchedConfigHashAsync(original.Id, ct).ConfigureAwait(false) ==
                        await launcher.ComputeConfigHashAsync(original, ct).ConfigureAwait(false);
                    var started = status.Since ?? _time.GetUtcNow();
                    if (!baselineStarting)
                    {
                        started = _time.GetUtcNow();
                        await launcher.LaunchAsync(original, new LaunchOptions(ScenarioAdmissionId: batch.Id), ct).ConfigureAwait(false);
                    }
                    var (ready, error) = await WaitForReadyAsync(original.Id, started, ct, _scenarioStartupTimeout).ConfigureAwait(false);
                    if (ready is null || !await BaselineIsRunningAsync(original, ct).ConfigureAwait(false))
                        throw new InvalidOperationException($"The deployment did not return ready with its saved settings. {error}");
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    JobLog.StepFailed(logger, ex, original.Id, "serving restoration");
                    if (controlled.Contains(original.Id))
                        failures[original.Id] = $"{original.ServedName}: {BenchmarkJobResults.PlainCause(ex)}";
                    else
                        observations.Add($"{original.ServedName}: {BenchmarkJobResults.PlainCause(ex)}");
                }
            }

            if (ownership is not null)
                foreach (var model in roster.Controlled.Where(m => controlled.Contains(m.Id) && !failures.ContainsKey(m.Id)))
                    await ownership.ReleaseAsync(ScenarioOwnershipId(batch.Id, model.Id), ct).ConfigureAwait(false);

            if (failures.Count > 0)
            {
                batch = batch with { Roster = roster with { Unverified = failures.Keys.ToArray() } };
                throw new InvalidOperationException(string.Join(" ", failures.Values.Concat(observations)));
            }

            batch = batch with
            {
                Roster = null,
                Restoration = takenOver.Count > 0 ? "Operator takeover" : "Verified",
                RecoveryNote = observations.Count > 0 ? string.Join(" ", observations) : null
            };
        }
        catch (Exception ex)
        {
            JobLog.StepFailed(logger, ex, batch.NodeId ?? batch.Id.ToString("N"), "serving restoration");
            batch = batch with { Restoration = "Recovery required", RecoveryNote = BenchmarkJobResults.PlainCause(ex) };
        }

        await store.SaveScenarioJobAsync(batch).ConfigureAwait(false);
        HoldScenarioRecoveryWindow(batch);
        return batch;
    }

    private void HoldScenarioRecoveryWindow(ScenarioJob batch)
    {
        string window = ScenarioRecoveryWindowPrefix + batch.Id.ToString("N");
        var unresolved = batch.Roster?.Unverified ?? batch.Roster?.Touched;
        if (unresolved is not { Count: > 0 })
        {
            maintenance.Exit(window);
            return;
        }

        var now = _time.GetUtcNow();
        maintenance.Enter(new(window, MaintenanceJobKinds.Benchmark, "serving restoration",
            now, now + jobOptions.DefaultBenchmarkDuration, batch.NodeId, unresolved));
    }

    internal async Task HoldInterruptedScenarioWindowsAsync(CancellationToken ct)
    {
        if (scenarioAdmissions is not null) await scenarioAdmissions.PrimeAsync(ct).ConfigureAwait(false);
        var candidates = (await store.ScenarioJobsAsync(ct).ConfigureAwait(false))
            .Where(b => b.Roster is not null || b.Evaluation is "Queued" or "Running");
        foreach (var candidate in candidates)
        {
            if (IsScenarioPlanRunning(candidate.Id)) continue;
            var batch = (await store.ScenarioJobsAsync(ct).ConfigureAwait(false)).FirstOrDefault(b => b.Id == candidate.Id);
            if (batch is null) continue;
            if (batch.Roster is not null && batch.NodeId is { } heldNode)
                scenarioAdmissions?.TryReserve(heldNode, batch.Id);
            HoldScenarioRecoveryWindow(batch);
            var interrupted = batch.Evaluation is "Queued" or "Running" ? batch with { Evaluation = "Interrupted", ActiveModel = null } : batch;
            if (interrupted.Roster is not null)
                interrupted = interrupted with { Restoration = "Recovery required", RecoveryNote = "Waiting for node reconciliation." };
            if (interrupted != batch) await store.SaveScenarioJobAsync(interrupted).ConfigureAwait(false);
        }
    }

    public async Task RetryScenarioRecoveryAsync(Guid id)
    {
        RoleGate.Demand(UserRole.Operator);
        lock (_gate)
        {
            if (_scenarioJobs.ContainsKey(id) || !_scenarioRecovering.Add(id)) return;
        }
        try
        {
            var batch = (await store.ScenarioJobsAsync().ConfigureAwait(false)).FirstOrDefault(j => j.Id == id);
            if (batch is null) return;
            if (batch.Roster is null)
            {
                if (batch.Evaluation is "Queued" or "Running")
                    await store.SaveScenarioJobAsync(batch with { Evaluation = "Interrupted", ActiveModel = null }).ConfigureAwait(false);
                return;
            }
            if (scenarioAdmissions is not null) await scenarioAdmissions.PrimeAsync(CancellationToken.None).ConfigureAwait(false);
            if (batch.NodeId is null || scenarioAdmissions?.TryReserve(batch.NodeId, id) == false) return;
            foreach (var run in await store.ScenarioExecutionsAsync().ConfigureAwait(false))
                if (run.JobId == id && run.Status == "Running")
                    await store.SaveExecutionAsync(run with { Status = "Interrupted", FinishedAt = _time.GetUtcNow() }).ConfigureAwait(false);
            using var audit = AuditScope.Begin(AuditActors.SystemJob);
            var restored = await RestoreScenarioRosterAsync(batch with
            {
                Evaluation = batch.Evaluation is "Queued" or "Running" ? "Interrupted" : batch.Evaluation
            }).ConfigureAwait(false);
            if (restored.Roster is null) scenarioAdmissions?.Release(batch.NodeId, id);
        }
        finally { lock (_gate) _scenarioRecovering.Remove(id); }
    }

    public bool IsScenarioPlanRunning(Guid id)
    {
        lock (_gate) return _scenarioJobs.ContainsKey(id);
    }

    /// <summary>What <see cref="RemoveEvidenceAsync"/> would remove now. Changes nothing.</summary>
    public Task<EvidenceRemoval> PreviewRemovalAsync(EvidenceTarget target, CancellationToken ct = default) =>
        store.PreviewRemovalAsync(target, IsScenarioPlanRunning, IsSweepLive, ct);

    /// <summary><see cref="BenchmarkStore.RemoveEvidenceAsync"/>, refusing (or, for the whole board, keeping) what runs here.</summary>
    public Task<EvidenceRemoval> RemoveEvidenceAsync(EvidenceTarget target, CancellationToken ct = default)
    {
        RoleGate.Demand(UserRole.Operator);
        return store.RemoveEvidenceAsync(target, IsScenarioPlanRunning, IsSweepLive, ct);
    }

    private bool IsSweepLive(ScenarioExecution run) =>
        Running.Any(j => j.Kind == JobKind.Benchmark && j.ModelId == run.Model.Id && j.StartedAt <= run.StartedAt);

    /// <summary>How many scenario jobs have a live runner now, queued ones included: the jobs the Evidence Board shows as running.</summary>
    public int ScenarioPlansRunning
    {
        get
        {
            lock (_gate) return _scenarioJobs.Count;
        }
    }

    internal async Task RecoverScenarioBatchesAsync(string? node, CancellationToken ct)
    {
        foreach (var batch in await store.ScenarioJobsAsync(ct).ConfigureAwait(false))
        {
            if (IsScenarioPlanRunning(batch.Id)) continue;
            try
            {
                if (batch.Roster is not null && (node is null || node == batch.NodeId))
                {
                    await RetryScenarioRecoveryAsync(batch.Id).ConfigureAwait(false);
                }
                else if (batch.Roster is null && batch.Evaluation is "Queued" or "Running")
                {
                    await RetryScenarioRecoveryAsync(batch.Id).ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested) { JobLog.RecoveryFailed(logger, ex); }
        }
    }
}
