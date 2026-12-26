using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.Web;

/// <summary>
/// The Evaluate pages' deletes and archives, and Clear on a failed model: each calls the service and writes one audit line
/// with the actor, the item and how much went with it (a refused or failed try is written too). Saved runs are deleted by
/// <see cref="SavedRunDeletion"/>.
/// </summary>
public static class EvidenceCleanup
{
    /// <summary>Deletes for good (<see cref="ModelJobService.RemoveEvidenceAsync"/>); throws what the service threw, after the audit line.</summary>
    public static async Task<EvidenceRemoval> DeleteAsync(IServiceProvider services, string actor, EvidenceTarget target, string name, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        string action = target.Kind switch
        {
            EvidenceKind.Scenario => AuditActions.ScenarioDelete,
            EvidenceKind.Board => AuditActions.EvidenceClear,
            _ => AuditActions.EvidenceDelete,
        };
        string what = target.Kind is EvidenceKind.Board or EvidenceKind.Standalone ? target.Kind.ToString().ToLowerInvariant() : target.Id.ToString("N");
        return await AuditedAsync(services, actor, action, what, name,
            () => services.GetRequiredService<ModelJobService>().RemoveEvidenceAsync(target, ct),
            r => (!r.Nothing, r.Nothing ? $"{name}: nothing to delete" : $"{name}: {Counts(r)}")).ConfigureAwait(false);
    }

    public static Task ArchiveScenarioAsync(IServiceProvider services, string actor, Guid id, string name, bool archive)
    {
        ArgumentNullException.ThrowIfNull(services);
        var store = services.GetRequiredService<BenchmarkStore>();
        return AuditedAsync(services, actor, archive ? AuditActions.ScenarioArchive : AuditActions.ScenarioUnarchive, id.ToString("N"), name, () =>
        {
            if (archive) store.ArchiveScenario(id);
            else store.UnarchiveScenario(id);
            return Task.FromResult(true);
        }, _ => (true, name));
    }

    /// <summary>False when there is no such run.</summary>
    public static Task<bool> ArchiveRunAsync(IServiceProvider services, string actor, string modelId, string runId, bool tuning, bool archive)
    {
        ArgumentNullException.ThrowIfNull(services);
        string kind = tuning ? "tuning run" : "benchmark run";
        return AuditedAsync(services, actor, archive ? AuditActions.RunArchive : AuditActions.RunUnarchive, runId, kind,
            () => services.GetRequiredService<BenchmarkStore>().SetRunArchivedAsync(modelId, runId, tuning, archive),
            found => (found, found ? kind : $"{kind} not found"), modelId);
    }

    /// <summary>
    /// Takes a failed model's error out of its current state (<see cref="ModelRecoveryState.ClearError"/>). The error stays
    /// in the audit line and in the model's log. False when the model has no error any more.
    /// </summary>
    public static Task<bool> ClearModelErrorAsync(IServiceProvider services, string actor, string modelId)
    {
        RoleGate.Demand(UserRole.Operator);
        ArgumentNullException.ThrowIfNull(services);
        var recovery = services.GetRequiredService<ModelRecoveryState>();
        var cache = services.GetService<INodeStatusCache>();
        var current = cache?.GetRuntime(modelId);
        string? error = current is { State: ModelState.Failed } ? current.Error : recovery.CrashRestartOf(modelId)?.LastError;
        bool failed = current is { State: ModelState.Failed } || recovery.CrashRestartOf(modelId) is not null;
        return AuditedAsync(services, actor, AuditActions.ModelClearError, null, modelId, () =>
        {
            recovery.ClearError(modelId, current);
            cache?.ErrorCleared(modelId);
            return Task.FromResult(failed);
        }, done => (done, done ? $"1 error cleared: {UiFormat.FailureSummary(error)}" : "no error to clear"), modelId);
    }

    /// <summary>"3 results, 12 evidence items, 1 job": the parts that are not zero.</summary>
    public static string Counts(EvidenceRemoval removal)
    {
        ArgumentNullException.ThrowIfNull(removal);
        return string.Join(", ", new[]
        {
            JobWords.Plural(removal.Results, "result"), JobWords.Plural(removal.Evidence, "evidence item"),
            removal.Jobs > 0 ? JobWords.Plural(removal.Jobs, "job") : null,
            removal.Revisions > 0 ? JobWords.Plural(removal.Revisions, "revision") : null,
        }.OfType<string>());
    }

    private static async Task<T> AuditedAsync<T>(IServiceProvider services, string actor, string action, string? target, string name, Func<Task<T>> act,
        Func<T, (bool Done, string Detail)> say, string? modelId = null)
    {
        var audit = services.GetService<IAuditLog>() ?? NullAuditLog.Instance;
        var time = services.GetService<TimeProvider>() ?? TimeProvider.System;
        T result;
        try
        {
            result = await act().ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            string why = ex is InvalidOperationException ? "in use" : ex is RoleRequiredException role ? RoleGate.Reason(role.Needed) : ex.GetType().Name;
            await WriteAsync(ex is InvalidOperationException or RoleRequiredException ? AuditResults.Refused : AuditResults.Failed, $"{name}: {why}").ConfigureAwait(false);
            throw;
        }

        var (done, detail) = say(result);
        await WriteAsync(done ? AuditResults.Succeeded : AuditResults.Refused, detail).ConfigureAwait(false);
        return result;

        Task WriteAsync(string outcome, string detail) => audit.WriteAsync(new AuditRecord
        {
            Time = time.GetUtcNow(), Actor = actor, Action = action, ModelId = modelId, Target = target, Result = outcome, Detail = detail,
        }, CancellationToken.None);
    }
}
