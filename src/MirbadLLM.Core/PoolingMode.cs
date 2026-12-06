namespace MirbadLLM.Core;

/// <summary>What kind of model vLLM runs: a generation (chat) model, or a pooling model that returns vectors or scores.</summary>
public enum PoolingMode
{
    /// <summary>A generation model (chat/completions).</summary>
    None,

    /// <summary>An embedding model (<c>/v1/embeddings</c>).</summary>
    Embedding,

    /// <summary>A reranker / cross-encoder (<c>/v1/score</c>, <c>/v1/rerank</c>).</summary>
    Reranker,
}

/// <summary>Compatibility projection for existing benchmark and telemetry readers.</summary>
public static class PoolingDetection
{
    public static PoolingMode Detect(ModelDefinition model) => ModelCapabilities.Task(model) switch
    {
        { Task: ModelTask.Embedding, Callable: true } => PoolingMode.Embedding,
        { Task: ModelTask.Reranking, Callable: true } => PoolingMode.Reranker,
        _ => PoolingMode.None,
    };
}
