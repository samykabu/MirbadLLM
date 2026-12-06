using System.Net;
using System.Text;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;

namespace MirbadLLM.UnitTests.Benchmarking;

public sealed class DeploymentCapabilityTests
{
    private static readonly ModelDefinition Sglang = new()
    {
        Id = "qwen", ServedName = "qwen", ModelPath = "qwen", Runtime = RuntimeKind.Sglang,
        Tags = [ModelTags.Chat, ModelTags.Reranker],
        Container = new() { Image = "sglang", ExtraArgs = ["--context-length=8192", "--tool-call-parser", "qwen"] },
    };

    [Fact]
    public void SglangConflictAdmitsChatAndAppliesActualContext()
    {
        Assert.Equal(QualificationState.Conflicting, ModelCapabilities.Task(Sglang).State);
        Assert.True(ScenarioInputs.Supports(Sglang));
        Assert.Null(TuningSupport.RefusalFor(Sglang));
        Assert.Equal(PoolingMode.None, BenchmarkSuite.TargetFor("qwen", Sglang, new Uri("http://localhost"), null, null).Pooling);
        Assert.Same(Sglang, ModelJobService.ScenarioSettings(Sglang, 8192));
        var candidate = ModelJobService.ScenarioSettings(Sglang, 4096);
        Assert.Equal(4096, ModelCapabilities.MaxModelLen(candidate));
        Assert.Equal(["--tool-call-parser", "qwen", "--context-length", "4096"], candidate.Container!.ExtraArgs);
        Assert.False(ModelCapabilities.Vision(candidate));
    }

    [Fact]
    public void ExplicitPoolingModesTakePrecedenceOverChatTags()
    {
        var reranker = Sglang with { Runtime = RuntimeKind.Vllm, ExtraArgs = ["--task=score"] };
        var embedding = Sglang with { Tags = [ModelTags.Chat], Container = Sglang.Container! with { ExtraArgs = ["--is-embedding"] } };

        Assert.Equal(PoolingMode.Reranker, PoolingDetection.Detect(reranker));
        Assert.Equal(PoolingMode.Embedding, PoolingDetection.Detect(embedding));
        Assert.False(ScenarioInputs.Supports(embedding));
        Assert.False(ScenarioInputs.Supports(reranker));
    }

    [Fact]
    public void ConflictingTagsNeedConfigurationOutsideSglang()
    {
        var vllm = Sglang with { Runtime = RuntimeKind.Vllm };
        Assert.False(ModelCapabilities.Task(vllm).Callable);
        Assert.False(ScenarioInputs.Supports(vllm));
        Assert.NotNull(TuningSupport.RefusalFor(vllm));
        Assert.True(ModelCapabilities.IsChat(vllm with { ExtraArgs = ["--runner", "generate"] }));
        Assert.False(ModelCapabilities.Task(vllm with { ExtraArgs = ["--task=score", "--convert=embed"] }).Callable);

        var llama = Sglang with
        {
            Runtime = RuntimeKind.LlamaCpp, LlamaCpp = new LlamaCppSettings { ModelFile = "chat.gguf" },
            Tags = [ModelTags.Embedding, ModelTags.Vision],
        };
        Assert.Equal(QualificationState.Conflicting, ModelCapabilities.Task(llama).State);
        Assert.True(ModelCapabilities.IsChat(llama));
        Assert.Equal(QualificationState.Conflicting, ModelCapabilities.VisionQualification(llama));
        Assert.False(ModelCapabilities.Vision(llama));
        Assert.True(ModelCapabilities.Vision(llama with { LlamaCpp = llama.LlamaCpp with { ProjectorFile = "projector.gguf" } }));
        Assert.False(ScenarioInputs.Supports(llama with { Tags = [ModelTags.Planner] }));
    }

    [Fact]
    public void SglangChecksMalformedPoolingAndReplacesDuplicateContextArguments()
    {
        var parserOnly = Sglang with { Tags = [ModelTags.Reranker] };
        Assert.True(ScenarioInputs.Supports(parserOnly));
        var malformed = Sglang with { Container = Sglang.Container! with { ExtraArgs = ["--is-embedding=false"] } };
        Assert.False(ModelCapabilities.Task(malformed).Callable);
        Assert.False(ScenarioInputs.Supports(malformed));

        var duplicate = Sglang with
        {
            Container = Sglang.Container! with
            {
                ExtraArgs = ["--context-length", "--tool-call-parser", "qwen", "--context-length 8192", "--context-length=32k"],
            },
        };
        Assert.Equal(32000, ModelCapabilities.MaxModelLen(duplicate));
        Assert.Equal(["--tool-call-parser", "qwen", "--context-length", "32000"],
            ModelJobService.ScenarioSettings(duplicate, 32000).Container!.ExtraArgs);
    }

    [Theory]
    [InlineData(RuntimeKind.Vllm, """{"results":[{"index":2,"relevance_score":0.9},{"index":0,"relevance_score":0.7},{"index":1,"relevance_score":0.1}]}""")]
    [InlineData(RuntimeKind.Sglang, """[{"index":2,"score":0.9},{"index":0,"score":0.7},{"index":1,"score":0.1}]""")]
    public async Task ConfiguredRerankerMeasuresRankWithoutChatOrEmbeddings(RuntimeKind runtime, string response)
    {
        var definition = Sglang with
        {
            Runtime = runtime, ExtraArgs = ["--runner", "pooling", "--convert", "classify"],
            Container = Sglang.Container! with { ExtraArgs = ["--is-embedding"] },
        };
        var handler = new RerankHandler(response);
        using var client = new HttpClient(handler);
        var suite = new BenchmarkSuite(client, null, new BenchmarkSuiteOptions());
        var target = BenchmarkSuite.TargetFor("qwen", definition, new Uri("http://localhost"), null, 1);

        var result = await suite.RunAsync(target, null, TestContext.Current.CancellationToken);

        Assert.Equal([2, 3, 1], result.Reranking!.Select(t => t.RelevantRank));
        Assert.Equal(4, handler.Requests);
        Assert.Null(result.Embeddings);
    }

    private sealed class RerankHandler(string response) : HttpMessageHandler
    {
        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            Assert.Equal("/v1/rerank", request.RequestUri!.AbsolutePath);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(response, Encoding.UTF8, "application/json"),
            });
        }
    }
}
