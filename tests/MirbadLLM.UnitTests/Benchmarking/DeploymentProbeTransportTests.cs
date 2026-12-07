using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.UnitTests.Benchmarking.Fakes;
using MirbadLLM.UnitTests.Orchestration.Fakes;

namespace MirbadLLM.UnitTests.Benchmarking;

public sealed class DeploymentProbeTransportTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PoolingEndpointsAreDiscoverableWithoutMatchingMetadata(bool conflicting)
    {
        var model = new ModelDefinition { Id = "live", ServedName = "live", ModelPath = "live",
            ExtraArgs = conflicting ? ["--runner", "generate", "--task", "embed"] : [] };
        Assert.True(DeploymentQualificationService.SupportsProbe(model, DeploymentProbeTask.Embedding));
        Assert.True(DeploymentQualificationService.SupportsProbe(model, DeploymentProbeTask.Reranking));
        Assert.True(DeploymentQualificationService.SupportsProbe(model, DeploymentProbeTask.Chat));
    }

    [Theory]
    [InlineData("connect", false)]
    [InlineData("timeout", false)]
    [InlineData("response", true)]
    public async Task OnlyAnHttpResponseCountsAgainstTheAttemptLimit(string failure, bool contacted)
    {
        var dir = Directory.CreateTempSubdirectory("mirbad-probe-contact-");
        try
        {
            var ct = TestContext.Current.CancellationToken;
            var launched = new ModelDefinition { Id = "m", ServedName = "running", ModelPath = "m" };
            var draft = launched with { ServedName = "draft", Runtime = RuntimeKind.LlamaCpp,
                LlamaCpp = new LlamaCppSettings { ModelFile = "draft.gguf", Embedding = true } };
            var registry = new FakeModelRegistry();
            registry.Add(draft);
            var runtime = new FakeCluster().Running(launched);
            using var handler = new FakeHttpMessageHandler { Handler = _ => failure switch {
                "connect" => throw new HttpRequestException("connection refused"),
                "timeout" => throw new TaskCanceledException("connection timed out"),
                _ => new HttpResponseMessage(HttpStatusCode.RequestTimeout),
            } };
            using var client = new HttpClient(handler);
            var store = new BenchmarkStore(Options.Create(new MirbadLLMOptions { DataPath = dir.FullName }));
            var probes = new DeploymentQualificationService(registry, runtime, runtime, new Targets(client), store, new MaintenanceModeService(), TimeProvider.System);
            var result = await probes.RunProbeAsync("m", DeploymentProbeTask.Coding, ct);
            Assert.Equal(contacted, result.Contacted);
            Assert.Equal(DeploymentProbeState.Unavailable, result.Evidence.State);
            using var body = JsonDocument.Parse(Assert.Single(handler.RequestBodies));
            Assert.Equal("running", body.RootElement.GetProperty("model").GetString());
            Assert.False(body.RootElement.TryGetProperty("chat_template_kwargs", out _));
            Assert.False(body.RootElement.TryGetProperty("seed", out _));
            Assert.Empty(await store.ReadDeploymentEvidenceAsync("m", ct));
        }
        finally { dir.Delete(true); }
    }

    [Theory]
    [InlineData("An example is [20, 0, 40]. I cannot answer.")]
    [InlineData("[[20, 0, 40]]")]
    public void ExamplesAndNestedArraysCannotProveTheCodingExercise(string content)
    {
        var answer = JsonSerializer.SerializeToElement(new { choices = new[] { new { message = new { content } } } });
        Assert.Equal(DeploymentProbeState.Unverified, DeploymentQualificationService.CodingOutcome(answer).State);
    }

    private sealed class Targets(HttpClient client) : IBenchmarkTargetResolver
    {
        public Task<BenchmarkEndpoint> ResolveAsync(string modelId, ModelStatus status, CancellationToken ct = default) =>
            Task.FromResult(new BenchmarkEndpoint(new Uri("http://runtime/"), BenchmarkDataPaths.Direct));
        public HttpClient GetClient(Uri baseUri) => client;
    }
}
