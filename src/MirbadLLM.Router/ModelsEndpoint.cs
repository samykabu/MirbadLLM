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
/// Every stable name (<see cref="StableName"/>) is listed after the models, whatever the state of its list, so a client
/// configured with it always finds it. Its entry carries <c>stable_name</c> (the mode and the served names of its list)
/// and otherwise describes the model that stands for it now (<see cref="StableNameView.Preview"/>).
/// </summary>
internal static class ModelsEndpoint
{
    public static async Task<IResult> HandleAsync(HttpContext context, IModelEndpointResolver resolver, CancellationToken ct)
    {
        bool includeMirbad = string.Equals(context.Request.Query["include"], "mirbad", StringComparison.OrdinalIgnoreCase);
        var served = await ListServedAsync(context.RequestServices, resolver, ct);
        var qualification = context.RequestServices.GetService<IDeploymentQualification>();
        var readings = qualification is null ? [] : await Task.WhenAll(served.Where(m => m.State == ModelState.Ready)
            .Select(m => m.Definition?.Id).OfType<string>().Distinct(StringComparer.Ordinal)
            .Select(async id => (Id: id, Evidence: await qualification.ReadAsync(id, ct))));
        var evidenceById = readings.ToDictionary(r => r.Id, r => r.Evidence, StringComparer.Ordinal);

        var data = served.Select(m => Entry(m) with
        {
            StableName = m.Stable is { } stable
                ? new ModelListStableName(stable.Name.Mode.ToString().ToLowerInvariant(), [.. stable.Targets.Select(t => t.Label)])
                : null,
        }).ToArray();
        if (SpeechProxy.Endpoint(context) is { } endpoint && await SpeechProxy.ReadyAsync(context, endpoint, ct))
        {
            data = [.. data, Audio("qwen3-asr-0.6b", true), Audio("harf-arabic", false)];
        }
        return Results.Json(new ModelListResponse("list", data));

        static ModelListEntry Audio(string name, bool asr) => new(name, "model", 0, "mirbadllm", null,
            new ModelListCapabilities(false, false, false, false, false, asr, !asr), null, null,
            Voices: asr ? null : ["sy", "sa"]);

        ModelListEntry Entry(ServedModel m)
        {
            if (m.Definition is not { } definition) return new ModelListEntry(m.Name, "model", 0, "mirbadllm", null, null, null, null);
            var evidence = evidenceById.GetValueOrDefault(definition.Id) ?? [];
            bool Offers(DeploymentProbeTask task, bool configured) => DeploymentProbeEvidence.Offers(evidence, task, configured);
            bool chat = Offers(DeploymentProbeTask.Chat, ModelCapabilities.IsChat(definition));
            var capabilities = new ModelListCapabilities(chat,
                Offers(DeploymentProbeTask.Embedding, PoolingDetection.Detect(definition) == PoolingMode.Embedding),
                chat && Offers(DeploymentProbeTask.ToolCalling, ModelCapabilities.ToolCalling(definition)),
                chat && DeploymentProbeEvidence.OffersVision(evidence, ModelCapabilities.Vision(definition)),
                includeMirbad && Offers(DeploymentProbeTask.Reranking, PoolingDetection.Detect(definition) == PoolingMode.Reranker));
            return new ModelListEntry(m.Name, "model", 0, "mirbadllm", ModelCapabilities.MaxModelLen(definition), capabilities,
                includeMirbad && chat && !m.IsNoThinking ? ModelCapabilities.ConfiguredEffort(definition) : null,
                includeMirbad ? QualificationOf(definition, m.State, evidence) : null);
        }
    }

    private static ModelListQualification QualificationOf(ModelDefinition definition, ModelState state, IReadOnlyList<DeploymentProbeEvidence> evidence)
    {
        var task = ModelCapabilities.Task(definition);
        return new(state == ModelState.Ready ? "loaded" : "hotloadable", task.Task.ToString().ToLowerInvariant(),
            task.State.ToString().ToLowerInvariant(), task.Reason, ModelCapabilities.VisionQualification(definition).ToString().ToLowerInvariant(),
            [.. evidence.Where(e => e.CheckedAt is not null).Select(e => new ModelListProbe(e.Task.ToString().ToLowerInvariant(),
                e.State.ToString().ToLowerInvariant(), e.Reason, e.CheckedAt!.Value))]);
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
        var list = endpoints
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
            .ToList();
        if (!loadedOnly && services.GetService<StableNameRouter>() is { } stableNames)
        {
            // A model served under the same name wins it (StableNameRouter.MatchAsync), so that name is not listed twice.
            list.AddRange((await stableNames.ListAsync(services, resolver, ct))
                .Where(view => !served.Contains(view.Name.Name))
                .Select(view => new ServedModel(
                    view.Name.Name, view.Preview is { } preview ? definitions.GetValueOrDefault(preview.ModelId) : null,
                    view.Preview?.Endpoint?.State ?? ModelState.Stopped, IsNoThinking: false, view)));
        }

        return list;
    }

    /// <summary>
    /// One callable name: a served name, its "-nothink" name (<paramref name="IsNoThinking"/>), or a stable name
    /// (<paramref name="Stable"/>, with the definition and state of the model that stands for it now). The definition is
    /// null when the registry has none.
    /// </summary>
    internal sealed record ServedModel(string Name, ModelDefinition? Definition, ModelState State, bool IsNoThinking, StableNameView? Stable = null);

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
        [property: JsonPropertyName("mirbad"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ModelListQualification? Qualification,
        [property: JsonPropertyName("stable_name"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ModelListStableName? StableName = null,
        [property: JsonPropertyName("voices"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string[]? Voices = null);

    private sealed record ModelListStableName(
        [property: JsonPropertyName("mode")] string Mode,
        [property: JsonPropertyName("models")] IReadOnlyList<string> Models);

    private sealed record ModelListQualification(
        [property: JsonPropertyName("availability")] string Availability,
        [property: JsonPropertyName("task")] string Task,
        [property: JsonPropertyName("task_state")] string TaskState,
        [property: JsonPropertyName("task_reason")] string TaskReason,
        [property: JsonPropertyName("vision_state")] string VisionState,
        [property: JsonPropertyName("probes")] IReadOnlyList<ModelListProbe> Probes);

    private sealed record ModelListProbe(
        [property: JsonPropertyName("task")] string Task,
        [property: JsonPropertyName("state")] string State,
        [property: JsonPropertyName("reason")] string Reason,
        [property: JsonPropertyName("checked_at")] DateTimeOffset CheckedAt);

    private sealed record ModelListCapabilities(
        [property: JsonPropertyName("chat")] bool Chat,
        [property: JsonPropertyName("embeddings")] bool Embeddings,
        [property: JsonPropertyName("tool_calling")] bool ToolCalling,
        [property: JsonPropertyName("vision")] bool Vision,
        [property: JsonPropertyName("reranking"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Reranking,
        [property: JsonPropertyName("transcription"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Transcription = false,
        [property: JsonPropertyName("speech"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Speech = false);
}
