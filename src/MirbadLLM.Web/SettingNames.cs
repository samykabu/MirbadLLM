using MirbadLLM.Core;

namespace MirbadLLM.Web;

/// <summary>
/// One name per setting on every runtime (changes.md B 20): the model editor's labels, the Apply dialog's list
/// (<see cref="SettingChanges"/>) and the help use these words, and a field's hint names the runtime's own flag
/// (<see cref="Flag"/>). Today the same setting was "Max model len", "Context size" and "Context tokens per request".
/// </summary>
public static class SettingNames
{
    /// <summary>The longest prompt plus answer one request may use (vLLM max model len, llama.cpp context per slot).</summary>
    public const string ContextPerRequest = "Context per request";

    /// <summary>How many requests run at once (vLLM max num seqs, llama.cpp slots, MLX parallel requests).</summary>
    public const string ConcurrentRequests = "Concurrent requests";

    /// <summary>The number format of the KV cache (vLLM KV cache dtype, llama.cpp -ctk/-ctv, MLX KV bits).</summary>
    public const string KvCacheType = "KV cache type";

    /// <summary>The memory MirbadLLM sets aside for the model.</summary>
    public const string MemoryBudget = "Memory budget";

    /// <summary>Drafting tokens ahead (vLLM and SGLang speculative config, llama.cpp and MLX draft model, TensorFold drafter).</summary>
    public const string SpeculativeDecoding = "Speculative decoding";

    /// <summary>The five settings that carry one name on every runtime.</summary>
    public static IReadOnlyList<string> Unified { get; } =
        [ContextPerRequest, ConcurrentRequests, KvCacheType, MemoryBudget, SpeculativeDecoding];

    /// <summary>
    /// The runtime's own flag for <paramref name="setting"/> (one of <see cref="Unified"/>), shown as the field's hint:
    /// "--max-model-len" on vLLM, "-np" on llama.cpp. Null when the runtime has no flag for it (MirbadLLM's own admission
    /// figure, or a setting that runtime does not take). The flags are the ones the launch builders emit
    /// (VllmArgsBuilder, LlamaCppArgsBuilder, MlxArgsBuilder, TensorFoldArgs, BasaltArgs, SglangSpeculativeArgs).
    /// </summary>
    public static string? Flag(RuntimeKind runtime, string setting) => (runtime, setting) switch
    {
        (RuntimeKind.Vllm, ContextPerRequest) => "--max-model-len",
        (RuntimeKind.Vllm, ConcurrentRequests) => "--max-num-seqs",
        (RuntimeKind.Vllm, KvCacheType) => "--kv-cache-dtype",
        (RuntimeKind.Vllm, MemoryBudget) => "--gpu-memory-utilization",
        (RuntimeKind.Vllm, SpeculativeDecoding) => "--speculative-config",
        (RuntimeKind.LlamaCpp, ContextPerRequest) => "-c",
        (RuntimeKind.LlamaCpp, ConcurrentRequests) => "-np",
        (RuntimeKind.LlamaCpp, KvCacheType) => "-ctk / -ctv",
        (RuntimeKind.LlamaCpp, SpeculativeDecoding) => "-md",
        (RuntimeKind.Mlx, ConcurrentRequests) => "--decode-concurrency",
        (RuntimeKind.Mlx, KvCacheType) => "--kv-bits",
        (RuntimeKind.Mlx, SpeculativeDecoding) => "--draft-model",
        (RuntimeKind.Sglang, SpeculativeDecoding) => "--speculative-algorithm",
        (RuntimeKind.TensorFold, ContextPerRequest) => "--context",
        (RuntimeKind.TensorFold, ConcurrentRequests) => "--parallel",
        (RuntimeKind.TensorFold, KvCacheType) => "--kv-cache",
        (RuntimeKind.TensorFold, SpeculativeDecoding) => "--drafter",
        (RuntimeKind.Basalt, ContextPerRequest) => "--max-context",
        (RuntimeKind.Basalt, ConcurrentRequests) => "--max-running",
        (RuntimeKind.Basalt, KvCacheType) => "--kv",
        _ => null,
    };
}
