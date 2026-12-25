using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using MirbadLLM.Agent;
using MirbadLLM.Agent.Fakes;
using MirbadLLM.Core;
using MirbadLLM.NodeRuntime.Gguf;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Multinode;

namespace MirbadLLM.UnitTests.Deploy;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// DEMO_STATES=runtimes (deploy/demo/demo.sh): a stopped model of each runtime the model editor knows, with a full set of
/// settings, on a demo node that offers that runtime, so each runtime's Settings page can be seen. The definitions are
/// files the script sends to POST /api/models; the GGUF headers come from deploy/demo/gguf.sh.
/// </summary>
public sealed partial class DeployArtifactsTests
{
    private static readonly JsonSerializerOptions DemoJson = new(JsonSerializerDefaults.Web);

    [Fact]
    public void DemoRuntimes_OneStoppedModelPerRuntime_ThatTheRegistryAccepts_OnANodeThatOffersIt()
    {
        string script = File.ReadAllText(RepoFile("deploy", "demo", "demo.sh")).ReplaceLineEndings("\n");
        string readme = File.ReadAllText(RepoFile("tools", "ui-check", "README.md"));
        string[] ids = Regex.Match(script, @"^  for model in ((?:fake-[a-z]+ ?)+); do$", RegexOptions.Multiline).Groups[1].Value.Split(' ');
        Assert.Equal(
            [.. Enum.GetValues<RuntimeKind>().Order()],
            ids.Select(id => Definition(id).Runtime).Order());
        Assert.Equal(ids.Order(), Directory.GetFiles(RepoFile("deploy", "demo", "runtimes")).Select(Path.GetFileNameWithoutExtension).Order());

        // The settings each node gets in this state (and only in it): NIM with fake-nim's image approved on demo-dgx, a
        // native llama.cpp on demo-pc, MLX on demo-mac.
        string dgxSettings = Regex.Match(script, @"dgx_settings=\(([^)]*)\)\n  pc_settings", RegexOptions.Singleline).Groups[1].Value;
        string pcSettings = Regex.Match(script, @"  pc_settings=\(([^)]*)\)", RegexOptions.Singleline).Groups[1].Value;
        Assert.Contains("start agent-demo-dgx env \"${dgx_settings[@]}\" \"$AGENT\"", script, StringComparison.Ordinal);
        Assert.Contains("start agent-demo-pc env \"${pc_settings[@]}\" \"$AGENT\"", script, StringComparison.Ordinal);
        Assert.Contains("if has runtimes; then\n  dgx_settings=(", script, StringComparison.Ordinal);
        string root = Regex.Match(script, @"^ROOT=(\S+)$", RegexOptions.Multiline).Groups[1].Value;
        var mac = DemoAgent("demo-mac", root);
        Assert.False(mac.Docker.Enabled);
        var macFake = FakeOf("demo-mac");
        Assert.Equal([RuntimeKind.Mlx], macFake.ProcessRuntimeCapabilities.Select(r => r.Kind));

        foreach (string id in ids)
        {
            ModelDefinition model = Definition(id);
            Assert.Equal(id, model.Id);
            Assert.Contains($"`{id}`", readme, StringComparison.Ordinal);
            // Nothing starts them: not the master at its start (or restart), and no traffic asks for them.
            Assert.False(model.AutoStart);
            Assert.DoesNotContain($"traffic \"{id}\"", script, StringComparison.Ordinal);
            JsonModelRegistry.Validate(model);
            Assert.NotEmpty(model.Tags);
            Assert.NotNull(model.AlmanacFamily);
            Assert.NotNull(model.AdvertisedContext);
            Assert.True(model.StartOnRequest && model.StopToMakeRoom && model.KeepServingDuringJobs && model.IdleStopMinutes > 0);

            string node = model.Placement!.NodeId;
            switch (model.Runtime)
            {
                case RuntimeKind.LlamaCpp:
                    Assert.Equal("demo-pc", node);
                    Assert.Empty(LlamaCppArgsBuilder.Problems(model));
                    Assert.Empty(LlamaCppArgsBuilder.GpuBudgetProblems(model, model.Placement.GpuUuids!.Count));
                    Assert.Equal(LaunchDelivery.Process, model.LlamaCpp!.Delivery);
                    Assert.Contains($"ProcessRuntimes__llamacpp__1={model.LlamaCpp.ExecutableVersion}", pcSettings, StringComparison.Ordinal);
                    break;
                case RuntimeKind.Mlx:
                    Assert.Equal("demo-mac", node);
                    Assert.Empty(MlxArgsBuilder.Problems(model));
                    Assert.Contains(model.Mlx!.ExecutableVersion, macFake.ProcessRuntimeCapabilities[0].Versions!.Select(v => v.Version));
                    break;
                case RuntimeKind.Nim:
                    Assert.Equal("demo-dgx", node);
                    string image = model.Container!.Image;
                    Assert.Contains($"ApprovedImages__0={image[..image.LastIndexOf(':')]}@{model.Container.ImageDigest}", dgxSettings, StringComparison.Ordinal);
                    Assert.Contains("Agent__EnableNim=true", dgxSettings, StringComparison.Ordinal);
                    break;
                case RuntimeKind.Sglang:
                    Assert.Null(SglangSpeculativeArgs.Problem(model));
                    Assert.Equal("demo-dgx", node);
                    break;
                case RuntimeKind.TensorFold:
                    Assert.Null(TensorFoldArgs.Problem(model));
                    Assert.Equal("demo-dgx", node);
                    break;
                case RuntimeKind.Basalt:
                    Assert.Null(BasaltArgs.Problem(model));
                    Assert.Equal("demo-pc", node);
                    break;
                default:
                    Assert.Equal("demo-pc", node);
                    Assert.Equal(2, model.Placement.GpuUuids!.Count);
                    Assert.NotNull(model.Speculative);
                    break;
            }

            // Every container runtime names an image pinned by digest.
            Assert.True(model.Runtime is RuntimeKind.LlamaCpp or RuntimeKind.Mlx || (model.Container?.ImageDigest ?? model.ImageDigest) is not null, id);
        }
    }

