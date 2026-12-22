using MirbadLLM.Core;
using MirbadLLM.Web;

#pragma warning disable CA1707 // underscore test names

namespace MirbadLLM.UnitTests.Web;

/// <summary>
/// One name per setting on every runtime (changes.md B 20): the Apply dialog's list (<see cref="SettingChanges.AllRestartNeeded"/>)
/// names context, concurrency, KV cache, memory budget and speculative decoding as the form does, whatever the runtime.
/// </summary>
public sealed class SettingNamesTests
{
    private static readonly ModelDefinition Vllm = new()
    {
        Id = "m",
        ServedName = "m",
        ModelPath = "m",
        MemoryBudgetGiB = 20,
    };

    [Fact]
    public void Vllm_UsesTheSharedNames()
    {
        var after = Vllm with
        {
            MaxModelLen = 32_768,
            MaxNumSeqs = 8,
            KvCacheDtype = "auto",
            MemoryBudgetGiB = 24,
            Speculative = new SpeculativeDecoding("mtp", 1),
        };

        var labels = SettingChanges.AllRestartNeeded(Vllm, after).Select(c => c.Label).ToList();

        Assert.Equal(
            [SettingNames.MemoryBudget, SettingNames.ContextPerRequest, SettingNames.ConcurrentRequests, SettingNames.KvCacheType, SettingNames.SpeculativeDecoding],
            labels);
    }

    [Fact]
    public void TensorFoldAndBasalt_ReuseTheVllmMembers_UnderTheSharedNames()
    {
        foreach (var runtime in new[] { RuntimeKind.TensorFold, RuntimeKind.Basalt })
        {
            var before = Vllm with { Runtime = runtime };
            var after = before with { MaxModelLen = 16_384, MaxNumSeqs = 4, KvCacheDtype = "auto" };

            var labels = SettingChanges.AllRestartNeeded(before, after).Select(c => c.Label).ToList();

            Assert.Equal([SettingNames.ContextPerRequest, SettingNames.ConcurrentRequests, SettingNames.KvCacheType], labels);
        }
    }

    [Fact]
    public void LlamaCpp_UsesTheSharedNames()
    {
        var before = Vllm with
        {
            Runtime = RuntimeKind.LlamaCpp,
            LlamaCpp = new LlamaCppSettings { ModelFile = "m.gguf", ContextSize = 4096, Parallel = 1 },
        };
        var after = before with
        {
            LlamaCpp = before.LlamaCpp! with { ContextSize = 8192, Parallel = 2, CacheTypeK = "q8_0", CacheTypeV = "q8_0", DraftModelFile = "d/d.gguf" },
        };

        var changes = SettingChanges.AllRestartNeeded(before, after).Select(c => c.ToString()).ToList();

        Assert.Contains("Speculative decoding: off → draft d/d.gguf", changes);
        Assert.Contains("Context per request: 4,096 tokens → 8,192 tokens", changes);
        Assert.Contains("Concurrent requests: 1 → 2", changes);
        Assert.Contains("KV cache type · keys: default → q8_0", changes);
        Assert.Contains("KV cache type · values: default → q8_0", changes);
    }

    [Fact]
    public void Mlx_UsesTheSharedNames()
    {
        var before = Vllm with
        {
            Runtime = RuntimeKind.Mlx,
            Mlx = new MlxSettings { ModelFolder = "m", Parallel = 1 },
        };
        var after = before with { Mlx = before.Mlx! with { Parallel = 2, KvBits = 8, DraftModelFolder = "d" } };

        var labels = SettingChanges.AllRestartNeeded(before, after).Select(c => c.Label).ToList();

        Assert.Equal([SettingNames.ConcurrentRequests, SettingNames.KvCacheType, SettingNames.SpeculativeDecoding], labels);
    }

    [Fact]
    public void Mlx_AModelPathChange_IsOneRowUnderTheFormsName()
    {
        // The MLX folder is saved from the Model path field: one field, one row (cov 269), not also "Checkpoint folder".
        var before = Vllm with { Runtime = RuntimeKind.Mlx, ModelPath = "qwen-a", Mlx = new MlxSettings { ModelFolder = "qwen-a" } };
        var after = before with { ModelPath = "qwen-b/", Mlx = before.Mlx! with { ModelFolder = "qwen-b" } };

        Assert.Equal(["Model path: qwen-a → qwen-b/"], SettingChanges.AllRestartNeeded(before, after).Select(c => c.ToString()));

        // A folder that is not the model path (written outside this form) still shows as its own change.
        var apart = before with { Mlx = before.Mlx! with { ModelFolder = "elsewhere" } };
        Assert.Equal(["Checkpoint folder: qwen-a → elsewhere"], SettingChanges.AllRestartNeeded(before, apart).Select(c => c.ToString()));
    }

    [Fact]
    public void ContainerFields_AreNamedAsTheForm()
    {
        var before = Vllm with { Runtime = RuntimeKind.Sglang, Container = new ContainerRuntimeSettings { Image = "a:1" } };
        var after = before with { Container = new ContainerRuntimeSettings { Image = "a:2", ExtraArgs = ["--x"] } };

        var labels = SettingChanges.AllRestartNeeded(before, after).Select(c => c.Label).ToList();

        Assert.Equal(["Image", "Extra args"], labels);
    }

    [Theory]
    [InlineData(RuntimeKind.Vllm, SettingNames.ContextPerRequest, "--max-model-len")]
    [InlineData(RuntimeKind.Vllm, SettingNames.ConcurrentRequests, "--max-num-seqs")]
    [InlineData(RuntimeKind.Vllm, SettingNames.MemoryBudget, "--gpu-memory-utilization")]
    [InlineData(RuntimeKind.LlamaCpp, SettingNames.ConcurrentRequests, "-np")]
    [InlineData(RuntimeKind.LlamaCpp, SettingNames.SpeculativeDecoding, "-md")]
    [InlineData(RuntimeKind.Mlx, SettingNames.KvCacheType, "--kv-bits")]
    [InlineData(RuntimeKind.Sglang, SettingNames.SpeculativeDecoding, "--speculative-algorithm")]
    [InlineData(RuntimeKind.TensorFold, SettingNames.ContextPerRequest, "--context")]
    [InlineData(RuntimeKind.Basalt, SettingNames.ConcurrentRequests, "--max-running")]
    [InlineData(RuntimeKind.Mlx, SettingNames.ContextPerRequest, null)]
    [InlineData(RuntimeKind.Nim, SettingNames.MemoryBudget, null)]
    public void Flag_IsTheRuntimesOwnFlag(RuntimeKind runtime, string setting, string? flag) =>
        Assert.Equal(flag, SettingNames.Flag(runtime, setting));
}
