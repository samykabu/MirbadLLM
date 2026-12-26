using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;

namespace MirbadLLM.Web;

/// <summary>
/// Where one served model runs, for the pages that hand a model out or let you try it (Access, Playground): its
/// served name and state as the router sees it, plus the node it is placed on and the runtime that serves it.
/// </summary>
/// <param name="ModelId">The registered model's id.</param>
/// <param name="ServedName">What API clients send as <c>model</c>.</param>
/// <param name="State">The router's view: never Ready unless traffic can reach it.</param>
/// <param name="NodeId">The node it is placed on (an unplaced, pre-fleet model counts as the bootstrap node's).</param>
/// <param name="NodeName">That node's display name, or its id.</param>
/// <param name="Runtime">The runtime serving it; null when the definition is not known here.</param>
/// <param name="MaxModelLen">Context length in tokens (llama.cpp: per-request context), 32,768 when unknown.</param>
/// <param name="AcceptsImages">Tagged Vision or Multimodal, so the Playground offers to attach images.</param>
/// <param name="Thinks">Tagged Reasoning.</param>
/// <param name="StartsOnRequest">A request that names it while it is Stopped or Failed starts it (swap on demand).</param>
/// <param name="Pooling">Embedding (<c>/v1/embeddings</c>) or reranker (<c>/v1/rerank</c>) as <see cref="PoolingDetection"/> reads
/// the definition; None for a chat model and for a model whose definition is not known here.</param>
/// <param name="AlwaysThinks">Its thinking cannot be turned off (<see cref="NoThinking.AlwaysThinks"/>).</param>
public sealed record ModelPlace(
    string ModelId,
    string ServedName,
    ModelState State,
    string NodeId,
    string NodeName,
    RuntimeKind? Runtime,
    int MaxModelLen,
    bool AcceptsImages = false,
    bool Thinks = false,
    bool StartsOnRequest = false, string? DefaultReasoningEffort = null, bool SupportsChat = true,
    PoolingMode Pooling = PoolingMode.None,
    ThinkingOffMode ThinkingOff = ThinkingOffMode.Switch,
    bool AlwaysThinks = false)
{
    /// <summary>Also served as "&lt;served&gt;-nothink" (<see cref="NoThinking"/>).</summary>
    public bool OffersNoThinking => Thinks && !AlwaysThinks;

    /// <summary>"vLLM", "llama.cpp", "MLX", or null when unknown.</summary>
    public string? RuntimeName => Runtime is { } kind ? LlamaCppEditing.RuntimeName(kind) : null;

    /// <summary>"dev-b · llama.cpp" (just the node when the runtime is unknown).</summary>
    public string Where => RuntimeName is { } runtime ? $"{NodeName} · {runtime}" : NodeName;

    public bool IsReady => State == ModelState.Ready;

    /// <summary>
    /// Set for a stable name (<see cref="ModelPlaces.StableAsync"/>): <see cref="ServedName"/> is then the stable name,
    /// everything else describes the model that stands for it now, and this is that model's served name.
    /// </summary>
    public string? AnswersAs { get; init; }
}

public static class ModelPlaces
{
    /// <summary>Default context length when a model's definition is not available.</summary>
    public const int DefaultContext = 32_768;

    /// <summary>
    /// Every served model with its node and runtime, ordered by served name. The model registry and the node registry are
    /// optional (minimal hosts and tests register only the endpoint resolver); without them the node is the bootstrap
    /// node and the runtime is unknown.
    /// </summary>
    public static async Task<List<ModelPlace>> LoadAsync(IServiceProvider services, IModelEndpointResolver resolver, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(resolver);

        var endpoints = await resolver.ListAsync(ct);
        var registry = services.GetService<IModelRegistry>();
        var definitions = registry is null ? [] : await registry.ListAsync(ct);
        var byId = definitions.GroupBy(d => d.Id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        string defaultNode = services.GetService<IOptions<RegistryMigrationOptions>>()?.Value.EffectiveBootstrapNodeId
            ?? RegistryMigrationOptions.DefaultBootstrapNodeId;
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        if (services.GetService<INodeRegistry>() is { } nodes)
        {
            try
            {
                foreach (var node in await nodes.ListAsync(ct))
                {
                    names[node.Id] = string.IsNullOrWhiteSpace(node.DisplayName) ? node.Id : node.DisplayName;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Node names are a nicety: ids still identify the node.
            }
        }

        bool startsAny = services.GetService<IOptions<MirbadLLMOptions>>()?.Value.AutoStartOnRequest == true;
        var qualification = services.GetService<IDeploymentQualification>();
        var places = await Task.WhenAll(endpoints
            .Select(async e =>
            {
                var definition = byId.GetValueOrDefault(e.ModelId);
                string nodeId = definition?.Placement?.NodeId ?? defaultNode;
                int context = definition is null ? DefaultContext : ModelCapabilities.MaxModelLen(definition);
                var evidence = definition is not null && e.State == ModelState.Ready && qualification is not null ? await qualification.ReadAsync(e.ModelId, ct) : [];
                bool chat = definition is null || DeploymentProbeEvidence.Offers(evidence, DeploymentProbeTask.Chat, ModelCapabilities.IsChat(definition));
                bool images = definition is not null && chat && DeploymentProbeEvidence.OffersVision(evidence, ModelCapabilities.Vision(definition));
                bool thinks = definition is not null && NoThinking.Thinks(definition);
                bool starts = startsAny || definition?.StartOnRequest == true;
                return new ModelPlace(e.ModelId, e.ServedName, e.State, nodeId, names.GetValueOrDefault(nodeId, nodeId), definition?.Runtime, context,
                    images, thinks, starts, definition is null || !chat ? null : ModelCapabilities.ConfiguredEffort(definition), chat,
                    definition is null ? PoolingMode.None : PoolingDetection.Detect(definition),
                    definition?.ThinkingOff ?? ThinkingOffMode.Switch,
                    definition is not null && NoThinking.AlwaysThinks(definition));
            }));
        return [.. places.OrderBy(p => p.ServedName, StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>
    /// Each stable name as a place the pages can offer next to the models: the place of the model that stands for it
    /// now (<see cref="MirbadLLM.Router.StableNameView.Preview"/>) under the stable name. A name with no model left is
    /// not offered.
    /// </summary>
    public static async Task<List<ModelPlace>> StableAsync(
        IServiceProvider services, IModelEndpointResolver resolver, IReadOnlyList<ModelPlace> places, CancellationToken ct = default)
    {
        if (services.GetService<MirbadLLM.Router.StableNameRouter>() is not { } router)
        {
            return [];
        }

        return [.. (await router.ListAsync(services, resolver, ct))
            .Select(view => view.Preview is { Endpoint: { } endpoint } && places.FirstOrDefault(p => p.ModelId == endpoint.ModelId) is { } place
                ? place with { ServedName = view.Name.Name, AnswersAs = endpoint.ServedName, StartsOnRequest = view.StartsFirst }
                : null)
            .OfType<ModelPlace>()];
    }

    /// <summary>"Ready", "Starting", "Stopped"… as a short phrase for a model that cannot take a request now.</summary>
    public static string StateWord(ModelState state) => state switch
    {
        ModelState.Ready => "Ready",
        ModelState.Starting => "Starting",
        ModelState.Stopping => "Stopping",
        ModelState.Failed => "Failed",
        _ => "Stopped",
    };
}
