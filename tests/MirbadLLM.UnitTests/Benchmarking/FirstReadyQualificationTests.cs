using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.UnitTests.Benchmarking.Fakes;
using MirbadLLM.UnitTests.Router;
using MirbadLLM.UnitTests.Router.Fakes;
using FakeHttpMessageHandler = MirbadLLM.UnitTests.Orchestration.Fakes.FakeHttpMessageHandler;
using FakeModelRegistry = MirbadLLM.UnitTests.Orchestration.Fakes.FakeModelRegistry;

namespace MirbadLLM.UnitTests.Benchmarking;

/// <summary>
/// Automatic first-Ready qualification (<see cref="FirstReadyQualifier"/>): existing Ready deployments, per-digest
/// evidence, maintenance avoidance, bounded retries of inconclusive results, tags that cannot veto a live check,
/// separate PNG and JPEG evidence, the coding microexercise, and the discovery clients that read the results.
/// </summary>
public sealed class FirstReadyQualificationTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    private static readonly ModelDefinition VisionChat = new()
    {
        Id = "vision-chat", ServedName = "vision-chat", ModelPath = "vision-chat", ToolCallParser = "hermes",
        Tags = [ModelTags.Chat, ModelTags.Vision],
    };

    private static readonly ModelDefinition Embedder = new()
    {
        Id = "embedder", ServedName = "embedder", ModelPath = "embedder", Runtime = RuntimeKind.LlamaCpp,
        LlamaCpp = new LlamaCppSettings { ModelFile = "e.gguf", ContextSize = 8192, Embedding = true },
    };

    private readonly DirectoryInfo _data = Directory.CreateTempSubdirectory("mirbad-first-ready-");
    private readonly FakeHttpMessageHandler _handler = new();
    private readonly HttpClient _http;
    private readonly ManualTime _time = new(Start);
    private readonly FakeCluster _cluster = new();
    private readonly MaintenanceModeService _maintenance = new();
    private FakeModelRegistry _registry = new();
    private DeploymentQualificationService? _probes;
    private FirstReadyQualifier? _qualifier;

    /// <summary>Answers for the chat-family probes; each returns the message content, or null for an HTTP 400.</summary>
    private Func<string, string?> _pngAnswer = _ => "Red.";
    private Func<string, string?> _jpegAnswer = _ => "Red.";
    private Func<string, string?> _codingAnswer = _ => "[20, 0, 40]";
    private Func<HttpRequestMessage, HttpResponseMessage>? _override;

    public FirstReadyQualificationTests()
    {
        _http = new HttpClient(_handler, disposeHandler: false);
        _handler.Handler = Respond;
    }

    public void Dispose()
    {
        _http.Dispose();
        _handler.Dispose();
        _data.Delete(recursive: true);
    }

    private (DeploymentQualificationService Probes, FirstReadyQualifier Qualifier) Compose(params ModelDefinition[] models)
    {
        _registry = new FakeModelRegistry();
        foreach (var model in models)
        {
            _registry.Add(model);
            _cluster.Running(model);
        }

        var store = new BenchmarkStore(Options.Create(new MirbadLLMOptions { DataPath = _data.FullName }));
        _probes = new DeploymentQualificationService(_registry, _cluster, _cluster, new Targets(_http), store, _maintenance, _time);
        _qualifier = new FirstReadyQualifier(_registry, _cluster, _cluster, _probes,
            new DeploymentQualificationOptions { MaxAttempts = 3, RetryDelay = TimeSpan.FromMinutes(1) },
            NullLogger<FirstReadyQualifier>.Instance, _time, _maintenance);
        return (_probes, _qualifier);
    }

    private HttpResponseMessage Respond(HttpRequestMessage request)
    {
        if (_override is not null && request.RequestUri!.AbsolutePath == "/v1/embeddings") return _override(request);
        string body = _handler.RequestBodies[^1];
        using var json = JsonDocument.Parse(body);
        string model = json.RootElement.GetProperty("model").GetString()!;
        if (request.RequestUri!.AbsolutePath == "/v1/embeddings")
            return model == Embedder.ServedName ? Json("""{"data":[{"embedding":[0.1,0.2]}]}""") : new HttpResponseMessage(HttpStatusCode.NotFound);
        if (request.RequestUri.AbsolutePath == "/v1/rerank")
            return model == "actual-ranker" ? Json("""{"results":[{"index":1,"score":0.9},{"index":0,"score":0.1}]}""") : new HttpResponseMessage(HttpStatusCode.NotFound);
        if (json.RootElement.TryGetProperty("tools", out _))
            return Json("""{"choices":[{"message":{"tool_calls":[{"type":"function","function":{"name":"probe","arguments":"{}"}}]}}]}""");
        string? content = body.Contains("data:image/png", StringComparison.Ordinal) ? _pngAnswer(model)
            : body.Contains("data:image/jpeg", StringComparison.Ordinal) ? _jpegAnswer(model)
            : body.Contains("Without running any code", StringComparison.Ordinal) ? _codingAnswer(model)
            : "OK";
        return content is null ? new HttpResponseMessage(HttpStatusCode.BadRequest) : Json(JsonSerializer.Serialize(new { choices = new[] { new { message = new { content } } } }));
    }

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static DeploymentProbeEvidence Of(IReadOnlyList<DeploymentProbeEvidence> evidence, DeploymentProbeTask task) => evidence.Single(e => e.Task == task);

    [Fact]
    public async Task ExistingReadyDeploymentIsQualifiedOnTheFirstPassWithoutAClick()
    {
        var ct = TestContext.Current.CancellationToken;
        var (probes, qualifier) = Compose(VisionChat);

        await qualifier.SweepAsync(ct);

        var evidence = await probes.ReadAsync(VisionChat.Id, ct);
        foreach (var task in new[] { DeploymentProbeTask.Chat, DeploymentProbeTask.ToolCalling, DeploymentProbeTask.Vision, DeploymentProbeTask.VisionJpeg, DeploymentProbeTask.Coding })
        {
            var e = Of(evidence, task);
            Assert.Equal(DeploymentProbeState.Supported, e.State);
            Assert.Equal(FakeCluster.Hash(VisionChat), e.ConfigurationDigest);
            Assert.Equal(Start, e.CheckedAt);
        }

        Assert.Equal(DeploymentProbeState.Failed, Of(evidence, DeploymentProbeTask.Embedding).State);
        Assert.Equal(DeploymentProbeState.Failed, Of(evidence, DeploymentProbeTask.Reranking).State);
        Assert.Equal(7, _handler.Requests.Count);
        Assert.All(qualifier.StatusFor(VisionChat.Id), s => Assert.Equal(1, s.Attempts));

        await qualifier.SweepAsync(ct);
        _time.Advance(TimeSpan.FromHours(1));
        await qualifier.SweepAsync(ct);
        Assert.Equal(7, _handler.Requests.Count);
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public async Task PngAndJpegAreProbedSeparatelyAndEitherFailureWithdrawsVision(bool pngAccepted, bool jpegAccepted, bool offered)
    {
        var ct = TestContext.Current.CancellationToken;
        _pngAnswer = _ => pngAccepted ? "Red" : null;
        _jpegAnswer = _ => jpegAccepted ? "red." : null;
        var (probes, qualifier) = Compose(VisionChat);

        await qualifier.SweepAsync(ct);

        var evidence = await probes.ReadAsync(VisionChat.Id, ct);
        var png = Of(evidence, DeploymentProbeTask.Vision);
        var jpeg = Of(evidence, DeploymentProbeTask.VisionJpeg);
        Assert.Equal(pngAccepted ? DeploymentProbeState.Supported : DeploymentProbeState.Failed, png.State);
        Assert.Equal(jpegAccepted ? DeploymentProbeState.Supported : DeploymentProbeState.Failed, jpeg.State);
        Assert.Equal(offered, DeploymentProbeEvidence.OffersVision(evidence, configured: true));
        if (!offered) Assert.Equal(jpegAccepted ? DeploymentProbeTask.Vision : DeploymentProbeTask.VisionJpeg, DeploymentProbeEvidence.FailedVision(evidence)!.Task);

        var images = _handler.RequestBodies.Select(ImageOf).OfType<byte[]>().ToArray();
        Assert.Equal(2, images.Length);
        var pngBytes = Assert.Single(images, b => b.AsSpan().StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }));
        var jpegBytes = Assert.Single(images, b => b.AsSpan().StartsWith(new byte[] { 0xFF, 0xD8, 0xFF }));
        Assert.True(jpegBytes.AsSpan().EndsWith(new byte[] { 0xFF, 0xD9 }));
        Assert.NotEqual(pngBytes, jpegBytes);
    }

    private static byte[]? ImageOf(string body)
    {
        using var json = JsonDocument.Parse(body);
        if (!json.RootElement.TryGetProperty("messages", out var messages) || messages[0].GetProperty("content").ValueKind != JsonValueKind.Array) return null;
        string url = messages[0].GetProperty("content")[1].GetProperty("image_url").GetProperty("url").GetString()!;
        return Convert.FromBase64String(url[(url.IndexOf(',', StringComparison.Ordinal) + 1)..]);
    }

    [Fact]
    public void CodingExerciseAnswersAreTheFunctionsOwnResults()
    {
        // The service compares with constants; this recomputes them from the function the prompt shows.
        static long F(long[] xs) => xs.Where(x => x % 2 == 0).Sum(x => x * x);
        Assert.Equal([F([1, 2, 3, 4]), F([5, 7]), F([-2, 6])], DeploymentQualificationService.CodingExpected);
        Assert.Contains("def f(xs):", DeploymentQualificationService.CodingPrompt, StringComparison.Ordinal);
        Assert.Contains("[1, 2, 3, 4], [5, 7], [-2, 6]", DeploymentQualificationService.CodingPrompt, StringComparison.Ordinal);
        Assert.Contains("Without running any code", DeploymentQualificationService.CodingPrompt, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("[20, 0, 40]", DeploymentProbeState.Supported, "All 3 coding cases matched")]
    [InlineData("f([1, 2, 3, 4]) = 20, f([5, 7]) = 0, f([-2, 6]) = 40\n\n```json\n[20, 0, 40]\n```", DeploymentProbeState.Supported, "case 3 passed")]
    [InlineData("[20, 1, 40]", DeploymentProbeState.Failed, "2 of 3 coding cases matched: case 1 passed; case 2 expected 0, got 1; case 3 passed")]
    [InlineData("[56, 0, 40]", DeploymentProbeState.Failed, "case 1 expected 20, got 56")]
    [InlineData("[20, \"zero\", 40]", DeploymentProbeState.Failed, "case 2 expected 0, got a non-integer")]
    [InlineData("[20, 0]", DeploymentProbeState.Failed, "expected 3 results and received 2")]
    [InlineData("I would need to run the code.", DeploymentProbeState.Unverified, "no JSON array")]
    public void CodingExerciseScoresThreeDeterministicCasesWithoutRunningAnything(string content, DeploymentProbeState state, string reason)
    {
        using var answer = JsonDocument.Parse(JsonSerializer.Serialize(new { choices = new[] { new { message = new { content } } } }));
        var outcome = DeploymentQualificationService.CodingOutcome(answer.RootElement);
        Assert.Equal(state, outcome.State);
        Assert.Contains(reason, outcome.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CodingProbeIsDeterministicAndAWrongAnswerIsAStoredFailure()
    {
        var ct = TestContext.Current.CancellationToken;
        _codingAnswer = _ => "[20, 0, 36]";
        var (probes, qualifier) = Compose(VisionChat);

        await qualifier.SweepAsync(ct);

        var coding = Of(await probes.ReadAsync(VisionChat.Id, ct), DeploymentProbeTask.Coding);
        Assert.Equal(DeploymentProbeState.Failed, coding.State);
        Assert.Contains("case 3 expected 40, got 36", coding.Reason, StringComparison.Ordinal);
        using var request = JsonDocument.Parse(_handler.RequestBodies.Single(b => b.Contains("Without running any code", StringComparison.Ordinal)));
        Assert.Equal(0, request.RootElement.GetProperty("temperature").GetInt32());
        Assert.Equal(DeploymentQualificationService.CodingPrompt, request.RootElement.GetProperty("messages")[0].GetProperty("content").GetString());
        Assert.False(request.RootElement.TryGetProperty("tools", out _));
        // A coding failure is evidence for the detail page, not a reason to stop serving chat.
        Assert.Null(DeploymentProbeEvidence.BlockingReason(VisionChat, await probes.ReadAsync(VisionChat.Id, ct)));
    }

    [Fact]
    public async Task ANewDigestIsQualifiedAgainAndTheSameDigestIsNot()
    {
        var ct = TestContext.Current.CancellationToken;
        var (probes, qualifier) = Compose(VisionChat);
        await qualifier.SweepAsync(ct);
        Assert.Equal(7, _handler.Requests.Count);

        // Restart on the same configuration: stored evidence still applies.
        await _cluster.StopAsync(VisionChat.Id, ct);
        await qualifier.SweepAsync(ct);
        Assert.Empty(qualifier.StatusFor(VisionChat.Id));
        _cluster.Running(VisionChat);
        await qualifier.SweepAsync(ct);
        Assert.Equal(7, _handler.Requests.Count);

        // A new configuration has no evidence until it is probed, then it has its own.
        var changed = VisionChat with { MaxModelLen = 4096 };
        _cluster.Running(changed);
        _jpegAnswer = _ => null;
        Assert.All((await probes.ReadAsync(VisionChat.Id, ct)).Where(e => e.CheckedAt is not null),
            e => Assert.Equal(DeploymentProbeState.Unverified, e.State));
        await qualifier.SweepAsync(ct);
        Assert.Equal(14, _handler.Requests.Count);
        var evidence = await probes.ReadAsync(VisionChat.Id, ct);
        Assert.Equal(FakeCluster.Hash(changed), Of(evidence, DeploymentProbeTask.Chat).ConfigurationDigest);
        Assert.Equal(DeploymentProbeState.Failed, Of(evidence, DeploymentProbeTask.VisionJpeg).State);
        Assert.All(qualifier.StatusFor(VisionChat.Id), s => Assert.Equal(FakeCluster.Hash(changed), s.ConfigurationDigest));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("node-a")]
    public async Task MaintenanceWindowsHoldProbesWithoutUsingAttempts(string? windowNode)
    {
        var ct = TestContext.Current.CancellationToken;
        var placed = VisionChat with { Placement = new ModelPlacement("node-a") };
        var (probes, qualifier) = Compose(placed);
        // A global window, or a benchmark of another model on the same node.
        _maintenance.Enter(new MaintenanceState("job-1", "benchmark", "other-model", Start, Start.AddHours(1), NodeId: windowNode));

        await qualifier.SweepAsync(ct);
        _time.Advance(TimeSpan.FromHours(1));
        await qualifier.SweepAsync(ct);
        Assert.Empty(_handler.Requests);

        _maintenance.Exit("job-1");
        await qualifier.SweepAsync(ct);
        Assert.Equal(7, _handler.Requests.Count);
        Assert.All(qualifier.StatusFor(placed.Id), s => Assert.Equal(1, s.Attempts));
        Assert.Equal(DeploymentProbeState.Supported, Of(await probes.ReadAsync(placed.Id, ct), DeploymentProbeTask.Chat).State);
    }

    [Fact]
    public async Task AWindowOnAnotherNodeDoesNotHoldTheProbe()
    {
        var ct = TestContext.Current.CancellationToken;
        var placed = VisionChat with { Placement = new ModelPlacement("node-a") };
        var (_, qualifier) = Compose(placed);
        _maintenance.Enter(new MaintenanceState("job-2", "benchmark", "other-model", Start, Start.AddHours(1), NodeId: "node-b"));

        await qualifier.SweepAsync(ct);
        Assert.Equal(7, _handler.Requests.Count);
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.RequestTimeout)]
    public async Task UnavailableResultsAreRetriedWithBackoffAndStopAtTheLimit(HttpStatusCode status)
    {
        var ct = TestContext.Current.CancellationToken;
        _override = _ => new HttpResponseMessage(status);
        var (probes, qualifier) = Compose(Embedder);

        int EmbeddingRequests() => _handler.Requests.Count(r => r.RequestUri!.AbsolutePath == "/v1/embeddings");
        await qualifier.SweepAsync(ct);
        Assert.Equal(1, EmbeddingRequests());
        var first = qualifier.StatusFor(Embedder.Id).Single(s => s.Task == DeploymentProbeTask.Embedding);
        Assert.Equal(DeploymentProbeTask.Embedding, first.Task);
        Assert.Equal(DeploymentProbeState.Unavailable, first.LastResult!.State);
        Assert.Equal(Start.AddMinutes(1), first.NextAttemptAt);

        await qualifier.SweepAsync(ct);
        Assert.Equal(1, EmbeddingRequests());
        _time.Advance(TimeSpan.FromMinutes(1));
        await qualifier.SweepAsync(ct);
        Assert.Equal(2, EmbeddingRequests());
        _time.Advance(TimeSpan.FromMinutes(1));
        await qualifier.SweepAsync(ct);
        Assert.Equal(2, EmbeddingRequests());
        _time.Advance(TimeSpan.FromMinutes(1));
        await qualifier.SweepAsync(ct);
        Assert.Equal(3, EmbeddingRequests());

        _time.Advance(TimeSpan.FromDays(1));
        await qualifier.SweepAsync(ct);
        Assert.Equal(3, EmbeddingRequests());
        var final = qualifier.StatusFor(Embedder.Id).Single(s => s.Task == DeploymentProbeTask.Embedding);
        Assert.True(final.Settled);
        Assert.Equal(3, final.Attempts);
        Assert.Null(final.NextAttemptAt);
        Assert.Null((await probes.ReadAsync(Embedder.Id, ct)).Single(e => e.Task == DeploymentProbeTask.Embedding).CheckedAt);
    }

    [Fact]
    public async Task ConnectionFailuresBackOffToThirtyMinutesWithoutUsingVerdictAttempts()
    {
        var ct = TestContext.Current.CancellationToken;
        _override = _ => throw new HttpRequestException("connection refused");
        var (_, qualifier) = Compose(Embedder);
        AutomaticProbeStatus EmbeddingStatus() => qualifier.StatusFor(Embedder.Id).Single(s => s.Task == DeploymentProbeTask.Embedding);
        foreach (int minutes in new[] { 1, 2, 4, 8, 16, 30, 30 })
        {
            await qualifier.SweepAsync(ct);
            var status = EmbeddingStatus();
            Assert.Equal(0, status.Attempts);
            Assert.False(status.Settled);
            Assert.Equal(_time.GetUtcNow().AddMinutes(minutes), status.NextAttemptAt);
            int requests = _handler.Requests.Count;
            _time.Advance(TimeSpan.FromMinutes(minutes) - TimeSpan.FromSeconds(1));
            await qualifier.SweepAsync(ct);
            Assert.Equal(requests, _handler.Requests.Count);
            _time.Advance(TimeSpan.FromSeconds(1));
        }

        // A received response starts a fresh connection-failure sequence.
        _override = _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        await qualifier.SweepAsync(ct);
        Assert.Equal(1, EmbeddingStatus().Attempts);
        _time.Advance(TimeSpan.FromMinutes(1));
        _override = _ => throw new HttpRequestException("connection refused");
        await qualifier.SweepAsync(ct);
        Assert.Equal(1, EmbeddingStatus().Attempts);
        Assert.Equal(_time.GetUtcNow().AddMinutes(1), EmbeddingStatus().NextAttemptAt);

        _cluster.Running(Embedder with { MaxModelLen = 4096 });
        await qualifier.SweepAsync(ct);
        Assert.Equal(0, EmbeddingStatus().Attempts);
        Assert.Equal(_time.GetUtcNow().AddMinutes(1), EmbeddingStatus().NextAttemptAt);
    }

    [Fact]
    public async Task UnverifiedResultsAreRetriedAndSettleOnAConclusiveAnswer()
    {
        var ct = TestContext.Current.CancellationToken;
        _pngAnswer = _ => "It is a colourful square.";
        var (probes, qualifier) = Compose(VisionChat);

        await qualifier.SweepAsync(ct);
        var png = qualifier.StatusFor(VisionChat.Id).Single(s => s.Task == DeploymentProbeTask.Vision);
        Assert.Equal(DeploymentProbeState.Unverified, png.LastResult!.State);
        Assert.False(png.Settled);
        Assert.Equal(DeploymentProbeState.Unverified, Of(await probes.ReadAsync(VisionChat.Id, ct), DeploymentProbeTask.Vision).State);

        _pngAnswer = _ => "Red";
        _time.Advance(TimeSpan.FromMinutes(1));
        await qualifier.SweepAsync(ct);
        Assert.Equal(8, _handler.Requests.Count);
        png = qualifier.StatusFor(VisionChat.Id).Single(s => s.Task == DeploymentProbeTask.Vision);
        Assert.Equal(2, png.Attempts);
        Assert.True(png.Settled);
        Assert.Equal(DeploymentProbeState.Supported, Of(await probes.ReadAsync(VisionChat.Id, ct), DeploymentProbeTask.Vision).State);
    }

    [Theory]
    [InlineData("planner")]
    [InlineData("chat,embedding")]
    public void TagsCannotVetoALiveCheck(string tags)
    {
        var tagged = VisionChat with { Tags = tags.Split(',') };
        Assert.False(ModelCapabilities.IsChat(tagged));
        Assert.True(DeploymentQualificationService.SupportsProbe(tagged, DeploymentProbeTask.Chat));
        Assert.True(DeploymentQualificationService.SupportsProbe(tagged, DeploymentProbeTask.VisionJpeg));
        Assert.True(DeploymentQualificationService.SupportsProbe(tagged, DeploymentProbeTask.Coding));
        // Tags still add probes the bare configuration would not run, and the launch configuration still rules some out.
        Assert.True(DeploymentQualificationService.SupportsProbe(Embedder, DeploymentProbeTask.Embedding));
        Assert.False(DeploymentQualificationService.SupportsProbe(Embedder with { Tags = [ModelTags.Chat] }, DeploymentProbeTask.Chat));
    }

    [Fact]
    public async Task UntaggedAndConflictingLaunchesDiscoverTheEndpointsThatActuallyRespond()
    {
        var ct = TestContext.Current.CancellationToken;
        var untagged = VisionChat with { Id = "untagged", ServedName = Embedder.ServedName, Tags = [] };
        var conflicting = VisionChat with { Id = "conflicting", ServedName = "actual-ranker",
            Tags = [ModelTags.Chat], ExtraArgs = ["--runner", "generate", "--task", "embed"] };
        var (probes, qualifier) = Compose(untagged, conflicting);
        await qualifier.SweepAsync(ct);
        Assert.Equal(DeploymentProbeState.Supported, Of(await probes.ReadAsync(untagged.Id, ct), DeploymentProbeTask.Embedding).State);
        Assert.Equal(DeploymentProbeState.Supported, Of(await probes.ReadAsync(conflicting.Id, ct), DeploymentProbeTask.Reranking).State);
    }

    [Fact]
    public async Task DiscoveryClientsAdvertiseWhatTheAutomaticChecksEstablished()
    {
        var ct = TestContext.Current.CancellationToken;
        var planner = VisionChat with { Id = "planner", ServedName = "planner", Tags = [ModelTags.Planner] };
        var pngOnly = VisionChat with { Id = "png-only", ServedName = "png-only" };
        _jpegAnswer = model => model == "png-only" ? null : "Red";
        var (probes, qualifier) = Compose(planner, pngOnly);
        await qualifier.SweepAsync(ct);

        var resolver = new FakeModelEndpointResolver();
        resolver.Set(new ModelEndpoint(planner.Id, planner.ServedName, new Uri("http://planner/"), ModelState.Ready));
        resolver.Set(new ModelEndpoint(pngOnly.Id, pngOnly.ServedName, new Uri("http://png-only/"), ModelState.Ready));
        using var app = await RouterHostFactory.CreateAsync(resolver, new FakeModelRuntime(), configureServices: services =>
        {
            services.AddSingleton<IModelRegistry>(_registry);
            services.AddSingleton<IDeploymentQualification>(probes);
        });
        using var client = app.GetTestClient();

        using var list = JsonDocument.Parse(await client.GetStringAsync(new Uri("/v1/models?include=mirbad", UriKind.Relative), ct));
        var byId = list.RootElement.GetProperty("data").EnumerateArray().ToDictionary(e => e.GetProperty("id").GetString()!);
        var plannerCaps = byId["planner"].GetProperty("capabilities");
        Assert.True(plannerCaps.GetProperty("chat").GetBoolean());
        Assert.True(plannerCaps.GetProperty("tool_calling").GetBoolean());
        Assert.True(plannerCaps.GetProperty("vision").GetBoolean());
        Assert.False(byId["png-only"].GetProperty("capabilities").GetProperty("vision").GetBoolean());
        var probesListed = byId["png-only"].GetProperty("mirbad").GetProperty("probes").EnumerateArray()
            .ToDictionary(p => p.GetProperty("task").GetString()!, p => p.GetProperty("state").GetString());
        Assert.Equal("supported", probesListed["vision"]);
        Assert.Equal("failed", probesListed["visionjpeg"]);
        Assert.Equal("supported", probesListed["coding"]);

        foreach (var (name, vision) in new[] { ("planner", true), ("png-only", false) })
        {
            using var show = await client.PostAsync(new Uri("/api/show", UriKind.Relative),
                new StringContent($$"""{"model":"{{name}}"}""", Encoding.UTF8, "application/json"), ct);
            Assert.Equal(HttpStatusCode.OK, show.StatusCode);
            using var shown = JsonDocument.Parse(await show.Content.ReadAsStringAsync(ct));
            var capabilities = shown.RootElement.GetProperty("capabilities").EnumerateArray().Select(c => c.GetString()).ToArray();
            Assert.Contains("completion", capabilities);
            Assert.Contains("tools", capabilities);
            Assert.Equal(vision, capabilities.Contains("vision"));
        }
    }

    private sealed class Targets(HttpClient client) : IBenchmarkTargetResolver
    {
        public Task<BenchmarkEndpoint> ResolveAsync(string modelId, ModelStatus status, CancellationToken ct = default) =>
            Task.FromResult(new BenchmarkEndpoint(new Uri("http://fake-runtime/"), BenchmarkDataPaths.Direct));

        public HttpClient GetClient(Uri baseUri) => client;
    }

    private sealed class ManualTime(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
    }
}
