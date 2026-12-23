namespace MirbadLLM.Core;

public enum ModelState
{
    Stopped,
    Starting,
    Ready,
    Stopping,
    Failed,
}

/// <summary>Runtime view of one model. <see cref="HostPort"/> is the published loopback port, when any.</summary>
/// <param name="RestartPending">True while the container (Starting or Ready) was launched with a configuration
/// that differs from the saved definition, so the saved settings only take effect after a restart. False when
/// unknown (e.g. a container started before launch configurations were recorded).</param>
public sealed record ModelStatus(
    string Id,
    ModelState State,
    string? ContainerId = null,
    int? HostPort = null,
    DateTimeOffset? Since = null,
    string? Error = null,
    bool RestartPending = false)
{
    /// <summary>Set when the model's image tag now names another image than the pinned one; null otherwise.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ImageChange? ImageChanged { get; init; }
}

/// <summary>
/// The node reports the model's image tag (<see cref="ContainerRuntimeSettings.Image"/>) on <paramref name="Current"/>,
/// not on the image the recipe refresh pinned (<see cref="ContainerRuntimeSettings.PinnedImageId"/>).
/// </summary>
public sealed record ImageChange(string Pinned, string Current)
{
    public string Message { get; } = "Image changed";

    /// <summary>The change <paramref name="images"/> (a node's report) shows for <paramref name="model"/>; null when none or not pinned.</summary>
    public static ImageChange? Of(ModelDefinition? model, IReadOnlyList<ImageInfo>? images) =>
        model?.Container is { PinnedImageId: { } pinned, Image: var image } &&
        images?.FirstOrDefault(i => i.Ref == image)?.Id is { } current && current != pinned
            ? new(pinned, current)
            : null;
}

/// <summary>Where the router sends traffic for a served model name.</summary>
public sealed record ModelEndpoint(string ModelId, string ServedName, Uri BaseUri, ModelState State);

/// <summary>Host unified-memory snapshot (DGX Spark: CPU and GPU share it).</summary>
public sealed record MemorySnapshot(double TotalGiB, double AvailableGiB);

/// <summary>Live numbers scraped from a vLLM <c>/metrics</c> endpoint.</summary>
public sealed record ModelMetrics(
    double RunningRequests,
    double WaitingRequests,
    double KvCacheUsage,
    double GenerationTokensPerSecond,
    double PromptTokensPerSecond)
{
    /// <summary>True when llama.cpp throughput updates on request completion.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool GenerationRateOnCompletion { get; init; }
}

/// <summary>Per-served-model counters kept by the router.</summary>
public sealed record RouterModelStats(string ServedName, long TotalRequests, long FailedRequests, int InFlight);
