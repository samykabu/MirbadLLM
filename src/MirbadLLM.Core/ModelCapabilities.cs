using System.Globalization;

namespace MirbadLLM.Core;

public enum ModelTask { Chat, Embedding, Reranking, Planner }
public enum QualificationState { Supported, Unsupported, Unverified, Conflicting }

/// <summary>Deployment configuration evidence. Supported describes the configured task, and requires a live request to verify it.</summary>
public sealed record TaskQualification(ModelTask Task, QualificationState State, string Reason, bool Callable = true);

/// <summary>
/// What a definition says a model can do, for the places that describe models to clients (<c>/v1/models</c>, the
/// VS Code config export). Pure functions over the definition and its tags, no I/O.
/// </summary>
public static class ModelCapabilities
{
    public static bool IsChat(ModelDefinition model) => Task(model) is { Task: ModelTask.Chat, Callable: true };

    public static TaskQualification Task(ModelDefinition model)
    {
        ArgumentNullException.ThrowIfNull(model);
        var args = model.ExtraArgs ?? [];
        bool rerankTag = HasTag(model, ModelTags.Reranker);
        bool embedTag = HasTag(model, ModelTags.Embedding);
        bool chatTag = HasTag(model, ModelTags.Chat);
        if (HasTag(model, ModelTags.Planner))
            return new(ModelTask.Planner, QualificationState.Unsupported, "This definition is for planning.", Callable: false);

        TaskQualification Configured(ModelTask selected, string reason, QualificationState state = QualificationState.Supported)
        {
            bool conflict = (chatTag && selected != ModelTask.Chat) || (embedTag && selected != ModelTask.Embedding) ||
                (rerankTag && selected != ModelTask.Reranking);
            return new(selected, conflict ? QualificationState.Conflicting : state,
                conflict ? $"{reason} The model tags disagree with the launch configuration." : reason);
        }

        if (model.Runtime == RuntimeKind.LlamaCpp && model.LlamaCpp is { } llama)
            return llama.Embedding ? Configured(ModelTask.Embedding, "llama.cpp embedding mode is enabled.")
                : Configured(ModelTask.Chat, "llama.cpp is configured for generation.");
        if (model.Runtime == RuntimeKind.Vllm)
        {
            bool score = VllmScoring(args);
            bool embed = ModelTags.HasArg(args, "--convert", "embed") || ModelTags.HasArg(args, "--task", "embed") || ModelTags.HasArg(args, "--task", "embedding");
            bool generate = ModelTags.HasArg(args, "--runner", "generate") || ModelTags.HasArg(args, "--task", "generate");
            bool pool = ModelTags.HasArg(args, "--runner", "pooling");
            if ((score && embed) || (generate && (score || embed || pool)))
                return new(ModelTask.Chat, QualificationState.Conflicting, "The vLLM launch arguments select conflicting tasks.", Callable: false);
            if (score) return Configured(ModelTask.Reranking, "vLLM is configured for scoring.");
            if (embed) return Configured(ModelTask.Embedding, "vLLM is configured for embeddings.");
            if (generate) return Configured(ModelTask.Chat, "vLLM generation mode is configured.");
            if (pool) return PoolingTask("vLLM is configured for pooling.");
        }
        if (model.Runtime == RuntimeKind.Sglang)
        {
            var containerArgs = model.Container?.ExtraArgs ?? [];
            if (InvalidSglangEmbeddingFlag(containerArgs))
                return new(ModelTask.Embedding, QualificationState.Conflicting, "SGLang expects a single bare --is-embedding switch.", Callable: false);
            if (containerArgs.Contains("--is-embedding", StringComparer.Ordinal)) return PoolingTask("SGLang is configured for embedding mode.");
            bool chatEvidence = chatTag || HasTag(model, ModelTags.ToolCalling) || ContainerFlag(model, "--tool-call-parser") is { Length: > 0 };
            if (chatEvidence && (rerankTag || embedTag))
                return new(ModelTask.Chat, QualificationState.Conflicting, "Chat metadata and pooling tags disagree. The SGLang launch does not request embedding mode. Verify with a chat request.");
        }

        if ((chatTag && (rerankTag || embedTag)) || (embedTag && rerankTag))
            return new(ModelTask.Chat, QualificationState.Conflicting, "Model tags select conflicting tasks. Configure the runtime task or correct the tags.", Callable: false);

        // Keep older definitions usable when their tags are the only task metadata.
        return new(rerankTag ? ModelTask.Reranking : embedTag ? ModelTask.Embedding : ModelTask.Chat,
            QualificationState.Unverified, "Inferred from legacy model metadata. Verify with a request to the deployment.");

        TaskQualification PoolingTask(string evidence) => embedTag && rerankTag
            ? new(ModelTask.Embedding, QualificationState.Conflicting, $"{evidence} Embedding and reranking tags disagree. Verify the artifact task.", Callable: false)
            : Configured(rerankTag ? ModelTask.Reranking : ModelTask.Embedding,
                $"{evidence} The artifact determines the pooling task.", QualificationState.Unverified);
    }

    public static bool ScenarioChat(ModelDefinition model) => IsChat(model) &&
        model.Runtime is RuntimeKind.Vllm or RuntimeKind.LlamaCpp or RuntimeKind.TensorFold or RuntimeKind.Sglang or RuntimeKind.Basalt;

    public static bool RerankEndpoint(ModelDefinition model)
    {
        var task = Task(model);
        return task is { Task: ModelTask.Reranking, Callable: true } && model.Runtime switch
        {
            RuntimeKind.Vllm => VllmScoring(model.ExtraArgs ?? []) || ModelTags.HasArg(model.ExtraArgs ?? [], "--runner", "pooling"),
            RuntimeKind.Sglang => model.Container?.ExtraArgs.Contains("--is-embedding", StringComparer.Ordinal) == true,
            _ => false,
        };
    }

