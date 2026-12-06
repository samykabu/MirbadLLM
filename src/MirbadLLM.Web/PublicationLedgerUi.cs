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

    /// <summary>A status check or a withdrawal: <paramref name="active"/> is the portal's current answer.</summary>
    public static async Task ReconcileAsync(IServiceProvider services, string source, Guid? active)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.GetService<BenchmarkStore>() is not { } store) return;
        try
        {
            var now = TimeProvider.System.GetUtcNow();
            if (active is { } id)
            {
                var known = (await store.PublicationsAsync().ConfigureAwait(false)).FirstOrDefault(p => p.Source == source && p.Active);
                if (known?.PublicationId != id) await store.RecordPublicationAsync(source, id, now).ConfigureAwait(false);
            }
            else
            {
                await store.RecordWithdrawalAsync(source, now).ConfigureAwait(false);
            }
        }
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
