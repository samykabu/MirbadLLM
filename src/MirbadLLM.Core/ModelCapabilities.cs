namespace MirbadLLM.Core;

public enum ModelTask { Chat, Embedding, Reranking, Planner }
public enum QualificationState { Supported, Unsupported, Unverified, Conflicting }

/// <summary>Deployment configuration evidence. Supported describes the configured task, and requires a live request to verify it.</summary>
public sealed record TaskQualification(ModelTask Task, QualificationState State, string Reason);

/// <summary>
/// What a definition says a model can do, for the places that describe models to clients (<c>/v1/models</c>, the
/// VS Code config export). Pure functions over the definition and its tags, no I/O.
/// </summary>
public static class ModelCapabilities
{
    public static bool IsChat(ModelDefinition model) =>
        Task(model).Task == ModelTask.Chat;

    public static TaskQualification Task(ModelDefinition model)
    {
        ArgumentNullException.ThrowIfNull(model);
        var args = model.ExtraArgs ?? [];
        bool rerankTag = HasTag(model, ModelTags.Reranker);
        bool embedTag = HasTag(model, ModelTags.Embedding);
        bool chatTag = HasTag(model, ModelTags.Chat);
        if (model.Runtime == RuntimeKind.LlamaCpp && model.LlamaCpp is { Embedding: true })
            return new(ModelTask.Embedding, QualificationState.Supported, "llama.cpp embedding mode is enabled.");
        if (model.Runtime == RuntimeKind.Vllm)
        {
            if (ModelTags.HasArg(args, "--convert", "classify") || ModelTags.HasArg(args, "--task", "score") || ModelTags.HasArg(args, "--task", "classify"))
                return new(ModelTask.Reranking, QualificationState.Supported, "vLLM is configured for scoring.");
            if (ModelTags.HasArg(args, "--convert", "embed") || ModelTags.HasArg(args, "--task", "embed") || ModelTags.HasArg(args, "--task", "embedding"))
                return new(ModelTask.Embedding, QualificationState.Supported, "vLLM is configured for embeddings.");
            if (ModelTags.HasArg(args, "--runner", "generate") || ModelTags.HasArg(args, "--task", "generate"))
                return new(ModelTask.Chat, QualificationState.Supported, "vLLM generation mode is configured.");
            if (ModelTags.HasArg(args, "--runner", "pooling"))
                return new(rerankTag ? ModelTask.Reranking : ModelTask.Embedding, QualificationState.Unverified, "vLLM pooling is configured. The artifact determines the pooling task.");
        }
        if (model.Runtime == RuntimeKind.Sglang && ContainerFlag(model, "--is-embedding") is not null)
            return new(rerankTag ? ModelTask.Reranking : ModelTask.Embedding, QualificationState.Unverified, "SGLang embedding mode is configured. The artifact determines the pooling task.");
        if (HasTag(model, ModelTags.Planner))
            return new(ModelTask.Planner, QualificationState.Unsupported, "This definition is for planning.");
        if (model.Runtime == RuntimeKind.Sglang && chatTag && (rerankTag || embedTag))
            return new(ModelTask.Chat, QualificationState.Conflicting, "The chat and pooling tags conflict. The SGLang launch does not request embedding mode. Verify with a chat request.");

        // Keep older definitions usable when their tags are the only task metadata.
        return new(rerankTag ? ModelTask.Reranking : embedTag ? ModelTask.Embedding : ModelTask.Chat,
            QualificationState.Unverified, "Inferred from legacy model metadata. Verify with a request to the deployment.");
    }

    public static bool ScenarioChat(ModelDefinition model) => IsChat(model) &&
        model.Runtime is RuntimeKind.Vllm or RuntimeKind.LlamaCpp or RuntimeKind.TensorFold or RuntimeKind.Sglang;

    public static bool RerankEndpoint(ModelDefinition model)
    {
        var task = Task(model);
        return task.Task == ModelTask.Reranking && model.Runtime switch
        {
            RuntimeKind.Vllm => task.State == QualificationState.Supported || ModelTags.HasArg(model.ExtraArgs ?? [], "--runner", "pooling"),
            RuntimeKind.Sglang => ContainerFlag(model, "--is-embedding") is not null,
            _ => false,
        };
    }

    public static string? ConfiguredEffort(ModelDefinition model) => IsChat(model) &&
        model.Runtime is RuntimeKind.Vllm or RuntimeKind.LlamaCpp or RuntimeKind.Sglang or RuntimeKind.Mlx &&
        ReasoningEffort.Levels.Contains(model.DefaultReasoningEffort) ? model.DefaultReasoningEffort : null;

    /// <summary>vLLM: a tool-call parser is set; SGLang: that flag in its extra arguments or the tag; the others: the <c>tool-calling</c> tag.</summary>
    public static bool ToolCalling(ModelDefinition model) =>
        model.Runtime == RuntimeKind.Vllm
            ? !string.IsNullOrWhiteSpace(model.ToolCallParser)
            : HasTag(model, ModelTags.ToolCalling) || (model.Runtime == RuntimeKind.Sglang && ContainerFlag(model, "--tool-call-parser") is not null);

    /// <summary>The <c>vision</c> or <c>multimodal</c> tag.</summary>
    public static bool Vision(ModelDefinition model) => IsChat(model) && (model.Runtime == RuntimeKind.LlamaCpp
        ? !string.IsNullOrWhiteSpace(model.LlamaCpp?.ProjectorFile)
        : HasTag(model, ModelTags.Vision) || HasTag(model, ModelTags.Multimodal));

    /// <summary>
    /// Context length in tokens per request: llama.cpp's context per slot, MLX's context size, SGLang's
    /// <c>--context-length</c> when its extra arguments set it, else the stored max model len.
    /// shortcut: without that flag SGLang reads the checkpoint's own limit, which only an inspected folder's stored value reflects.
    /// </summary>
    public static int MaxModelLen(ModelDefinition model) =>
        model.Runtime == RuntimeKind.LlamaCpp && model.LlamaCpp is { } llama ? llama.ContextSize
        : model.Runtime == RuntimeKind.Mlx && model.Mlx is { } mlx ? mlx.ContextSize
        : model.Runtime == RuntimeKind.Sglang && int.TryParse(ContainerFlag(model, "--context-length"), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int context) && context > 0 ? context
        : model.MaxModelLen;

    /// <summary>The value of <paramref name="flag"/> in the container's extra arguments (<c>--flag value</c> or <c>--flag=value</c>); null when it isn't set.</summary>
    public static string? ContainerFlag(ModelDefinition model, string flag)
    {
        var args = model.Container?.ExtraArgs ?? [];
        for (int i = 0; i < args.Count; i++)
        {
            if (args[i] == flag)
            {
                return i + 1 < args.Count ? args[i + 1] : "";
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
