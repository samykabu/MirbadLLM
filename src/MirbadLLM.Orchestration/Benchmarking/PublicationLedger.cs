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

public sealed partial class BenchmarkStore
{
    private string PublicationsDirectory => Path.Combine(_root, "publications");

    private static string PublicationKey(string source) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(source)));

    public Task<IReadOnlyList<PublicationRecord>> PublicationsAsync(CancellationToken ct = default) =>
        ReadAllAsync<PublicationRecord>(PublicationsDirectory, ct);

    /// <summary>Records a publication the portal confirmed for <paramref name="source"/> (a newer revision replaces the record).</summary>
    public Task RecordPublicationAsync(string source, Guid publicationId, DateTimeOffset at, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        return WriteAsync(PublicationsDirectory, PublicationKey(source), new PublicationRecord(source, publicationId, at), ct);
    }

    /// <summary>Marks the recorded publication of <paramref name="source"/> withdrawn; nothing to do when none is recorded.</summary>
    public async Task RecordWithdrawalAsync(string source, DateTimeOffset at, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        var existing = (await PublicationsAsync(ct).ConfigureAwait(false)).FirstOrDefault(p => p.Source == source && p.Active);
        if (existing is not null)
            await WriteAsync(PublicationsDirectory, PublicationKey(source), existing with { WithdrawnAt = at }, ct).ConfigureAwait(false);
    }
}
