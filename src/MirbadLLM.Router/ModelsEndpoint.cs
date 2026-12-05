using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;

namespace MirbadLLM.Router;

/// <summary>
/// <c>GET /v1/models</c>: OpenAI list shape containing the Ready models, and the Stopped or Failed ones a request would
/// start (start on request), so a client that offers a model picker can choose them. In the P2 maintenance order (only node-scoped
/// windows open, design §6.5 item 2) it never answers 503: it lists the Ready models that are serving now, leaving out the
/// ones a window pauses, as not-Ready models are left out. A global window is answered 503 by the gate in front of it.
/// Besides the OpenAI fields each entry carries <c>max_model_len</c> (context per request) and <c>capabilities</c>
/// (<c>chat</c>, <c>embeddings</c>, <c>tool_calling</c>, <c>vision</c>, see <see cref="ModelCapabilities"/>) from the
/// model's definition, so a client can pick models without a hand-written list; both are omitted when the definition is
/// unknown. A model tagged Reasoning is listed a second time as "&lt;served&gt;-nothink" (<see cref="NoThinking"/>).
/// </summary>
internal static class ModelsEndpoint
{
    public static async Task<IResult> HandleAsync(HttpContext context, IModelEndpointResolver resolver, CancellationToken ct)
    {
        var data = (await ListServedAsync(context.RequestServices, resolver, ct))
            .Select(m => new ModelListEntry(
                m.Name,
                "model",
                0,
                "mirbadllm",
                m.Definition is null ? null : ModelCapabilities.MaxModelLen(m.Definition),
                m.Definition is null ? null : new ModelListCapabilities(
                    ModelCapabilities.IsChat(m.Definition),
                    PoolingDetection.Detect(m.Definition) == PoolingMode.Embedding,
                    ModelCapabilities.ToolCalling(m.Definition),
                    ModelCapabilities.Vision(m.Definition),
                    PoolingDetection.Detect(m.Definition) == PoolingMode.Reranker),
                m.Definition is null || m.IsNoThinking ? null : ModelCapabilities.ConfiguredEffort(m.Definition),
                m.Definition is null ? null : QualificationOf(m.Definition, m.State)))
            .ToArray();

        return Results.Json(new ModelListResponse("list", data));
    }

    private static ModelListQualification QualificationOf(ModelDefinition definition, ModelState state)
    {
        var task = ModelCapabilities.Task(definition);
        return new(state == ModelState.Ready ? "loaded" : "hotloadable", task.Task.ToString().ToLowerInvariant(),
            task.State.ToString().ToLowerInvariant(), task.Reason, ModelCapabilities.VisionQualification(definition).ToString().ToLowerInvariant());
    }

    /// <summary>
    /// The names clients can call now, in the order <c>GET /v1/models</c> lists them: every Ready model no maintenance
    /// window pauses, each followed by its "-nothink" name when it is offered. The Ollama list (<c>GET /api/tags</c>) reads
    /// the same list, so the two never differ. A Stopped or Failed model that a request starts (the rule of
    /// <c>ProxyHandler</c>: <see cref="MirbadLLMOptions.AutoStartOnRequest"/> or the model's own setting) is callable too
    /// and is listed, unless <paramref name="loadedOnly"/> asks for the models in memory (<c>GET /api/ps</c>).
    /// </summary>
    internal static async Task<IReadOnlyList<ServedModel>> ListServedAsync(
        IServiceProvider services, IModelEndpointResolver resolver, CancellationToken ct, bool loadedOnly = false)
    {
        var endpoints = await resolver.ListAsync(ct);
        var registry = services.GetService<IModelRegistry>();
        var paused = await RouterMaintenance.PausedModelsAsync(
            services.GetService<IMaintenanceMode>(), RouterMaintenance.NodeScoped(services), registry, ct);
        var definitions = registry is null ? [] : (await registry.ListAsync(ct)).ToDictionary(m => m.Id, StringComparer.Ordinal);
        var served = endpoints.Select(e => e.ServedName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool startsAny = services.GetService<IOptions<MirbadLLMOptions>>()?.Value.AutoStartOnRequest == true;
        bool Callable(ModelEndpoint e) => e.State == ModelState.Ready ||
            (!loadedOnly && e.State is ModelState.Stopped or ModelState.Failed &&
             (startsAny || definitions.GetValueOrDefault(e.ModelId)?.StartOnRequest == true));
        return endpoints
            .Where(e => Callable(e) && paused?.Invoke(e.ModelId) != true)
            .SelectMany(e =>
            {
                var definition = definitions.GetValueOrDefault(e.ModelId);
                var entry = new ServedModel(e.ServedName, definition, e.State, IsNoThinking: false);
                string alias = NoThinking.NameFor(e.ServedName);
                return definition is not null && NoThinking.Offered(definition) && !served.Contains(alias)
                    ? [entry, new ServedModel(alias, definition, e.State, IsNoThinking: true)]
                    : new[] { entry };
            })
            .ToArray();
    }

    /// <summary>One callable name: a served name, or its "-nothink" name (<paramref name="IsNoThinking"/>); the definition is null when the registry has none.</summary>
    internal sealed record ServedModel(string Name, ModelDefinition? Definition, ModelState State, bool IsNoThinking);

    private sealed record ModelListResponse(
        [property: JsonPropertyName("object")] string Object,
        [property: JsonPropertyName("data")] IReadOnlyList<ModelListEntry> Data);

    private sealed record ModelListEntry(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("object")] string Object,
        [property: JsonPropertyName("created")] long Created,
        [property: JsonPropertyName("owned_by")] string OwnedBy,
        [property: JsonPropertyName("max_model_len"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? MaxModelLen,
        [property: JsonPropertyName("capabilities"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ModelListCapabilities? Capabilities,
        [property: JsonPropertyName("default_reasoning_effort"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? DefaultReasoningEffort,
        [property: JsonPropertyName("mirbad"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ModelListQualification? Qualification);

    private sealed record ModelListQualification(
        [property: JsonPropertyName("availability")] string Availability,
        [property: JsonPropertyName("task")] string Task,
        [property: JsonPropertyName("task_state")] string TaskState,
        [property: JsonPropertyName("task_reason")] string TaskReason,
        [property: JsonPropertyName("vision_state")] string VisionState);

    private sealed record ModelListCapabilities(
        [property: JsonPropertyName("chat")] bool Chat,
        [property: JsonPropertyName("embeddings")] bool Embeddings,
        [property: JsonPropertyName("tool_calling")] bool ToolCalling,
        [property: JsonPropertyName("vision")] bool Vision,
        [property: JsonPropertyName("reranking"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Reranking);
}
