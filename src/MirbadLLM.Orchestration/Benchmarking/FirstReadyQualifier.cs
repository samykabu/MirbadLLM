using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MirbadLLM.Core;

namespace MirbadLLM.Orchestration.Benchmarking;

/// <summary>Limits of automatic qualification. <see cref="Enabled"/> false leaves only the checks started by hand.</summary>
public sealed class DeploymentQualificationOptions
{
    public bool Enabled { get; init; } = true;

    /// <summary>How often Ready deployments are looked at. The first pass runs at startup, for deployments already Ready.</summary>
    public TimeSpan PollInterval { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Probes that reach the deployment, per task and configuration digest, before an inconclusive task is left alone.</summary>
    public int MaxAttempts { get; init; } = 3;

    /// <summary>Wait after the first inconclusive attempt; it doubles after each further one.</summary>
    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromMinutes(1);
}

/// <summary>Automatic qualification of one task on the current digest, for the model's detail page and the admin API.</summary>
public sealed record AutomaticProbeStatus(
    DeploymentProbeTask Task, string ConfigurationDigest, int Attempts, int MaxAttempts,
    DeploymentProbeEvidence? LastResult, DateTimeOffset? NextAttemptAt)
{
    internal TimeSpan ConnectionRetryDelay { get; init; }

    /// <summary>True when the task has a definite stored result or used up its attempts.</summary>
    public bool Settled => LastResult?.State is DeploymentProbeState.Supported or DeploymentProbeState.Failed || Attempts >= MaxAttempts;
}

/// <summary>
/// Qualifies each deployment the first time it is Ready on a configuration digest, with the probes and store of
/// <see cref="DeploymentQualificationService"/>, so client discovery reads live evidence without anyone pressing a check.
/// <list type="bullet">
/// <item>Deployments already Ready when the master starts are qualified on the first pass.</item>
/// <item>Evidence is per digest: a restart on a new configuration has none and is qualified again; one that comes back on
/// the same digest keeps its stored results and is not probed again.</item>
/// <item>Nothing is sent while a maintenance window covers the model or its node, or a move, job or restore holds it.</item>
/// <item>An inconclusive result (Unverified, or Unavailable after the request reached the deployment) is retried with a
/// doubling delay, at most <see cref="DeploymentQualificationOptions.MaxAttempts"/> times per task and digest. A probe that
/// stopped before receiving a response does not count and backs off to at most thirty minutes.</item>
/// <item>Which tasks run comes from <see cref="DeploymentQualificationService.SupportsProbe"/> on the running definition,
/// so tags (including <c>planner</c>) cannot rule a live check out.</item>
/// </list>
/// Attempt counts are in memory: a master restart grants new attempts, which is bounded by the same limit.
/// </summary>
public sealed partial class FirstReadyQualifier(
    IModelRegistry registry, IModelRuntime runtime, IModelLauncher launcher, DeploymentQualificationService probes,
    DeploymentQualificationOptions options, ILogger<FirstReadyQualifier> logger, TimeProvider? timeProvider = null,
    IMaintenanceMode? maintenance = null, IOwnershipStore? ownership = null, ModelJobService? jobs = null) : BackgroundService
{
    private static readonly TimeSpan MaximumConnectionRetryDelay = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan LookupTimeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(25);
    private static readonly DeploymentProbeTask[] Tasks = Enum.GetValues<DeploymentProbeTask>();
    private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    private readonly Lock _gate = new();
    private readonly Dictionary<string, Tracked> _tracked = new(StringComparer.Ordinal);

    private sealed class Tracked(string digest)
    {
        public string Digest { get; } = digest;
        public Dictionary<DeploymentProbeTask, AutomaticProbeStatus> Tasks { get; } = [];
    }

    /// <summary>Automatic attempts on the model's current Ready digest; empty when it is not tracked.</summary>
    public IReadOnlyList<AutomaticProbeStatus> StatusFor(string modelId)
    {
        lock (_gate) return _tracked.TryGetValue(modelId, out var tracked) ? [.. tracked.Tasks.Values.OrderBy(s => s.Task)] : [];
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Enabled) return;
        await SweepAsync(stoppingToken).ConfigureAwait(false);
        using var timer = new PeriodicTimer(options.PollInterval, _time);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            await SweepAsync(stoppingToken).ConfigureAwait(false);
    }

