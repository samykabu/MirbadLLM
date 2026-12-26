namespace MirbadLLM.Core;

/// <summary>Fixed worker keys and reservation sizes, including CUDA initialization and inference workspace.</summary>
public sealed record SpeechModel(string Key, string Name, string? Voice, double BudgetGiB)
{
    public static IReadOnlyList<SpeechModel> Catalog { get; } = Array.AsReadOnly<SpeechModel>(
    [
        new("qwen3-asr-0.6b", "Qwen3 ASR 0.6B", null, 3),
        new("harf-sy", "Harf Syrian", "sy", 4),
        new("harf-sa", "Harf Saudi", "sa", 4),
    ]);
}

/// <summary>One resident checkpoint on a unified-memory speech node. Epoch changes on each use.</summary>
public sealed record SpeechResident(ModelDefinition Model, DateTimeOffset LastUsed, Guid Epoch);

/// <summary>Private worker inventory. Only inactive weights are offered for eviction.</summary>
public interface ISpeechMemory
{
    /// <summary>Read a snapshot without starting a model.</summary>
    Task<IReadOnlyList<SpeechResident>> ListAsync(CancellationToken ct);

    /// <summary>Periodic sweep only. Restore pinned models and list remaining idle candidates.</summary>
    Task<IReadOnlyList<SpeechResident>> ReconcileAsync(CancellationToken ct) => ListAsync(ct);

    /// <summary>Release weights only if the snapshot is still current.</summary>
    Task<bool> UnloadAsync(SpeechResident resident, CancellationToken ct);
}