    [Fact]
    public async Task DemoRuntimes_GgufHeaders_AreReadByTheAgentsReader()
    {
        if (ReleaseBash() is not { } bash)
        {
            Assert.Skip("Runs deploy/demo/gguf.sh: needs bash (Linux, macOS, or Git for Windows).");
            return;
        }

        string dir = Directory.CreateTempSubdirectory("mirbad-gguf-").FullName;
        try
        {
            string file = Path.Combine(dir, "Qwen3-8B-Q4_K_M.gguf");
            var run = await RunAsync(bash, ["deploy/demo/gguf.sh", file.Replace('\\', '/'), "Qwen3 8B", "15", "12", "36", "40960", "4096", "32", "8", "2000000"], []);
            Assert.Equal(0, run.Exit);

            var summary = await new GgufReader().ReadAsync(file, "demo", "Qwen3-8B-Q4_K_M.gguf", TestContext.Current.CancellationToken);
            Assert.Equal(("qwen3", "Qwen3 8B", "Q4_K_M", 3), (summary.Architecture, summary.Name, summary.FileType, summary.GgufVersion));
            Assert.Equal((36, 40960L, 4096, 32, 8, 128, 151936), (summary.BlockCount, summary.ContextLength!.Value, summary.EmbeddingLength!.Value,
                summary.HeadCount!.Value, summary.HeadCountKv!.Value, summary.KeyLength!.Value, summary.VocabSize!.Value));
            Assert.True(summary.HasChatTemplate);
            Assert.Equal(4096L * 2_000_000, summary.ParameterCount);
            Assert.Equal(4096L * 2_000_000 / 256 * 144, summary.TensorBytes); // Q4_K: 144 bytes a block of 256
            Assert.True(summary.FileBytes < 4096);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void DemoRuntimes_AnEmbeddingModelAndAReranker_ThatTheRegistryAccepts_AndConnectReadsAsTheirKind()
    {
        // Connect's wish (phase 7): D-04 seen without adding models by hand. Stopped and start on request, never started here.
        string script = File.ReadAllText(RepoFile("deploy", "demo", "demo.sh")).ReplaceLineEndings("\n");
        string readme = File.ReadAllText(RepoFile("tools", "ui-check", "README.md"));
        Assert.Contains("  for pooled in fake-embedding fake-reranker; do\n", script, StringComparison.Ordinal);
        Assert.True(script.IndexOf("for pooled in", StringComparison.Ordinal) > script.IndexOf("if has runtimes; then\n  step", StringComparison.Ordinal));
        var expected = new Dictionary<string, PoolingMode> { ["fake-embedding"] = PoolingMode.Embedding, ["fake-reranker"] = PoolingMode.Reranker };
        Assert.Equal(expected.Keys.Order(), Directory.GetFiles(RepoFile("deploy", "demo", "pooling")).Select(Path.GetFileNameWithoutExtension).Order());
        foreach (var (id, kind) in expected)
        {
            var model = JsonSerializer.Deserialize<ModelDefinition>(File.ReadAllText(RepoFile("deploy", "demo", "pooling", id + ".json")), DemoJson)!;
            Assert.Equal(id, model.Id);
            JsonModelRegistry.Validate(model);
            Assert.Equal(kind, PoolingDetection.Detect(model));
            Assert.Equal(QualificationState.Supported, ModelCapabilities.Task(model).State); // the launch and the tags agree
            Assert.False(model.AutoStart);
            Assert.True(model.StartOnRequest);
            Assert.DoesNotContain($"traffic \"{id}\"", script, StringComparison.Ordinal);
            Assert.Equal("demo-pc", model.Placement!.NodeId);
            Assert.Contains($"checkpoint demo-pc {model.ModelPath} ", script, StringComparison.Ordinal);
            Assert.Contains($"`{id}`", readme, StringComparison.Ordinal);
        }
    }

    private static ModelDefinition Definition(string id) =>
        JsonSerializer.Deserialize<ModelDefinition>(File.ReadAllText(RepoFile("deploy", "demo", "runtimes", id + ".json")), DemoJson)!;

    /// <summary>
    /// DEMO_STATES=imagepin: fake-pinned comes from the model store the script puts in place before the master starts (the
    /// API ignores a sent pin), and demo-dgx lists its tag on another image, so the model says "Image changed".
    /// </summary>
    [Fact]
    public async Task DemoImagePin_IsInTheStoreBeforeTheMasterStarts_AndSaysImageChanged()
    {
        string script = File.ReadAllText(RepoFile("deploy", "demo", "demo.sh")).ReplaceLineEndings("\n");
        int seeded = script.IndexOf("cp \"$HERE/imagepin/models.json\" \"$ROOT/master/models.json\"", StringComparison.Ordinal);
        Assert.InRange(seeded, 0, script.IndexOf("step \"Starting the master\"", StringComparison.Ordinal));

        string data = Directory.CreateTempSubdirectory("mirbadllm-imagepin").FullName;
        try
        {
            File.Copy(RepoFile("deploy", "demo", "imagepin", "models.json"), Path.Combine(data, "models.json"));
            using var registry = new JsonModelRegistry(Microsoft.Extensions.Options.Options.Create(new MirbadLLMOptions { DataPath = data }));
            var model = Assert.Single(await registry.ListAsync(TestContext.Current.CancellationToken));
            JsonModelRegistry.Validate(model);
            Assert.Equal(("fake-pinned", "demo-dgx", RuntimeKind.Sglang, false), (model.Id, model.Placement!.NodeId, model.Runtime, model.AutoStart));

            var listed = new ImageInfo
            {
                Ref = Regex.Match(script, @"DevFakeRuntime__Images__0__Ref=([^\s)]+)").Groups[1].Value,
                Id = Regex.Match(script, @"DevFakeRuntime__Images__0__Id=([^\s)]+)").Groups[1].Value,
            };
            Assert.Equal(new ImageChange(model.Container!.PinnedImageId!, listed.Id!), ImageChange.Of(model, [listed]));
        }
        finally
        {
            Directory.Delete(data, recursive: true);
        }
    }

    private static DevFakeRuntimeOptions FakeOf(string nodeId)
    {
        var fake = new DevFakeRuntimeOptions();
        new ConfigurationBuilder().AddJsonFile(RepoFile("deploy", "demo", $"agent.{nodeId}.json"), optional: false, reloadOnChange: false)
            .Build().GetSection(DevFakeRuntimeOptions.SectionName).Bind(fake);
        fake.Validate();
        return fake;
    }
}
