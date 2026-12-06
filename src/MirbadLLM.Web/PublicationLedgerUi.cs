using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Orchestration.Benchmarking;

namespace MirbadLLM.Web;

/// <summary>
/// Keeps the local publication ledger (<see cref="PublicationRecord"/>) in step with what the portal confirmed. The
/// publication itself already succeeded when this runs, so a ledger write failure is reported in the log only and never
/// turns a confirmed publication into an error. Components without a store (tests of other screens) skip it.
/// </summary>
public static class PublicationLedgerUi
{
    public static async Task RecordAsync(IServiceProvider services, string source, Guid publicationId)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.GetService<BenchmarkStore>() is not { } store) return;
        try { await store.RecordPublicationAsync(source, publicationId, TimeProvider.System.GetUtcNow()).ConfigureAwait(false); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log(services, ex); }
    }

    /// <summary>
    /// A status check that started at <paramref name="checkedSince"/>: <paramref name="active"/> is the portal's answer
    /// for this source. Returns null when nothing could be recorded (no store, or the write failed) and
    /// <see cref="PublicationReconcile.Superseded"/> when a publish or withdrawal recorded meanwhile makes the check stale.
    /// </summary>
    public static async Task<PublicationReconcile?> ReconcileAsync(IServiceProvider services, string source, Guid? active, DateTimeOffset checkedSince)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.GetService<BenchmarkStore>() is not { } store) return null;
        try { return await store.ReconcilePublicationAsync(source, active, checkedSince, TimeProvider.System.GetUtcNow()).ConfigureAwait(false); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log(services, ex); return null; }
    }

    /// <summary>
    /// A confirmed withdrawal of <paramref name="publicationId"/>: only that publication's record is marked withdrawn, so a
    /// newer publication recorded for the same source in the meantime stays active.
    /// </summary>
    public static async Task WithdrawnAsync(IServiceProvider services, string source, Guid publicationId)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.GetService<BenchmarkStore>() is not { } store) return;
        try { await store.RecordWithdrawalAsync(source, publicationId, TimeProvider.System.GetUtcNow()).ConfigureAwait(false); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log(services, ex); }
    }

    private static void Log(IServiceProvider services, Exception ex) =>
        services.GetService<Microsoft.Extensions.Logging.ILoggerFactory>()?.CreateLogger(typeof(PublicationLedgerUi))
            .LogLedgerWriteFailed(ex);
}

internal static partial class PublicationLedgerLog
{
    [Microsoft.Extensions.Logging.LoggerMessage(Level = Microsoft.Extensions.Logging.LogLevel.Warning,
        Message = "The publication was confirmed by the portal, but the local publication ledger could not be updated.")]
    public static partial void LogLedgerWriteFailed(this Microsoft.Extensions.Logging.ILogger logger, Exception exception);
}
