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
        RoleGate.Demand(UserRole.Admin);
        return (await RunProbeAsync(modelId, task, ct).ConfigureAwait(false)).Evidence;
    }

    /// <summary>
    /// One probe. <c>Contacted</c> is true when the deployment returned HTTP response headers,
    /// false when the probe stopped before that: maintenance, another probe on the model, no Ready digest, or an
    /// unsupported task or connection failure. Automatic qualification counts only contacted probes against its retry limit.
    /// </summary>
    internal async Task<(DeploymentProbeEvidence Evidence, bool Contacted)> RunProbeAsync(string modelId, DeploymentProbeTask task, CancellationToken ct = default)
    {
        if (await registry.GetAsync(modelId, ct).ConfigureAwait(false) is null) throw new KeyNotFoundException("Unknown model.");
        if (!Enum.IsDefined(task)) throw new ArgumentOutOfRangeException(nameof(task));
        if (maintenance.ForModel(modelId) is not null) return (new(task, DeploymentProbeState.Unavailable, "The deployment is paused for maintenance."), false);
        lock (_gate)
        {
            if (!_probing.Add(modelId)) return (new(task, DeploymentProbeState.Unavailable, "A task probe is already running for this model."), false);
        }

        bool contacted = false;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            var status = await runtime.GetStatusAsync(modelId, deadline.Token).ConfigureAwait(false);
            var digest = status.State == ModelState.Ready ? await ReadyDigestAsync(modelId, deadline.Token).ConfigureAwait(false) : null;
            if (digest is null) return (new(task, DeploymentProbeState.Unavailable, "Start the deployment and wait for its configuration digest."), false);
            var launched = await launcher.GetLaunchedDefinitionAsync(modelId, deadline.Token).ConfigureAwait(false);
            if (launched is null) return (new(task, DeploymentProbeState.Unavailable, "The running deployment definition is unavailable."), false);
            if (!SupportsProbe(launched, task)) return (new(task, DeploymentProbeState.Unavailable, "The running configuration does not support this probe."), false);
            if (maintenance.ForModel(modelId) is not null) return (new(task, DeploymentProbeState.Unavailable, "The deployment is paused for maintenance."), false);
            var (state, reason, receivedResponse) = await RequestAsync(launched, status, task, deadline.Token).ConfigureAwait(false);
            contacted = receivedResponse;
            ct.ThrowIfCancellationRequested();
            if (maintenance.ForModel(modelId) is not null || !string.Equals(digest, await ReadyDigestAsync(modelId, deadline.Token).ConfigureAwait(false), StringComparison.Ordinal))
                return (new(task, DeploymentProbeState.Unavailable, "The deployment changed during the probe. No result was recorded."), false);

            var build = launched.Container?.ImageDigest ?? launched.Container?.Image ?? launched.LlamaCpp?.ImageDigest ??
                launched.LlamaCpp?.Image ?? launched.LlamaCpp?.ExecutableVersion ?? launched.ImageDigest ?? launched.Image;
            var evidence = new DeploymentProbeEvidence(task, state, reason, time.GetUtcNow(), digest, launched.Runtime, build);
            if (state is DeploymentProbeState.Supported or DeploymentProbeState.Failed)
                await store.SaveDeploymentEvidenceAsync(modelId, evidence, ct).ConfigureAwait(false);
            return (evidence, contacted);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is HttpRequestException or AgentException or AgentUnreachableException or NodeUnavailableException or OperationCanceledException)
        {
            return (new(task, DeploymentProbeState.Unavailable, "The deployment was unreachable or timed out."), contacted);
        }
        finally { lock (_gate) _probing.Remove(modelId); }
    }

    /// <summary>
    /// Whether a live probe of <paramref name="task"/> applies to the deployment. Tags can add a probe but never remove
    /// one: the launch configuration read without its tags is checked too, so a <c>planner</c> tag or conflicting task
    /// tags cannot veto the live check that would settle what the deployment serves.
    /// </summary>
    public static bool SupportsProbe(ModelDefinition model, DeploymentProbeTask task)
    {
        ArgumentNullException.ThrowIfNull(model);
        return SupportsConfiguredProbe(model, task) || (model.Tags is { Count: > 0 } && SupportsConfiguredProbe(model with { Tags = [] }, task));
    }

    private static bool SupportsConfiguredProbe(ModelDefinition model, DeploymentProbeTask task) => task switch
    {
        DeploymentProbeTask.Chat or DeploymentProbeTask.Vision or DeploymentProbeTask.VisionJpeg or DeploymentProbeTask.ToolCalling or DeploymentProbeTask.Coding
            => ModelCapabilities.IsChat(model) || ModelCapabilities.Task(model) is { State: QualificationState.Conflicting, Callable: false },
        DeploymentProbeTask.Embedding or DeploymentProbeTask.Reranking => true,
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

    private async Task<(DeploymentProbeState State, string Reason, bool Contacted)> RequestAsync(ModelDefinition model, ModelStatus status, DeploymentProbeTask task, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        bool contacted = false;
        try
        {
            var endpoint = await targets.ResolveAsync(model.Id, status, timeout.Token).ConfigureAwait(false);
            var client = targets.GetClient(endpoint.BaseUri);
            if (client is null) return (DeploymentProbeState.Unavailable, "The deployment data path is unavailable.", false);
            var (path, body) = ProbeRequest(model.ServedName, task);
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(endpoint.BaseUri, path)) { Content = JsonContent.Create(body) };
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            contacted = true;
            if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.NotFound or HttpStatusCode.UnprocessableEntity or HttpStatusCode.NotImplemented)
                return (DeploymentProbeState.Failed, $"The runtime rejected the task request (HTTP {(int)response.StatusCode}).", true);
            if (!response.IsSuccessStatusCode)
                return (DeploymentProbeState.Unavailable, $"The deployment could not serve the probe (HTTP {(int)response.StatusCode}).", true);
            await response.Content.LoadIntoBufferAsync(256 * 1024, timeout.Token).ConfigureAwait(false);
            var answer = await response.Content.ReadFromJsonAsync<JsonElement>(timeout.Token).ConfigureAwait(false);
            if (answer.ValueKind == JsonValueKind.Object && answer.TryGetProperty("choices", out var choices) &&
                choices.ValueKind == JsonValueKind.Array && choices.GetArrayLength() > 0 && choices[0].ValueKind == JsonValueKind.Object &&
                choices[0].TryGetProperty("finish_reason", out var finish) && finish.ValueKind == JsonValueKind.String && finish.GetString() == "length")
                return (DeploymentProbeState.Unverified, "The runtime reached its output limit before finishing the probe.", true);
            if (task == DeploymentProbeTask.Coding)
            {
                var outcome = CodingOutcome(answer);
                return (outcome.State, outcome.Reason, true);
            }
            return AnswerState(answer, task) switch
            {
                DeploymentProbeState.Supported when task is DeploymentProbeTask.Vision or DeploymentProbeTask.VisionJpeg =>
                    (DeploymentProbeState.Supported, $"The runtime identified the red square in the {(task == DeploymentProbeTask.Vision ? "PNG" : "JPEG")} probe.", true),
                DeploymentProbeState.Supported => (DeploymentProbeState.Supported, "The runtime returned a valid response to the task probe.", true),
                DeploymentProbeState.Unverified => (DeploymentProbeState.Unverified, "The runtime answered, but the response did not establish this capability. Check the deployment and retry.", true),
                _ => (DeploymentProbeState.Failed, "The runtime returned an invalid response for this endpoint.", true),
            };
        }
        catch (JsonException) { return (DeploymentProbeState.Failed, "The runtime returned invalid JSON for the task probe.", contacted); }
        catch (Exception ex) when (ex is HttpRequestException or AgentException or AgentUnreachableException or InvalidOperationException or KeyNotFoundException or OperationCanceledException)
        {
            return (DeploymentProbeState.Unavailable, "The deployment data path was unavailable or timed out.", contacted);
        }
    }

    /// <summary>A solid red 32×32 PNG.</summary>
    internal const string PngImage = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAIAAAD8GO2jAAAAKUlEQVR4nO3NsQ0AAAzCMP5/mj5RNkuZ4zSZtr0DAAAAAAAAAACA/gEHMsP8LofXz44AAAAASUVORK5CYII=";

    /// <summary>A solid red 32×32 baseline JPEG (JFIF, 4:2:0).</summary>
    internal const string JpegImage = "data:image/jpeg;base64,/9j/4AAQSkZJRgABAQAAAQABAAD/2wBDAAMCAgMCAgMDAwMEAwMEBQgFBQQEBQoHBwYIDAoMDAsKCwsNDhIQDQ4RDgsLEBYQERMUFRUVDA8XGBYUGBIUFRT/2wBDAQMEBAUEBQkFBQkUDQsNFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBQUFBT/wAARCAAgACADASIAAhEBAxEB/8QAHwAAAQUBAQEBAQEAAAAAAAAAAAECAwQFBgcICQoL/8QAtRAAAgEDAwIEAwUFBAQAAAF9AQIDAAQRBRIhMUEGE1FhByJxFDKBkaEII0KxwRVS0fAkM2JyggkKFhcYGRolJicoKSo0NTY3ODk6Q0RFRkdISUpTVFVWV1hZWmNkZWZnaGlqc3R1dnd4eXqDhIWGh4iJipKTlJWWl5iZmqKjpKWmp6ipqrKztLW2t7i5usLDxMXGx8jJytLT1NXW19jZ2uHi4+Tl5ufo6erx8vP09fb3+Pn6/8QAHwEAAwEBAQEBAQEBAQAAAAAAAAECAwQFBgcICQoL/8QAtREAAgECBAQDBAcFBAQAAQJ3AAECAxEEBSExBhJBUQdhcRMiMoEIFEKRobHBCSMzUvAVYnLRChYkNOEl8RcYGRomJygpKjU2Nzg5OkNERUZHSElKU1RVVldYWVpjZGVmZ2hpanN0dXZ3eHl6goOEhYaHiImKkpOUlZaXmJmaoqOkpaanqKmqsrO0tba3uLm6wsPExcbHyMnK0tPU1dbX2Nna4uPk5ebn6Onq8vP09fb3+Pn6/9oADAMBAAIRAxEAPwD50ooor8MP9UwooooAKKKKACiiigD/2Q==";

    /// <summary>
    /// The coding microexercise: the model evaluates a fixed function by reading it. The answers below are constants, so
    /// the check compares numbers and never runs anything the model wrote.
    /// </summary>
    internal const string CodingPrompt = """
        Without running any code, evaluate this Python function for three inputs.

        def f(xs):
            return sum(x * x for x in xs if x % 2 == 0)

        Inputs, in order: [1, 2, 3, 4], [5, 7], [-2, 6]
        Reply with only a JSON array of the three results, in order.
        """;

    internal static readonly long[] CodingExpected = [20, 0, 40];

    private static (string Path, object Body) ProbeRequest(string model, DeploymentProbeTask task)
    {
        const string chat = "v1/chat/completions";
        var message = new { role = "user", content = "Reply with the word OK." };
        object VisionBody(string image) => new { model, max_tokens = 64, temperature = 0, messages = new[] { new
        {
            role = "user", content = new object[] { new { type = "text", text = "Name the main color in this image in one English word." }, new { type = "image_url", image_url = new { url = image } } },
        } } };
        return task switch
        {
            DeploymentProbeTask.Embedding => ("v1/embeddings", new { model, input = "A short test sentence." }),
            DeploymentProbeTask.Reranking => ("v1/rerank", new { model, query = "Capital of Canada?", documents = new[] { "Water freezes at zero degrees Celsius.", "Ottawa is the capital of Canada." } }),
            DeploymentProbeTask.Vision => (chat, VisionBody(PngImage)),
            DeploymentProbeTask.VisionJpeg => (chat, VisionBody(JpegImage)),
            DeploymentProbeTask.Coding => (chat, new { model, max_tokens = 256, temperature = 0,
                messages = new[] { new { role = "user", content = CodingPrompt } } }),
            DeploymentProbeTask.ToolCalling => (chat, new { model, max_tokens = 256, temperature = 0, messages = new[] { new { role = "user", content = "Call the test tool." } },
                tools = new[] { new { type = "function", function = new { name = "probe", parameters = new { type = "object", properties = new Dictionary<string, object>() } } } },
                tool_choice = "auto" }),
            _ => (chat, new { model, max_tokens = 64, temperature = 0, messages = new[] { message } }),
        };
    }

    private static DeploymentProbeState AnswerState(JsonElement answer, DeploymentProbeTask task)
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
                ranking.EnumerateArray().All(e => (Finite(Property(e, "score")) || Finite(Property(e, "relevance_score")))));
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
        return Text(content) && (task is not (DeploymentProbeTask.Vision or DeploymentProbeTask.VisionJpeg) ||
            string.Equals(content.GetString()?.Trim(' ', '.', '!', '"', '\'', '\r', '\n'), "red", StringComparison.OrdinalIgnoreCase))
            ? DeploymentProbeState.Supported : DeploymentProbeState.Unverified;
    }

    /// <summary>
    /// Scores the coding microexercise. An answer without a readable array is inconclusive (Unverified, retried); an array
    /// is compared case by case with <see cref="CodingExpected"/>, and any mismatch is a definite Failed for this digest.
    /// </summary>
    internal static (DeploymentProbeState State, string Reason) CodingOutcome(JsonElement answer)
    {
        var message = answer.ValueKind == JsonValueKind.Object && answer.TryGetProperty("choices", out var choices) &&
            choices.ValueKind == JsonValueKind.Array && choices.GetArrayLength() > 0 && choices[0].ValueKind == JsonValueKind.Object &&
            choices[0].TryGetProperty("message", out var m) ? m : default;
        if (message.ValueKind != JsonValueKind.Object) return (DeploymentProbeState.Failed, "The runtime returned an invalid response for this endpoint.");
        string? text = message.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.String ? content.GetString() : null;
        var values = text is null ? null : LastFlatArray(text);
        if (values is null)
            return (DeploymentProbeState.Unverified, "The coding exercise answer had no JSON array of results. Check the deployment and retry.");
        if (values.Length != CodingExpected.Length)
            return (DeploymentProbeState.Failed, $"The coding exercise expected {CodingExpected.Length} results and received {values.Length}.");
        var cases = CodingExpected.Select((expected, i) => values[i] == expected
            ? $"case {i + 1} passed"
            : $"case {i + 1} expected {expected}, got {(values[i] is { } v ? v.ToString(System.Globalization.CultureInfo.InvariantCulture) : "a non-integer")}").ToArray();
        int passed = CodingExpected.Where((expected, i) => values[i] == expected).Count();
        return passed == CodingExpected.Length
            ? (DeploymentProbeState.Supported, $"All {passed} coding cases matched: {string.Join("; ", cases)}.")
            : (DeploymentProbeState.Failed, $"{passed} of {CodingExpected.Length} coding cases matched: {string.Join("; ", cases)}.");
    }

    // Only score a final answer. An input list quoted in an explanation is not the result of the exercise.
    private static long?[]? LastFlatArray(string text)
    {
        text = text.TrimEnd();
        if (text.EndsWith("```", StringComparison.Ordinal)) text = text[..^3].TrimEnd();
        if (!text.EndsWith(']')) return null;
        int start = text.LastIndexOf('[');
        if (start < 0) return null;
        try
        {
            using var parsed = JsonDocument.Parse(text[start..]);
            return [.. parsed.RootElement.EnumerateArray().Select(e => e.ValueKind == JsonValueKind.Number && e.TryGetInt64(out long n) ? n : (long?)null)];
        }
        catch (JsonException) { return null; }
    }
}

public sealed partial class BenchmarkStore
{
    internal Task<IReadOnlyList<DeploymentProbeEvidence>> ReadDeploymentEvidenceAsync(string modelId, CancellationToken ct) =>
        ReadAllAsync<DeploymentProbeEvidence>(Path.Combine(_root, "capability-probes", Safe(modelId)), ct);

    internal Task SaveDeploymentEvidenceAsync(string modelId, DeploymentProbeEvidence evidence, CancellationToken ct) =>
        WriteAsync(Path.Combine(_root, "capability-probes", Safe(modelId)), evidence.Task.ToString(), evidence, ct);
}
