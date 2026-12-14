using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;

namespace MirbadLLM.Web;

/// <summary>
/// Deletes one saved benchmark or tuning run (<see cref="BenchmarkStore.DeleteBenchmark"/>, <see cref="BenchmarkStore.DeleteTuning"/>)
/// and writes its <see cref="AuditActions.RunDelete"/> line: succeeded, refused (no such run) or failed (the file could not
/// be deleted). Saved runs' Delete… and <c>DELETE /api/models/{id}/benchmarks/{runId}</c> and <c>…/tuning/{runId}</c> use it.
/// The publication ledger is not touched: a publication of the run stays recorded.
/// </summary>
public static class SavedRunDeletion
{
    /// <summary>True when the run was deleted, false when there was no such run. A failed delete throws after its audit line.</summary>
    public static async Task<bool> DeleteAsync(IServiceProvider services, string actor, string modelId, string runId, bool tuning, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        var store = services.GetRequiredService<BenchmarkStore>();
        var audit = services.GetService<IAuditLog>() ?? NullAuditLog.Instance;
        var time = services.GetService<TimeProvider>() ?? TimeProvider.System;
        string kind = tuning ? "tuning run" : "benchmark run";
        bool deleted;
        try
        {
            deleted = tuning ? store.DeleteTuning(modelId, runId) : store.DeleteBenchmark(modelId, runId);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await WriteAsync(AuditResults.Failed, $"{kind} not deleted: {ex.GetType().Name}").ConfigureAwait(false);
            throw;
        }

        await WriteAsync(deleted ? AuditResults.Succeeded : AuditResults.Refused, deleted ? kind : $"{kind} not found").ConfigureAwait(false);
        return deleted;

        Task WriteAsync(string result, string detail) => audit.WriteAsync(new AuditRecord
        {
            Time = time.GetUtcNow(), Actor = actor, Action = AuditActions.RunDelete, ModelId = modelId, Target = runId, Result = result, Detail = detail,
        }, ct);
    }
}
