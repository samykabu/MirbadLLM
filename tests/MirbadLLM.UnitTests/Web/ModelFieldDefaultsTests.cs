using System.Globalization;
using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Multinode;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;

#pragma warning disable CA1707 // underscore test names

namespace MirbadLLM.UnitTests.Web;

/// <summary>
/// Each field's default in its hint (owner's answer on phase 5, missed 4), one test per runtime: every sentence of
/// <see cref="ModelFieldDefaults"/> is rebuilt here from the code that applies the value (the settings records, the
/// launch-argument builders, <see cref="LaunchSpecBuilder"/>), so a changed default fails here until its hint follows.
/// "Empty: … decides" is checked by building the arguments of an empty value: no flag goes to the runtime. The values only
/// the editor applies to a new model (TensorFold's and Basalt's slots, the speculative depth, the registry username) are
/// read from the rendered editor in <c>ModelEditorSaveParityTests.Defaults</c>.
/// </summary>
public sealed class ModelFieldDefaultsTests
{
    private static readonly ModelDefinition Model = new() { Id = "m", ServedName = "m", ModelPath = "m" };

    private static string N(int value) => value.ToString("N0", CultureInfo.InvariantCulture);

    private static string N(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static void Agree(RuntimeKind runtime, IReadOnlyDictionary<string, string> expected)
    {
        Assert.Equal(expected.Keys.Order(StringComparer.Ordinal), ModelFieldDefaults.ByRuntime[runtime].Keys.Order(StringComparer.Ordinal));
        foreach (var (field, sentence) in expected)
        {
            Assert.Equal(sentence, ModelFieldDefaults.For(runtime, field));
        }
    }

    /// <summary>The value after <paramref name="flag"/> in <paramref name="args"/>, or null when the flag is not sent.</summary>
    private static string? After(IReadOnlyList<string> args, string flag) =>
        args.Select((a, i) => (a, i)).Where(x => x.a == flag).Select(x => x.i + 1 < args.Count ? args[x.i + 1] : "").FirstOrDefault();

    private static NodeRecord NodeWithDefaultVersion(RuntimeKind kind) => ListOnlyNodeRegistry.Node("box") with
    {
        DefaultVllmImage = "vllm/vllm-openai:node",
        LastCapabilities = new NodeCapabilities
        {
            Protocol = Protocol.Range,
            AgentVersion = "1.3.0",
            Os = new NodeOsInfo("linux", "Linux", "6.8"),
            Arch = "x64",
            Memory = new NodeMemoryInfo(MemoryModel.Unified, 64),
            Runtimes = [new RuntimeCapability
            {
                Kind = kind, Delivery = LaunchDelivery.Process, Available = true,
                Versions = [new RuntimeVersion("v-old", null, true), new RuntimeVersion("v-default", null, true, Default: true)],
            }],
        },
    };

    /// <summary>A stored model without the member, and a new one, send the request's switch: <see cref="ThinkingOffMode.Switch"/>.</summary>
    private static string ThinkingOff()
    {
        Assert.Equal(ThinkingOffMode.Switch, Model.ThinkingOff);
        Assert.Equal(ThinkingOffMode.Switch, default(ThinkingOffMode));
        return "Default: the switch.";
    }

    private static string IdleNever()
    {
        Assert.Null(Model.IdleStopMinutes); // Null = never stopped for being idle.
        return "Empty: never.";
    }

    [Fact]
    public void Vllm_EveryHint_SaysTheDefaultTheDefinitionAndTheArgumentsApply()
    {
        var args = VllmArgsBuilder.Build(Model, 128);
        Assert.Null(After(args, "--max-num-batched-tokens"));
        Assert.Null(After(args, "--quantization"));
        Assert.Null(After(args, "--compilation-config"));
        Assert.DoesNotContain(args, a => a.Contains("async-scheduling", StringComparison.Ordinal));
        Assert.Null(After(args, "--mamba-cache-mode"));
        Assert.Contains("--enable-prefix-caching", args);
        Assert.Equal(true, Model.EnablePrefixCaching);
        Assert.DoesNotContain("\"method\"", new SpeculativeDecoding("", 1) { DraftModel = "/models/draft" }.ToJson(), StringComparison.Ordinal);
        var node = NodeWithDefaultVersion(RuntimeKind.LlamaCpp);
        Assert.Equal(node.DefaultVllmImage, LaunchSpecBuilder.ResolveImage(Model, LaunchSpecBuilder.DefaultImage(node, new MirbadLLMOptions())));

        Agree(RuntimeKind.Vllm, new Dictionary<string, string>
        {
            ["field-memory-budget"] = $"Default {N(Model.MemoryBudgetGiB)} GiB.",
            ["field-max-model-len"] = $"Default {N(int.Parse(After(args, "--max-model-len")!, CultureInfo.InvariantCulture))}.",
            ["field-max-num-seqs"] = $"Default {N(int.Parse(After(args, "--max-num-seqs")!, CultureInfo.InvariantCulture))}.",
            ["field-max-num-batched-tokens"] = "Empty: vLLM decides.",
            ["field-kv-cache-dtype"] = $"Default {After(args, "--kv-cache-dtype")}.",
            ["field-quantization"] = "Default none.",
            ["field-tool-call-parser"] = $"Default {After(args, "--tool-call-parser")}.",
            ["field-reasoning-parser"] = $"Default {After(args, "--reasoning-parser")}.",
            ["field-cuda-graph-mode"] = "Empty: vLLM decides.",
            ["field-prefix-caching"] = "Default on.",
            ["field-async-scheduling"] = "Empty: vLLM decides.",
            ["field-mamba-cache-mode"] = "Empty: vLLM decides.",
            ["field-speculative-method"] = "Empty: vLLM decides.",
            ["field-speculative-num-tokens"] = "Default 1.", // the editor's value for a new model: ModelEditorSaveParityTests.Defaults
            ["field-image"] = "Empty: the node's default image.",
            ["field-thinking-off"] = ThinkingOff(),
            ["field-idle-stop-minutes"] = IdleNever(),
        });
    }

    [Fact]
    public void LlamaCpp_EveryHint_SaysTheDefaultTheSettingsAndTheArgumentsApply()
    {
        var settings = new LlamaCppSettings { ModelFile = "m/model.gguf" };
        var model = Model with { Runtime = RuntimeKind.LlamaCpp, LlamaCpp = settings };
        var args = LlamaCppArgsBuilder.Build(model, 1);
        foreach (string flag in new[] { "-ctk", "-ctv", "-t", "-b", "-ub", "--chat-template", "--chat-template-file", "--reasoning" })
        {
            Assert.Null(After(args, flag));
        }

        var embedding = LlamaCppArgsBuilder.Build(model with { LlamaCpp = settings with { Embedding = true } }, 1);
        Assert.Contains("--embedding", embedding);
        Assert.Null(After(embedding, "--pooling"));
        Assert.True((settings with { Embedding = true }).EmulatesDimensions);
        var node = NodeWithDefaultVersion(RuntimeKind.LlamaCpp);
        Assert.Null(settings.ExecutableVersion);
        Assert.Equal("v-default", LaunchSpecBuilder.ResolveExecutableVersion(model, node));

        Agree(RuntimeKind.LlamaCpp, new Dictionary<string, string>
        {
            ["field-llama-context"] = $"Default {N(settings.ContextSize)}.",
            ["field-llama-parallel"] = $"Default {After(args, "-np")}.",
            ["field-llama-gpu-layers"] = $"Default {After(args, "-ngl")}.",
            ["field-llama-ctk"] = "Empty: llama.cpp decides.",
            ["field-llama-ctv"] = "Empty: llama.cpp decides.",
            ["field-llama-flash"] = $"Default {After(args, "-fa")}.",
            ["field-llama-threads"] = "Empty: llama.cpp decides.",
            ["field-llama-batch"] = "Empty: llama.cpp decides.",
            ["field-llama-ubatch"] = "Empty: llama.cpp decides.",
            ["field-llama-pooling"] = "Empty: the GGUF's own.",
            ["field-llama-dimensions"] = "On by default for an embedding model.",
            ["field-llama-template"] = "Default: the GGUF's own.",
            ["field-llama-reasoning"] = $"Default {(settings.Reasoning is null ? "auto" : "?")}: llama.cpp decides.",
            ["field-llama-version"] = "Empty: the node's default.",
            ["field-thinking-off"] = ThinkingOff(),
            ["field-idle-stop-minutes"] = IdleNever(),
        });
        Assert.Equal(N(settings.Parallel), After(args, "-np"));
        Assert.Equal(N(settings.GpuLayers), After(args, "-ngl"));
        Assert.Equal(N(settings.ContextSize * settings.Parallel).Replace(",", "", StringComparison.Ordinal), After(args, "-c"));
    }

    [Fact]
    public void Mlx_EveryHint_SaysTheDefaultTheSettingsAndTheArgumentsApply()
    {
        var settings = new MlxSettings { ModelFolder = "m" };
        var model = Model with { Runtime = RuntimeKind.Mlx, Mlx = settings };
        var args = MlxArgsBuilder.Build(model);
        Assert.Null(After(args, "--kv-bits"));
        Assert.Null(After(args, "--max-tokens"));
        var draft = MlxArgsBuilder.Build(model with { Mlx = settings with { DraftModelFolder = "drafts/small" } });
        Assert.NotNull(After(draft, "--draft-model"));
        Assert.Null(After(draft, "--num-draft-tokens"));
        Assert.Equal("v-default", LaunchSpecBuilder.ResolveExecutableVersion(model, NodeWithDefaultVersion(RuntimeKind.Mlx)));

        Agree(RuntimeKind.Mlx, new Dictionary<string, string>
        {
            ["mlx-context"] = $"Default {N(settings.ContextSize)}.",
            ["mlx-parallel"] = $"Default {After(args, "--decode-concurrency")}.",
            ["mlx-kv-bits"] = "Default full precision.",
            ["mlx-prompt-cache"] = $"Default {N(settings.PromptCacheGiB)} GiB.",
            ["mlx-max-tokens"] = "Empty: mlx-lm decides.",
            ["mlx-draft-tokens"] = "Empty: mlx-lm decides.",
            ["mlx-version"] = "Empty: the node's default.",
            ["field-idle-stop-minutes"] = IdleNever(),
        });
        Assert.Equal(N(settings.Parallel), After(args, "--decode-concurrency"));
    }

    [Fact]
    public void Sglang_EveryHint_SaysTheDefaultTheDefinitionApplies()
    {
        Agree(RuntimeKind.Sglang, new Dictionary<string, string>
        {
            ["field-memory-budget"] = $"Default {N(Model.MemoryBudgetGiB)} GiB.",
            ["field-speculative-num-tokens"] = "Default 1.", // the editor's: ModelEditorSaveParityTests.Defaults
            ["field-thinking-off"] = ThinkingOff(),
            ["field-registry-username"] = "Empty: $oauthtoken.", // the editor's save: ModelEditorSaveParityTests.Defaults
            ["field-idle-stop-minutes"] = IdleNever(),
        });
    }

    [Fact]
    public void Nim_EveryHint_SaysTheDefaultTheDefinitionApplies()
    {
        Agree(RuntimeKind.Nim, new Dictionary<string, string>
        {
            ["field-memory-budget"] = $"Default {N(Model.MemoryBudgetGiB)} GiB.",
            ["field-registry-username"] = "Empty: $oauthtoken.", // the editor's save: ModelEditorSaveParityTests.Defaults
            ["field-idle-stop-minutes"] = IdleNever(),
        });
    }

    [Fact]
    public void TensorFold_EveryHint_SaysTheDefaultTheDefinitionAndTheArgumentsApply()
    {
        var model = Model with { Runtime = RuntimeKind.TensorFold, KvCacheDtype = "auto", Container = new ContainerRuntimeSettings { Image = "tf:1" } };
        var args = TensorFoldArgs.Build(model, 8000);

        Agree(RuntimeKind.TensorFold, new Dictionary<string, string>
        {
            ["field-memory-budget"] = $"Default {N(Model.MemoryBudgetGiB)} GiB.",
            ["field-tensorfold-context"] = $"Default {N(int.Parse(After(args, "--context")!, CultureInfo.InvariantCulture))}.",
            ["field-tensorfold-slots"] = "Default 4.", // the editor's value for a new TensorFold model: ModelEditorSaveParityTests.Defaults
            ["field-tensorfold-kv"] = $"Default {After(args, "--kv-cache")}.", // "auto" is sent as fp8
            ["field-registry-username"] = "Empty: $oauthtoken.",
            ["field-idle-stop-minutes"] = IdleNever(),
        });
    }

    [Fact]
    public void Basalt_EveryHint_SaysTheDefaultTheArgumentsApply()
    {
        var model = Model with { Runtime = RuntimeKind.Basalt, KvCacheDtype = "auto", Basalt = new BasaltSettings { ModelFile = "model.basalt" } };
        var args = BasaltArgs.Build(model, "8000");
        Assert.Null(After(args, "--kv"));
        Assert.Null(After(args, "--short-read"));
        Assert.Null(After(args, "--vision"));
        Assert.Null(After(args, "--reasoning-effort"));
        Assert.Null(After(args, "--spec"));

        Agree(RuntimeKind.Basalt, new Dictionary<string, string>
        {
            ["field-memory-budget"] = $"Default {N(Model.MemoryBudgetGiB)} GiB.",
            ["field-basalt-context"] = "Default 8,192.", // the editor's values for a new Basalt model: ModelEditorSaveParityTests.Defaults
            ["field-basalt-slots"] = "Default 1.",
            ["field-basalt-kv"] = "Default auto: Basalt decides.",
            ["field-basalt-short-read"] = "Empty: Basalt decides.",
            ["field-basalt-vision"] = "Default off.",
            ["field-basalt-reasoning-effort"] = "Empty: the template decides.",
            ["field-basalt-spec-depth"] = "Empty: the pack's drafter decides.",
            ["field-thinking-off"] = ThinkingOff(),
            ["field-registry-username"] = "Empty: $oauthtoken.",
            ["field-idle-stop-minutes"] = IdleNever(),
        });
    }
}