    private static bool VllmScoring(IReadOnlyList<string> args) => ModelTags.HasArg(args, "--convert", "classify") ||
        ModelTags.HasArg(args, "--task", "score") || ModelTags.HasArg(args, "--task", "classify");

    private static bool InvalidSglangEmbeddingFlag(IReadOnlyList<string> args)
    {
        int count = 0;
        for (int i = 0; i < args.Count; i++)
        {
            string arg = args[i].Trim();
            if (arg.StartsWith("--is-embedding=", StringComparison.Ordinal) || arg.StartsWith("--is-embedding ", StringComparison.Ordinal)) return true;
            if (arg == "--is-embedding" && (args[i] != arg || ++count > 1 ||
                (i + 1 < args.Count && !args[i + 1].StartsWith('-')))) return true;
        }
        return false;
    }

    public static bool CanConfigureEffort(RuntimeKind runtime) => runtime is RuntimeKind.Vllm or RuntimeKind.LlamaCpp or RuntimeKind.Sglang or RuntimeKind.Mlx;

    public static string? ConfiguredEffort(ModelDefinition model) => IsChat(model) && CanConfigureEffort(model.Runtime) &&
        ReasoningEffort.Levels.Contains(model.DefaultReasoningEffort) ? model.DefaultReasoningEffort : null;

    /// <summary>vLLM: a tool-call parser is set; SGLang: that flag in its extra arguments or the tag; the others: the <c>tool-calling</c> tag.</summary>
    public static bool ToolCalling(ModelDefinition model) => IsChat(model) &&
        (model.Runtime == RuntimeKind.Vllm
            ? !string.IsNullOrWhiteSpace(model.ToolCallParser)
            : HasTag(model, ModelTags.ToolCalling) || (model.Runtime == RuntimeKind.Sglang && ContainerFlag(model, "--tool-call-parser") is { Length: > 0 }));

    public static QualificationState VisionQualification(ModelDefinition model)
    {
        if (!IsChat(model)) return QualificationState.Unsupported;
        bool tag = HasTag(model, ModelTags.Vision) || HasTag(model, ModelTags.Multimodal);
        if (model.Runtime != RuntimeKind.LlamaCpp) return tag ? QualificationState.Unverified : QualificationState.Unsupported;
        if (!string.IsNullOrWhiteSpace(model.LlamaCpp?.ProjectorFile)) return QualificationState.Supported;
        return tag ? QualificationState.Conflicting : QualificationState.Unsupported;
    }

    public static bool Vision(ModelDefinition model) => VisionQualification(model) is QualificationState.Supported or QualificationState.Unverified;

    /// <summary>
    /// Context length in tokens per request: llama.cpp's context per slot, MLX's context size, SGLang's
    /// <c>--context-length</c> when its extra arguments set it, else the stored max model len.
    /// shortcut: without that flag SGLang reads the checkpoint's own limit, which only an inspected folder's stored value reflects.
    /// </summary>
    public static int MaxModelLen(ModelDefinition model) =>
        model.Runtime == RuntimeKind.LlamaCpp && model.LlamaCpp is { } llama ? llama.ContextSize
        : model.Runtime == RuntimeKind.Mlx && model.Mlx is { } mlx ? mlx.ContextSize
        : model.Runtime == RuntimeKind.Sglang && SglangContextLength(model) is { } context ? context
        : model.MaxModelLen;

    private static readonly (string Suffix, decimal Multiplier, NumberStyles Style)[] SglangContextUnits =
    [
        ("k", 1_000, NumberStyles.AllowDecimalPoint), ("M", 1_000_000, NumberStyles.AllowDecimalPoint),
        ("G", 1_000_000_000, NumberStyles.AllowDecimalPoint), ("Ki", 1_024, NumberStyles.None),
        ("Mi", 1_048_576, NumberStyles.None), ("Gi", 1_073_741_824, NumberStyles.None),
    ];

    public static int? SglangContextLength(ModelDefinition model)
    {
        var value = ContainerFlag(model, "--context-length")?.Trim();
        if (value is null) return null;
        if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int plain) && plain > 0) return plain;
        foreach (var (suffix, multiplier, style) in SglangContextUnits)
        {
            if (value.EndsWith(suffix, StringComparison.Ordinal) &&
                decimal.TryParse(value.AsSpan(0, value.Length - suffix.Length), style, CultureInfo.InvariantCulture, out decimal number) &&
                number >= 1 / multiplier && number <= int.MaxValue / multiplier) return (int)(number * multiplier);
        }
        return null;
    }

    /// <summary>The value of <paramref name="flag"/> in the container's extra arguments (<c>--flag value</c> or <c>--flag=value</c>); null when it isn't set.</summary>
    public static string? ContainerFlag(ModelDefinition model, string flag)
    {
        var args = model.Container?.ExtraArgs ?? [];
        for (int i = args.Count - 1; i >= 0; i--)
        {
            if (args[i] == flag)
            {
                return i + 1 < args.Count && !args[i + 1].StartsWith('-') ? args[i + 1] : "";
            }

            if (args[i].StartsWith(flag + "=", StringComparison.Ordinal))
            {
                return args[i][(flag.Length + 1)..];
            }
        }

        return null;
    }

    private static bool HasTag(ModelDefinition model, string tag) => (model.Tags ?? []).Contains(tag, StringComparer.Ordinal);
}