    /// <summary>One pass over every Ready deployment. A failure costs one log line, never the host.</summary>
    internal async Task SweepAsync(CancellationToken ct)
    {
        try
        {
            var ready = (await BoundedAsync(runtime.ListStatusAsync, LookupTimeout, ct).ConfigureAwait(false))
                .Where(s => s.State == ModelState.Ready).Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
            lock (_gate)
            {
                foreach (string gone in _tracked.Keys.Where(id => !ready.Contains(id)).ToList()) _tracked.Remove(gone);
            }

            foreach (var model in (await BoundedAsync(registry.ListAsync, LookupTimeout, ct).ConfigureAwait(false)).Where(m => ready.Contains(m.Id)))
            {
                try { await QualifyAsync(model, ct).ConfigureAwait(false); }
                catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
                {
                    ModelFailed(logger, ex, model.Id);
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            SweepFailed(logger, ex);
        }
    }

    private async Task QualifyAsync(ModelDefinition model, CancellationToken ct)
    {
        if (jobs is not null && !jobs.HasRecovered(model.Placement?.NodeId ?? jobs.BootstrapNodeId)) return;
        if (await BoundedAsync(token => HeldAsync(model, token), LookupTimeout, ct).ConfigureAwait(false)) return;
        string? digest = await BoundedAsync(token => launcher.GetLaunchedConfigHashAsync(model.Id, token), LookupTimeout, ct).ConfigureAwait(false);
        if (digest is null) return;
        var launched = await BoundedAsync(token => launcher.GetLaunchedDefinitionAsync(model.Id, token), LookupTimeout, ct).ConfigureAwait(false) ?? model;
        lock (_gate)
        {
            if (!_tracked.TryGetValue(model.Id, out var tracked) || tracked.Digest != digest) _tracked[model.Id] = new Tracked(digest);
        }

        var stored = await BoundedAsync(token => probes.ReadAsync(model.Id, token), LookupTimeout, ct).ConfigureAwait(false);
        foreach (var task in Tasks.Where(t => DeploymentQualificationService.SupportsProbe(launched, t)))
        {
            if (stored.FirstOrDefault(e => e.Task == task) is { State: DeploymentProbeState.Supported or DeploymentProbeState.Failed } settled &&
                settled.ConfigurationDigest == digest)
            {
                Record(model.Id, digest, task, s => s with { LastResult = settled, NextAttemptAt = null, ConnectionRetryDelay = TimeSpan.Zero });
                continue;
            }

            var status = Current(model.Id, digest, task);
            if (status is null || status.Settled || status.NextAttemptAt > _time.GetUtcNow()) continue;
            // A window can open, or the deployment move, between two probes of one pass.
            if (await BoundedAsync(token => HeldAsync(model, token), LookupTimeout, ct).ConfigureAwait(false)) return;

            DeploymentProbeEvidence evidence;
            bool contacted;
            try
            {
                (evidence, contacted) = await BoundedAsync(token => probes.RunProbeAsync(model.Id, task, token), ProbeTimeout, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                evidence = new(task, DeploymentProbeState.Unavailable, "The capability check timed out.");
                contacted = false;
            }
            if (!contacted)
            {
                // Paused, busy with a probe by hand, or changed under the probe: not an attempt. A changed digest is
                // picked up on the next pass.
                Record(model.Id, digest, task, s =>
                {
                    var delay = s.ConnectionRetryDelay == TimeSpan.Zero ? options.RetryDelay : s.ConnectionRetryDelay * 2;
                    if (delay > MaximumConnectionRetryDelay) delay = MaximumConnectionRetryDelay;
                    return s with { LastResult = evidence, NextAttemptAt = _time.GetUtcNow() + delay, ConnectionRetryDelay = delay };
                });
                continue;
            }

            var now = _time.GetUtcNow();
            var updated = Record(model.Id, digest, task, s =>
            {
                int attempts = s.Attempts + 1;
                bool definite = evidence.State is DeploymentProbeState.Supported or DeploymentProbeState.Failed;
                return s with
                {
                    Attempts = attempts, LastResult = evidence, ConnectionRetryDelay = TimeSpan.Zero,
                    NextAttemptAt = definite || attempts >= s.MaxAttempts ? null : now + options.RetryDelay * Math.Pow(2, attempts - 1),
                };
            });
            if (updated?.Settled == true) Qualified(logger, model.Id, task, evidence.State, updated.Attempts);
        }
    }

    private static async Task<T> BoundedAsync<T>(Func<CancellationToken, Task<T>> operation, TimeSpan timeout, CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(timeout);
        return await operation(deadline.Token).WaitAsync(deadline.Token).ConfigureAwait(false);
    }

    private Task<bool> HeldAsync(ModelDefinition model, CancellationToken ct) =>
        maintenance?.ForModel(model.Id) is not null ? Task.FromResult(true) : AutoStopGuard.HoldsAsync(model, maintenance, ownership, ct);

    private AutomaticProbeStatus? Current(string modelId, string digest, DeploymentProbeTask task) => Record(modelId, digest, task, s => s);

    /// <summary>Applies <paramref name="change"/> to the task's status when the model is still tracked on <paramref name="digest"/>.</summary>
    private AutomaticProbeStatus? Record(string modelId, string digest, DeploymentProbeTask task, Func<AutomaticProbeStatus, AutomaticProbeStatus> change)
    {
        lock (_gate)
        {
            if (!_tracked.TryGetValue(modelId, out var tracked) || tracked.Digest != digest) return null;
            var current = tracked.Tasks.GetValueOrDefault(task) ?? new AutomaticProbeStatus(task, digest, 0, Math.Max(1, options.MaxAttempts), null, null);
            return tracked.Tasks[task] = change(current);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Automatic qualification of {ModelId} settled {Task} as {State} after {Attempts} attempt(s).")]
    private static partial void Qualified(ILogger logger, string modelId, DeploymentProbeTask task, DeploymentProbeState state, int attempts);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Automatic qualification of {ModelId} failed; it is tried again on the next pass.")]
    private static partial void ModelFailed(ILogger logger, Exception exception, string modelId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The automatic qualification pass failed; it runs again on the next tick.")]
    private static partial void SweepFailed(ILogger logger, Exception exception);
}
