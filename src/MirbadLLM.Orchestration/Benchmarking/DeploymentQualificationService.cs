using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;

namespace MirbadLLM.Orchestration.Benchmarking;

public sealed class DeploymentQualificationService(
    IModelRegistry registry, IModelRuntime runtime, IModelLauncher launcher, IBenchmarkTargetResolver targets,
    BenchmarkStore store, IMaintenanceMode maintenance, TimeProvider time) : IDeploymentQualification
{
    private readonly Lock _gate = new();
    private readonly HashSet<string> _probing = new(StringComparer.Ordinal);
    private static readonly DeploymentProbeTask[] Tasks = Enum.GetValues<DeploymentProbeTask>();

    public async Task<IReadOnlyList<DeploymentProbeEvidence>> ReadAsync(string modelId, CancellationToken ct = default)
    {
        var prior = await store.ReadDeploymentEvidenceAsync(modelId, ct).ConfigureAwait(false);
        string? digest = prior.Count == 0 ? null : await ReadyDigestAsync(modelId, ct).ConfigureAwait(false);
        return EvidenceForDigest(prior, digest);
    }

    public async Task<IReadOnlyList<DeploymentProbeEvidence>> ReadForConfigurationAsync(ModelDefinition model, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(model);
        var prior = await store.ReadDeploymentEvidenceAsync(model.Id, ct).ConfigureAwait(false);
        if (prior.Count == 0) return EvidenceForDigest(prior, null);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(3));
        string? digest;
        try { digest = await launcher.ComputeConfigHashAsync(model, timeout.Token).ConfigureAwait(false); }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is HttpRequestException or AgentException or AgentUnreachableException or InvalidOperationException or KeyNotFoundException or OperationCanceledException)
        {
            digest = null;
        }
        return EvidenceForDigest(prior, digest);
    }

    private static IReadOnlyList<DeploymentProbeEvidence> EvidenceForDigest(IReadOnlyList<DeploymentProbeEvidence> prior, string? digest)
    {
        return [.. Tasks.Select(task =>
        {
            var evidence = prior.FirstOrDefault(e => e.Task == task);
            if (evidence is null) return new DeploymentProbeEvidence(task, DeploymentProbeState.Unverified, "No task probe was recorded.");
            if (digest is null) return evidence with
            {
                State = DeploymentProbeState.Unavailable, Reason = "The running deployment or its digest is unavailable.", LastKnownState = evidence.State,
            };
            return evidence.ConfigurationDigest == digest ? evidence : evidence with
            {
                State = DeploymentProbeState.Unverified, Reason = "The prior probe applies to a different configuration digest.", LastKnownState = evidence.State,
            };
        })];
    }

    public async Task<DeploymentProbeEvidence> ProbeAsync(string modelId, DeploymentProbeTask task, CancellationToken ct = default)
    {
        var model = await registry.GetAsync(modelId, ct).ConfigureAwait(false) ?? throw new KeyNotFoundException("Unknown model.");
        if (!Enum.IsDefined(task)) throw new ArgumentOutOfRangeException(nameof(task));
        if (!SupportsProbe(model, task)) return new(task, DeploymentProbeState.Unavailable, "The configured deployment task does not support this probe.");
        if (maintenance.ForModel(modelId) is not null) return new(task, DeploymentProbeState.Unavailable, "The deployment is paused for maintenance.");
        lock (_gate)
        {
            if (!_probing.Add(modelId)) return new(task, DeploymentProbeState.Unavailable, "A task probe is already running for this model.");
        }

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            var status = await runtime.GetStatusAsync(modelId, deadline.Token).ConfigureAwait(false);
            var digest = status.State == ModelState.Ready ? await ReadyDigestAsync(modelId, deadline.Token).ConfigureAwait(false) : null;
            if (digest is null) return new(task, DeploymentProbeState.Unavailable, "Start the deployment and wait for its configuration digest.");
            var launched = await launcher.GetLaunchedDefinitionAsync(modelId, deadline.Token).ConfigureAwait(false) ?? model;
            if (!SupportsProbe(launched, task)) return new(task, DeploymentProbeState.Unavailable, "The running configuration does not support this probe.");
            if (maintenance.ForModel(modelId) is not null) return new(task, DeploymentProbeState.Unavailable, "The deployment is paused for maintenance.");
            var (state, reason) = await RequestAsync(launched, status, task, deadline.Token).ConfigureAwait(false);
            if (maintenance.ForModel(modelId) is not null || !string.Equals(digest, await ReadyDigestAsync(modelId, deadline.Token).ConfigureAwait(false), StringComparison.Ordinal))
                return new(task, DeploymentProbeState.Unavailable, "The deployment changed during the probe. No result was recorded.");

            var build = launched.Container?.ImageDigest ?? launched.Container?.Image ?? launched.LlamaCpp?.ImageDigest ??
                launched.LlamaCpp?.Image ?? launched.LlamaCpp?.ExecutableVersion ?? launched.ImageDigest ?? launched.Image;
            var evidence = new DeploymentProbeEvidence(task, state, reason, time.GetUtcNow(), digest, launched.Runtime, build);
            if (state is DeploymentProbeState.Supported or DeploymentProbeState.Failed)
                await store.SaveDeploymentEvidenceAsync(modelId, evidence, ct).ConfigureAwait(false);
            return evidence;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is HttpRequestException or AgentException or AgentUnreachableException or NodeUnavailableException or OperationCanceledException)
        {
            return new(task, DeploymentProbeState.Unavailable, "The deployment was unreachable or timed out.");
        }
        finally { lock (_gate) _probing.Remove(modelId); }
    }

    public static bool SupportsProbe(ModelDefinition model, DeploymentProbeTask task) => task switch
    {
        DeploymentProbeTask.Chat or DeploymentProbeTask.Vision or DeploymentProbeTask.ToolCalling => ModelCapabilities.IsChat(model),
        DeploymentProbeTask.Embedding => PoolingDetection.Detect(model) == PoolingMode.Embedding,
        DeploymentProbeTask.Reranking => ModelCapabilities.RerankEndpoint(model),
        _ => false,
    };

    private async Task<string?> ReadyDigestAsync(string modelId, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(3));
        try
        {
            return (await runtime.GetStatusAsync(modelId, timeout.Token).ConfigureAwait(false)).State == ModelState.Ready
                ? await launcher.GetLaunchedConfigHashAsync(modelId, timeout.Token).ConfigureAwait(false) : null;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is HttpRequestException or AgentException or AgentUnreachableException or InvalidOperationException or KeyNotFoundException or OperationCanceledException)
        {
            return null;
        }
    }

    private async Task<(DeploymentProbeState State, string Reason)> RequestAsync(ModelDefinition model, ModelStatus status, DeploymentProbeTask task, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            var endpoint = await targets.ResolveAsync(model.Id, status, timeout.Token).ConfigureAwait(false);
            var client = targets.GetClient(endpoint.BaseUri);
            if (client is null) return (DeploymentProbeState.Unavailable, "The deployment data path is unavailable.");
            var (path, body) = ProbeRequest(model.ServedName, task);
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(endpoint.BaseUri, path)) { Content = JsonContent.Create(body) };
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.NotFound or HttpStatusCode.UnprocessableEntity or HttpStatusCode.NotImplemented)
                return (DeploymentProbeState.Failed, $"The runtime rejected the task request (HTTP {(int)response.StatusCode}).");
            if (!response.IsSuccessStatusCode)
                return (DeploymentProbeState.Unavailable, $"The deployment could not serve the probe (HTTP {(int)response.StatusCode}).");
            await response.Content.LoadIntoBufferAsync(256 * 1024, timeout.Token).ConfigureAwait(false);
            var answer = await response.Content.ReadFromJsonAsync<JsonElement>(timeout.Token).ConfigureAwait(false);
            return AnswerState(answer, task, model.Runtime) switch
            {
                DeploymentProbeState.Supported => (DeploymentProbeState.Supported, "The runtime returned a valid response to the task probe."),
                DeploymentProbeState.Unverified => (DeploymentProbeState.Unverified, "The runtime answered, but the response did not establish this capability. Check the deployment and retry."),
                _ => (DeploymentProbeState.Failed, "The runtime returned an invalid response for this endpoint."),
            };
        }
        catch (JsonException) { return (DeploymentProbeState.Failed, "The runtime returned invalid JSON for the task probe."); }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is HttpRequestException or AgentException or AgentUnreachableException or InvalidOperationException or KeyNotFoundException or OperationCanceledException)
        {
            return (DeploymentProbeState.Unavailable, "The deployment data path was unavailable or timed out.");
        }
    }

    private static (string Path, object Body) ProbeRequest(string model, DeploymentProbeTask task)
    {
        const string chat = "v1/chat/completions";
        const string image = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAIAAAD8GO2jAAAAKUlEQVR4nO3NsQ0AAAzCMP5/mj5RNkuZ4zSZtr0DAAAAAAAAAACA/gEHMsP8LofXz44AAAAASUVORK5CYII=";
        var message = new { role = "user", content = "Reply with the word OK." };
        var template = new { enable_thinking = false };
        return task switch
        {
            DeploymentProbeTask.Embedding => ("v1/embeddings", new { model, input = "A short test sentence." }),
            DeploymentProbeTask.Reranking => ("v1/rerank", new { model, query = "Capital of Canada?", documents = new[] { "Water freezes at zero degrees Celsius.", "Ottawa is the capital of Canada." } }),
            DeploymentProbeTask.Vision => (chat, new { model, max_tokens = 64, temperature = 0, chat_template_kwargs = template, messages = new[] { new
            {
                role = "user", content = new object[] { new { type = "text", text = "Name the main color in this image in one English word." }, new { type = "image_url", image_url = new { url = image } } },
            } } }),
            DeploymentProbeTask.ToolCalling => (chat, new { model, max_tokens = 64, temperature = 0, chat_template_kwargs = template, messages = new[] { new { role = "user", content = "Call the test tool." } },
                tools = new[] { new { type = "function", function = new { name = "probe", parameters = new { type = "object", properties = new Dictionary<string, object>() } } } },
                tool_choice = "auto" }),
            _ => (chat, new { model, max_tokens = 64, temperature = 0, chat_template_kwargs = template, messages = new[] { message } }),
        };
    }

    private static DeploymentProbeState AnswerState(JsonElement answer, DeploymentProbeTask task, RuntimeKind runtimeKind)
    {
        static JsonElement Property(JsonElement e, string property) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(property, out var value) ? value : default;
        static JsonElement First(JsonElement e) => e.ValueKind == JsonValueKind.Array && e.GetArrayLength() > 0 ? e[0] : default;
        static bool Finite(JsonElement e) => e.ValueKind == JsonValueKind.Number && e.TryGetDouble(out double n) && double.IsFinite(n);
        static bool Text(JsonElement e) => e.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(e.GetString());
        static DeploymentProbeState Shape(bool valid) => valid ? DeploymentProbeState.Supported : DeploymentProbeState.Failed;
        if (task == DeploymentProbeTask.Embedding)
        {
            var vector = Property(First(Property(answer, "data")), "embedding");
            return Shape(vector.ValueKind == JsonValueKind.Array && vector.GetArrayLength() > 0 && vector.EnumerateArray().All(Finite));
        }
        if (task == DeploymentProbeTask.Reranking)
        {
            var ranking = answer.ValueKind == JsonValueKind.Array ? answer : Property(answer, "results");
            return Shape(ranking.ValueKind == JsonValueKind.Array && ranking.GetArrayLength() == 2 &&
                ranking.EnumerateArray().Select(e => Property(e, "index")).All(e => e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out int i) && i is 0 or 1) &&
                ranking[0].GetProperty("index").GetInt32() != ranking[1].GetProperty("index").GetInt32() &&
                ranking.EnumerateArray().All(e => Finite(Property(e, runtimeKind == RuntimeKind.Sglang ? "score" : "relevance_score"))));
        }
        var message = Property(First(Property(answer, "choices")), "message");
        if (message.ValueKind != JsonValueKind.Object) return DeploymentProbeState.Failed;
        if (task == DeploymentProbeTask.ToolCalling)
        {
            var function = Property(First(Property(message, "tool_calls")), "function");
            var name = Property(function, "name");
            return Text(name) && name.GetString() == "probe" ? DeploymentProbeState.Supported : DeploymentProbeState.Unverified;
        }
        var content = Property(message, "content");
        return Text(content) && (task != DeploymentProbeTask.Vision ||
            string.Equals(content.GetString()?.Trim(' ', '.', '!', '"', '\'', '\r', '\n'), "red", StringComparison.OrdinalIgnoreCase))
            ? DeploymentProbeState.Supported : DeploymentProbeState.Unverified;
    }
}

public sealed partial class BenchmarkStore
{
    internal Task<IReadOnlyList<DeploymentProbeEvidence>> ReadDeploymentEvidenceAsync(string modelId, CancellationToken ct) =>
        ReadAllAsync<DeploymentProbeEvidence>(Path.Combine(_root, "capability-probes", Safe(modelId)), ct);

    internal Task SaveDeploymentEvidenceAsync(string modelId, DeploymentProbeEvidence evidence, CancellationToken ct) =>
        WriteAsync(Path.Combine(_root, "capability-probes", Safe(modelId)), evidence.Task.ToString(), evidence, ct);
}
