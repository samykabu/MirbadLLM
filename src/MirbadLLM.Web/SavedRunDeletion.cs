using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.Web;

/// <summary>
/// Deletes one saved benchmark or tuning run (<see cref="BenchmarkStore.DeleteBenchmark"/>, <see cref="BenchmarkStore.DeleteTuning"/>)
/// and writes its <see cref="AuditActions.RunDelete"/> line: succeeded, refused (no such run) or failed (the file could not
/// be deleted). Saved runs' Delete… and <c>DELETE /api/models/{id}/benchmarks/{runId}</c> and <c>…/tuning/{runId}</c> use it.
/// The publication ledger is not touched: a publication of the run stays recorded.
/// </summary>
public static class SavedRunDeletion
{
    /// <summary>What a benchmark run takes with it: its result and the answers of its checks.</summary>
    public static string Counts(BenchmarkRun run) => Counts([run?.Result]);

    /// <summary>What a tuning run takes with it: the result of every candidate and the answers of their checks.</summary>
    public static string Counts(TuningRun run) => Counts(run?.Candidates.Select(c => c.Result) ?? []);

    private static string Counts(IEnumerable<BenchmarkResult?> results)
    {
        var measured = results.OfType<BenchmarkResult>().ToList();
        return $"{JobWords.Plural(measured.Count, "result")}, {JobWords.Plural(measured.Sum(r => r.Guardrails?.QaTotal ?? 0), "evidence item")}";
    }

    /// <summary>True when the run was deleted, false when there was no such run. A failed delete throws after its audit line.</summary>
    public static async Task<bool> DeleteAsync(IServiceProvider services, string actor, string modelId, string runId, bool tuning, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        var store = services.GetRequiredService<BenchmarkStore>();
        var audit = services.GetService<IAuditLog>() ?? NullAuditLog.Instance;
        var time = services.GetService<TimeProvider>() ?? TimeProvider.System;
        string kind = tuning ? "tuning run" : "benchmark run", counts = "";
        bool deleted;
        try
        {
            counts = tuning
                ? (await store.ListAllTuningAsync(modelId, ct).ConfigureAwait(false)).FirstOrDefault(r => r.Id == runId) is { } t ? Counts(t) : ""
                : (await store.ListAllBenchmarksAsync(modelId, ct).ConfigureAwait(false)).FirstOrDefault(r => r.Id == runId) is { } b ? Counts(b) : "";
            deleted = tuning ? store.DeleteTuning(modelId, runId) : store.DeleteBenchmark(modelId, runId);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await WriteAsync(AuditResults.Failed, $"{kind} not deleted: {ex.GetType().Name}").ConfigureAwait(false);
            throw;
        }

        await WriteAsync(deleted ? AuditResults.Succeeded : AuditResults.Refused, !deleted ? $"{kind} not found" : counts.Length > 0 ? $"{kind}: {counts}" : kind).ConfigureAwait(false);
        return deleted;

        Task WriteAsync(string result, string detail) => audit.WriteAsync(new AuditRecord
        {
            Time = time.GetUtcNow(), Actor = actor, Action = AuditActions.RunDelete, ModelId = modelId, Target = runId, Result = result, Detail = detail,
        }, ct);
    }
}
