using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace MirbadLLM.Orchestration.Benchmarking;

/// <summary>
/// What this instance knows it published: one record per publication source, written only after the portal confirmed an
/// explicit publish (or a status check found one), and marked withdrawn after a confirmed withdrawal or a check that
/// found none. It never triggers publication; it lets private screens show what has left the instance. Publications made
/// before the ledger existed appear once the operator checks their status.
/// </summary>
/// <param name="Source">The publication source key (for a scenario trial <c>scenario/{executionId}/{window}/{repetition}[/…]</c>).</param>
public sealed record PublicationRecord(string Source, Guid PublicationId, DateTimeOffset RecordedAt, DateTimeOffset? WithdrawnAt = null)
{
    public bool Active => WithdrawnAt is null;

    /// <summary>The scenario execution, window and repetition a scenario source names; null for any other source.</summary>
    public (Guid Execution, int Window, int Repetition)? ScenarioTrial
    {
        get
        {
            var parts = Source.Split('/');
            return parts.Length >= 4 && parts[0] == "scenario" && Guid.TryParse(parts[1], out var id) &&
                int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int window) &&
                int.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out int repetition)
                ? (id, window, repetition) : null;
        }
    }
}

/// <summary>What a status check did to the local ledger.</summary>
public enum PublicationReconcile
{
    /// <summary>The ledger now matches the portal's answer (or already did).</summary>
    Applied,

    /// <summary>
    /// The ledger changed after the check started (a publish or withdrawal recorded meanwhile), so the check cannot prove
    /// it describes the current publication; the newer local record is kept.
    /// </summary>
    Superseded,
}

public sealed partial class BenchmarkStore
{
    /// <summary>
    /// One gate per data folder (not per store instance), so every read-compare-write of a ledger record is atomic even
    /// when a publish, a status check and a withdrawal for the same source overlap.
    /// </summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, SemaphoreSlim> LedgerGates =
        new(StringComparer.OrdinalIgnoreCase);

    private string PublicationsDirectory => Path.Combine(_root, "publications");

    private SemaphoreSlim LedgerGate => LedgerGates.GetOrAdd(Path.GetFullPath(PublicationsDirectory), _ => new SemaphoreSlim(1, 1));

    private static string PublicationKey(string source) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(source)));

    public Task<IReadOnlyList<PublicationRecord>> PublicationsAsync(CancellationToken ct = default) =>
        ReadAllAsync<PublicationRecord>(PublicationsDirectory, ct);

    /// <summary>The record kept for <paramref name="source"/>, active or withdrawn; null when none is kept.</summary>
    public async Task<PublicationRecord?> PublicationAsync(string source, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        return (await PublicationsAsync(ct).ConfigureAwait(false)).FirstOrDefault(p => p.Source == source);
    }

    /// <summary>Records a publication the portal confirmed for <paramref name="source"/> (a newer revision replaces the record).</summary>
    public async Task RecordPublicationAsync(string source, Guid publicationId, DateTimeOffset at, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        await LedgerGate.WaitAsync(ct).ConfigureAwait(false);
        try { await WriteAsync(PublicationsDirectory, PublicationKey(source), new PublicationRecord(source, publicationId, at), ct).ConfigureAwait(false); }
        finally { LedgerGate.Release(); }
    }

    /// <summary>
    /// Marks the recorded publication of <paramref name="source"/> withdrawn, but only when it is still
    /// <paramref name="publicationId"/>: a newer publication recorded meanwhile stays active. Returns whether a record changed.
    /// </summary>
    public async Task<bool> RecordWithdrawalAsync(string source, Guid publicationId, DateTimeOffset at, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        await LedgerGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var existing = await PublicationAsync(source, ct).ConfigureAwait(false);
            if (existing is not { Active: true } || existing.PublicationId != publicationId) return false;
            await WriteAsync(PublicationsDirectory, PublicationKey(source), existing with { WithdrawnAt = at }, ct).ConfigureAwait(false);
            return true;
        }
        finally { LedgerGate.Release(); }
    }

    /// <summary>
    /// Marks whatever publication is recorded for <paramref name="source"/> withdrawn. Kept for callers that have no
    /// publication id; prefer the id-checked overload, which cannot withdraw a newer publication by mistake.
    /// </summary>
    public async Task RecordWithdrawalAsync(string source, DateTimeOffset at, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        await LedgerGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var existing = await PublicationAsync(source, ct).ConfigureAwait(false);
            if (existing is { Active: true })
                await WriteAsync(PublicationsDirectory, PublicationKey(source), existing with { WithdrawnAt = at }, ct).ConfigureAwait(false);
        }
        finally { LedgerGate.Release(); }
    }

    /// <summary>
    /// Applies a portal status check that started at <paramref name="checkedSince"/>: <paramref name="active"/> is the
    /// publication the portal reported, null for none. When the ledger record changed at or after that moment the check
    /// may predate it, so nothing is written and <see cref="PublicationReconcile.Superseded"/> is returned.
    /// </summary>
    public async Task<PublicationReconcile> ReconcilePublicationAsync(string source, Guid? active, DateTimeOffset checkedSince, DateTimeOffset at,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        await LedgerGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var existing = await PublicationAsync(source, ct).ConfigureAwait(false);
            var changedAt = existing is null ? (DateTimeOffset?)null : existing.WithdrawnAt ?? existing.RecordedAt;
            if (changedAt >= checkedSince) return PublicationReconcile.Superseded;
            if (active is { } id)
            {
                if (existing is not { Active: true } || existing.PublicationId != id)
                    await WriteAsync(PublicationsDirectory, PublicationKey(source), new PublicationRecord(source, id, at), ct).ConfigureAwait(false);
            }
            else if (existing is { Active: true })
            {
                await WriteAsync(PublicationsDirectory, PublicationKey(source), existing with { WithdrawnAt = at }, ct).ConfigureAwait(false);
            }
            return PublicationReconcile.Applied;
        }
        finally { LedgerGate.Release(); }
    }
}
