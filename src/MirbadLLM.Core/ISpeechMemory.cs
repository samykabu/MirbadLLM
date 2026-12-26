namespace MirbadLLM.Core;

/// <summary>One resident checkpoint on a unified-memory speech node. Epoch changes on each use.</summary>
public sealed record SpeechResident(ModelDefinition Model, DateTimeOffset LastUsed, Guid Epoch);

/// <summary>Private worker inventory. Only inactive weights are offered for eviction.</summary>
public interface ISpeechMemory
{
    /// <summary>Read a snapshot without starting a model.</summary>
    Task<IReadOnlyList<SpeechResident>> ListAsync(CancellationToken ct);

    /// <summary>Release weights only if the snapshot is still current.</summary>
    Task<bool> UnloadAsync(SpeechResident resident, CancellationToken ct);
}
