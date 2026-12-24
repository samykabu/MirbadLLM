using System.Runtime.CompilerServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using Bunit;
using Bunit.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.UnitTests.Downloads.Fakes;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web.Components.Pages;

#pragma warning disable CA1707 // MethodUnderTest_Scenario_ExpectedBehavior test naming style, used throughout this project.

namespace MirbadLLM.UnitTests.Web;

/// <summary>
/// Save parity of the model editor (redesign option C, phase 5, contract 2 of BUILD-PHASE5.md). Per runtime an existing
/// model is opened in Settings, every field of that runtime is given a new value, Save is pressed, and the
/// <see cref="ModelDefinition"/> the editor hands to <see cref="IModelRegistry.UpsertAsync"/> is compared, as indented
/// JSON, with a fixture recorded on the editor as it was before the rebuild (<c>Fixtures/ModelEditorParity</c>). Add model
/// does the same through the wizard for every runtime it can create. A second test per runtime saves without a change and
/// expects the seeded definition back, so a field the form drops shows up.
/// <para>How a test reaches a field (a tab, a wizard step, a switch that shows it) lives only in <see cref="SettingsDriver"/>
/// and <see cref="WizardDriver"/>; fields are driven only by their <c>data-testid</c>. The rebuild changes a driver, never a
/// fixture. <c>PARITY_RECORD=1</c> writes the fixtures into the source tree instead of comparing.</para>
/// <para>The host is a fleet of three nodes with no agent (<see cref="ListOnlyNodeRegistry"/>): <c>dgx</c> (vLLM only),
/// <c>pc</c> (two equal discrete GPUs; vLLM, llama.cpp as a process, SGLang, NIM, TensorFold, Basalt in a container) and
/// <c>mac</c> (unified memory, MLX), so the Placement section with its keep-serving switch and GPU picker shows for every
/// runtime. Seeded models are stopped, so Save never opens the Apply dialog.</para>
/// </summary>
public sealed partial class ModelEditorSaveParityTests : IDisposable
{
    private const string Gpu0 = "GPU-parity-0000-0000-0000-000000000000";
    private const string Gpu1 = "GPU-parity-0001-0000-0000-000000000000";
    private static readonly string Digest1 = "sha256:" + new string('1', 64);
    private static readonly string Digest2 = "sha256:" + new string('a', 64);
    private static readonly string Digest3 = "sha256:" + new string('c', 64);

    /// <summary>The generous wait the editor tests use under a loaded full run and on the slower Linux runner.</summary>
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(30);

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly string _root = Path.Combine(Path.GetTempPath(), "mirbadllm-parity-" + Guid.NewGuid().ToString("N"));

    public ModelEditorSaveParityTests()
    {
        // The node's models root as the agent lists it: a safetensors checkpoint, a GGUF folder and a Basalt pack folder.
        foreach (string folder in new[] { "par-ckpt", "par-dl" })
        {
            Directory.CreateDirectory(Path.Combine(_root, folder));
            File.WriteAllText(Path.Combine(_root, folder, "config.json"), CheckpointConfig);
            File.WriteAllBytes(Path.Combine(_root, folder, "model.safetensors"), new byte[4096]);
        }

        Directory.CreateDirectory(Path.Combine(_root, "par-gguf"));
        File.WriteAllBytes(Path.Combine(_root, "par-gguf", "model-q4.gguf"), new byte[4096]);
        Directory.CreateDirectory(Path.Combine(_root, "par-gguf-dl"));
        Directory.CreateDirectory(Path.Combine(_root, "par-basalt"));
        File.WriteAllBytes(Path.Combine(_root, "par-basalt", "model.basalt"), new byte[4096]);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    public static TheoryData<RuntimeKind> Runtimes =>
    [
        RuntimeKind.Vllm, RuntimeKind.LlamaCpp, RuntimeKind.Mlx, RuntimeKind.Sglang, RuntimeKind.Nim, RuntimeKind.TensorFold, RuntimeKind.Basalt,
    ];

    // ================================================================ Settings

    [Theory]
    [MemberData(nameof(Runtimes))]
    public void Settings_EveryFieldGetsANewValue_SavesWhatTheOldEditorSaved(RuntimeKind runtime)
    {
        var seed = Seed(runtime);
        using var host = Host([seed]);
        var editor = new SettingsDriver(host.Open(seed.Id));

        FillSettings(runtime, editor);
        editor.Save();

        MatchFixture($"settings-{Key(runtime)}.json", ToJson(host.Registry.SingleSave()));
    }

    [Theory]
    [MemberData(nameof(Runtimes))]
    public void Settings_SaveWithoutAChange_WritesTheSeededDefinitionBack(RuntimeKind runtime)
    {
        var seed = Full(runtime);
        using var host = Host([seed]);
        var editor = new SettingsDriver(host.Open(seed.Id));

        editor.Save();

        Assert.Equal(ToJson(seed), ToJson(host.Registry.SingleSave()));
    }

    // ================================================================ Add model

    [Theory]
    [MemberData(nameof(Runtimes))]
    public void AddModel_FromAFolder_WithEveryInput_SavesWhatTheOldEditorSaved(RuntimeKind runtime)
    {
        using var host = Host([]);
        var wizard = new WizardDriver(host.Open(id: null));

        wizard.Set("field-node", runtime == RuntimeKind.Mlx ? "mac" : "pc");
        wizard.Choose($"placement-runtime-{Key(runtime)}");
        if (runtime != RuntimeKind.Mlx)
        {
            wizard.Switch($"placement-gpus-check-{Gpu0}", true);
        }

        if (runtime == RuntimeKind.LlamaCpp)
        {
            wizard.Switch($"placement-gpus-check-{Gpu1}", true);
        }

        wizard.Switch("field-keep-serving", true);

        if (runtime != RuntimeKind.Nim)
        {
            wizard.Choose("source-folder-tab");
            wizard.Set("field-source-folder", runtime switch
            {
                RuntimeKind.LlamaCpp => "par-gguf",
                RuntimeKind.Basalt => "par-basalt",
                _ => "par-ckpt",
            });
            if (runtime == RuntimeKind.LlamaCpp)
            {
                wizard.Set("field-gguf-file", "model-q4.gguf");
            }
        }

        wizard.Set("field-id", "new-" + Key(runtime));
        wizard.Set("field-served-name", "New " + Key(runtime));
        FillIdentity(runtime, wizard);
        FillRuntimeSettings(runtime, wizard, isNew: true);
        FillOnDemand(wizard);
        wizard.Save();

        MatchFixture($"new-{Key(runtime)}.json", ToJson(host.Registry.SingleSave()));
    }

    [Fact]
    public void AddModel_Vllm_FromADownload_SavesWhatTheOldEditorSaved()
    {
        using var host = Host([]);
        host.Downloader.OnStart = r => new DownloadStatus(r.Folder ?? "par-dl", r.RepoId, r.Revision, DownloadState.Completed, 4096, 4096, null, null);
        var wizard = new WizardDriver(host.Open(id: null));

        wizard.Set("field-node", "pc");
        wizard.Switch($"placement-gpus-check-{Gpu0}", true);
        wizard.Choose("source-download-tab");
        wizard.Set("field-repo-id", "org/par-dl");
        wizard.Set("field-revision", "main");
        wizard.Set("field-download-folder", "par-dl");
        wizard.Set("field-allow-patterns", "*.safetensors, *.json, tokenizer*");
        wizard.Click("start-download-button");
        wizard.WaitForValue("field-model-path", "par-dl"); // the finished download's folder is applied on the next poll
        wizard.Save();

        MatchFixture("new-vllm-download.json", ToJson(host.Registry.SingleSave()));
    }

    [Fact]
    public void AddModel_LlamaCpp_FromAGgufRepoVariantAndProjector_SavesWhatTheOldEditorSaved()
    {
        using var host = Host([]);
        host.Inspector.Seed("org/par-gguf", new RepoInspection("org/par-gguf", null, RepoFormat.Gguf, [],
            [
                new GgufVariant("Q8_0", [new RepoFile("m-Q8_0.gguf", 8_000_000_000)], 8_000_000_000),
                new GgufVariant("Q4_K_M", [new RepoFile("m-Q4_K_M.gguf", 4_000_000_000)], 4_000_000_000),
            ],
            [new RepoFile("mmproj-F16.gguf", 600_000_000)],
            [new RepoFile("config.json", 100)]));
        host.Downloader.OnStart = r => new DownloadStatus(r.Folder ?? "par-gguf-dl", r.RepoId, r.Revision, DownloadState.Completed, 4096, 4096, null, null);
        var wizard = new WizardDriver(host.Open(id: null));

        wizard.Set("field-node", "pc");
        wizard.Choose("placement-runtime-llamacpp");
        wizard.Switch($"placement-gpus-check-{Gpu0}", true);
        wizard.Choose("source-download-tab");
        wizard.Set("field-repo-id", "org/par-gguf");
        wizard.Click("inspect-repo-button");
        wizard.Choose("gguf-variant-q4-k-m-radio");
        wizard.Choose("gguf-projector-mmproj-f16-gguf");
        wizard.Set("field-download-folder", "par-gguf-dl");
        wizard.Click("start-download-button");
        wizard.WaitForValue("field-model-path", "par-gguf-dl");
        wizard.Save();

        MatchFixture("new-llamacpp-download.json", ToJson(host.Registry.SingleSave()));
    }

    [Fact]
    public void AddModel_Vllm_FromARecipeFile_SavesWhatTheOldEditorSaved()
    {
        using var host = Host([]);
        var wizard = new WizardDriver(host.Open(id: null));
        var recipe = new DeploymentRecipe(1, "Parity Recipe", "org/par-recipe", new string('b', 40), RuntimeKind.Vllm, Digest3, null,
            16_384, 8, "fp8", "auto", true, false, "hermes", "deepseek_r1", 8192);

        wizard.Set("field-node", "pc");
        wizard.Switch($"placement-gpus-check-{Gpu0}", true);
        wizard.Upload("field-recipe-file", JsonSerializer.SerializeToUtf8Bytes(recipe, BenchmarkStore.JsonOptions), "recipe.json");
        wizard.Click("apply-recipe");
        wizard.Save();

        // The recipe's model gets a generated id ("recipe-" and a new GUID), which is also its folder.
        MatchFixture("new-vllm-recipe.json", RecipeId().Replace(ToJson(host.Registry.SingleSave()), "recipe-<generated>"));
    }

    // ================================================================ the inputs

    /// <summary>Settings: a new value for every field of <paramref name="runtime"/>.</summary>
    private static void FillSettings(RuntimeKind runtime, EditorDriver editor)
    {
        editor.Switch("field-keep-serving", true);
        switch (runtime)
        {
            case RuntimeKind.LlamaCpp:
                // Two GPUs of any size: llama.cpp splits the layers by the per-GPU budgets, which must add up to the budget.
                editor.Switch($"placement-gpus-check-{Gpu1}", true);
                break;
            case RuntimeKind.Basalt:
                // One GPU per Basalt model: move it to the other card.
                editor.Switch($"placement-gpus-check-{Gpu0}", false);
                editor.Switch($"placement-gpus-check-{Gpu1}", true);
                break;
            case RuntimeKind.Mlx:
                break; // a unified node: no GPU to pick
            default:
                editor.Switch($"placement-gpus-check-{Gpu1}", true); // tensor parallel on two equal GPUs
                break;
        }

        editor.Set("field-served-name", "Parity " + Key(runtime) + " renamed");
        FillIdentity(runtime, editor);
        FillRuntimeSettings(runtime, editor, isNew: false);
        FillOnDemand(editor);
    }

    /// <summary>Identity, tags and sources (Settings and the wizard's Name and tags step).</summary>
    private static void FillIdentity(RuntimeKind runtime, EditorDriver editor)
    {
        if (ModelCapabilities.CanConfigureEffort(runtime))
        {
            editor.Set("field-reasoning-effort", "high");
        }

        if (ReasoningEffort.TakesTopLevelEffort(runtime))
        {
            editor.Set("field-thinking-off", "lowestEffort"); // phase 8: no old-editor field, the fixture key is written by hand
        }

        editor.Set("field-almanac-family", "Family B");
        editor.Set("field-advertised-context", "131072");

        // Tags: a built-in one off, another on, a custom one removed (Settings) and one added.
        editor.Click("tag-toggle-chat");
        editor.Click("tag-toggle-code");
        if (editor.Has("tag-remove-custom-a"))
        {
            editor.Click("tag-remove-custom-a");
        }

        editor.Set("field-tag-input", "custom-b");
        editor.Click("tag-add");

        if (runtime == RuntimeKind.Nim)
        {
            return; // NIM's image fetches its model: no model path and no source fields
        }

        editor.Set("field-model-path", "par-" + Key(runtime) + "-v2");
        editor.Set("field-source-repo", "org/par-v2");
        editor.Set("field-source-revision", "rev-b");
        editor.Set("field-source-patterns", "*.safetensors, *.json");

        // Extra checkpoints: Settings starts with two rows; remove the first, change the other, add one.
        if (editor.Has("remove-extra-source-1"))
        {
            editor.Click("remove-extra-source-1");
            editor.Set("extra-source-revision-1", "r2");
            editor.Set("extra-source-patterns-1", "*.gguf");
        }

        editor.Click("add-extra-source");
        int row = editor.Has("extra-source-repo-2") ? 2 : 1;
        editor.Set($"extra-source-repo-{row}", "org/extra-3");
        editor.Set($"extra-source-folder-{row}", "extra-3");
        editor.Set($"extra-source-revision-{row}", "r3");
        editor.Set($"extra-source-patterns-{row}", "*.txt");
    }

    /// <summary>The fields of the runtime's own sections.</summary>
    private static void FillRuntimeSettings(RuntimeKind runtime, EditorDriver editor, bool isNew)
    {
        switch (runtime)
        {
            case RuntimeKind.Vllm:
                editor.Set("field-memory-budget", "48.5");
                editor.Set("field-max-model-len", "custom");
                editor.Set("field-max-model-len-custom", "20000");
                editor.Set("field-max-num-seqs", "custom");
                editor.Set("field-max-num-seqs-custom", "24");
                editor.Set("field-max-num-batched-tokens", "8192");
                editor.Set("field-kv-cache-dtype", "auto");
                editor.Set("field-quantization", "fp8");
                editor.Set("field-tool-call-parser", "hermes");
                editor.Set("field-reasoning-parser", "deepseek_r1");
                editor.Set("field-cuda-graph-mode", "FULL");
                editor.Set("field-prefix-caching", "off");
                editor.Set("field-async-scheduling", "on");
                if (!isNew)
                {
                    editor.Set("field-mamba-cache-mode", "none"); // shown for a hybrid checkpoint or a stored mode only
                }

                editor.Set("field-compilation-config", """{"max_capture_size":512}""");
                editor.Switch("field-speculative-enabled", true);
                editor.Set("field-speculative-method", "ngram");
                editor.Set("field-speculative-num-tokens", "3");
                editor.Set("field-speculative-draft-model", "/models/draft-a");
                editor.Set("field-speculative-extra", """{"prompt_lookup_max":4}""");
                editor.Set("field-image", "repo/vllm:b");
                editor.Set("field-image-digest", Digest2);
                editor.Set("field-extra-args", "--disable-log-requests\n--enable-chunked-prefill");
                editor.Switch("field-autostart", true);
                break;

            case RuntimeKind.LlamaCpp:
                if (!isNew)
                {
                    editor.Set("field-gguf-file", "model-q8.gguf");
                }

                editor.Set("field-memory-budget", "48.5");
                editor.Set("placement-gpus-budget-0", "20");
                editor.Set("placement-gpus-budget-1", "28.5");
                editor.Set("field-llama-context", "16384");
                editor.Set("field-llama-parallel", "2");
                editor.Set("field-llama-gpu-layers", "40");
                editor.Set("field-llama-flash", "on");
                editor.Set("field-llama-ctk", "q8_0");
                editor.Set("field-llama-ctv", "q4_0");
                editor.Set("field-llama-batch", "1024");
                editor.Set("field-llama-ubatch", "256");
                editor.Set("field-llama-threads", "8");
                editor.Set("field-llama-template", "builtin");
                editor.Set("field-llama-template-name", "llama3");
                editor.Set("field-llama-reasoning", "off");
                editor.Switch("field-llama-embedding", true); // the embedding fields show; batch is then off
                editor.Set("field-llama-pooling", "mean");
                editor.Switch("field-llama-dimensions", false);
                editor.Set("field-llama-version", "b11400");
                editor.Set("field-llama-draft", "drafts/small.gguf");
                editor.Set("field-llama-extra-args", "--mlock");
                editor.Switch("field-llama-autostart", true);
                break;

            case RuntimeKind.Mlx:
                editor.Set("field-memory-budget", "12.5");
                editor.Set("mlx-context", "16384");
                editor.Set("mlx-parallel", "8");
                editor.Set("mlx-prompt-cache", "1.5");
                editor.Set("mlx-max-tokens", "2048");
                editor.Set("mlx-kv-bits", "8");
                editor.Set("mlx-chat-template-args", """{"enable_thinking": false}""");
                editor.Switch("mlx-trust-remote-code", true);
                editor.Set("mlx-draft-model", "drafts/mlx-small");
                editor.Set("mlx-draft-tokens", "4");
                editor.Set("mlx-adapter", "adapters/a1");
                editor.Set("mlx-version", "0.31.0");
                editor.Set("mlx-extra-args", "--temp 0.7\n--top-p 0.9");
                editor.Switch("mlx-autostart", true);
                break;

            default:
                FillContainer(runtime, editor);
                break;
        }
    }

    /// <summary>SGLang, NIM, TensorFold and Basalt: the shared container section and each one's own fields.</summary>
    private static void FillContainer(RuntimeKind runtime, EditorDriver editor)
    {
        editor.Set("field-memory-budget", "48.5");
        switch (runtime)
        {
            case RuntimeKind.Basalt:
                editor.Set("field-basalt-pack", "model-v2.basalt");
                editor.Set("field-basalt-context", "16384");
                editor.Set("field-basalt-slots", "2");
                editor.Set("field-basalt-kv", "fp8");
                editor.Set("field-basalt-short-read", "32");
                editor.Set("field-basalt-vision", "dynamic");
                editor.Set("field-basalt-reasoning-effort", "high"); // phase 8: written into the fixtures by hand
                editor.Set("field-basalt-spec-depth", "8");
                break;
            case RuntimeKind.TensorFold:
                editor.Set("field-tensorfold-context", "65536");
                editor.Set("field-tensorfold-slots", "8");
                editor.Set("field-tensorfold-kv", "bf16");
                editor.Switch("field-speculative-enabled", true);
                editor.Set("field-speculative-method", "dflash2");
                editor.Set("field-speculative-draft-model", "/models/tf-draft");
                break;
            case RuntimeKind.Sglang:
                editor.Switch("field-speculative-enabled", true);
                editor.Set("field-speculative-method", "EAGLE3");
                editor.Set("field-speculative-num-tokens", "4");
                editor.Set("field-speculative-draft-model", "/models/draft-sg");
                break;
        }

        string image = runtime switch
        {
            RuntimeKind.Nim => "nvcr.io/nim/meta/llama-3.1-8b-instruct:1.1",
            RuntimeKind.TensorFold => "ghcr.io/parity/tensorfold:2",
            RuntimeKind.Basalt => "ghcr.io/parity/basalt:2",
            _ => "lmsysorg/sglang:v2",
        };
        editor.Set("field-image", image);
        editor.Set("field-image-digest", Digest2);
        if (runtime != RuntimeKind.Basalt)
        {
            editor.Set("field-extra-args", "--log-level debug\n--trust-remote-code");
        }

        editor.Set("field-container-env", "HF_HOME=/cache\nLOG_LEVEL=debug");
        editor.Set("field-container-secret-env", "HF_TOKEN=hf token");
        editor.Set("field-registry-token", "registry token");
        editor.Set("field-registry-username", "parity-bot");
        editor.Switch("field-autostart", true);
    }

    /// <summary>On demand: start on request, stop after idle, may be stopped to make room.</summary>
    private static void FillOnDemand(EditorDriver editor)
    {
        editor.Switch("field-start-on-request", true);
        editor.Set("field-idle-stop-minutes", "45");
        editor.Switch("field-stop-to-make-room", true);
    }

    // ================================================================ the seeded models

    private static string Key(RuntimeKind runtime) => runtime switch
    {
        RuntimeKind.Vllm => "vllm",
        RuntimeKind.LlamaCpp => "llamacpp",
        RuntimeKind.Mlx => "mlx",
        RuntimeKind.Sglang => "sglang",
        RuntimeKind.Nim => "nim",
        RuntimeKind.TensorFold => "tensorfold",
        _ => "basalt",
    };

    private static JsonFields Fields(string json) => JsonFields.Parse(json);

    /// <summary>A stored model of <paramref name="runtime"/> with most settings set and every switch off.</summary>
    private static ModelDefinition Seed(RuntimeKind runtime)
    {
        string id = "par-" + Key(runtime);
        var model = new ModelDefinition
        {
            Id = id,
            ServedName = "Parity " + Key(runtime),
            ModelPath = id,
            Runtime = runtime,
            AlmanacFamily = "Family A",
            DefaultReasoningEffort = ModelCapabilities.CanConfigureEffort(runtime) ? "low" : null,
            AdvertisedContext = 65_536,
            Tags = ["chat", "custom-a"],
            Sources =
            [
                new ModelSource("org/par", id, "rev-a", ["*.json"]),
                new ModelSource("org/extra-1", "extra-1", "r1", ["*.bin"]),
                new ModelSource("org/extra-2", "extra-2"),
            ],
            Placement = runtime == RuntimeKind.Mlx ? new ModelPlacement("mac") : new ModelPlacement("pc", [Gpu0], [0]),
            MemoryBudgetGiB = 40,
            IdleStopMinutes = 30,
        };

        return runtime switch
        {
            RuntimeKind.Vllm => model with
            {
                KvCacheDtype = "fp8",
                MaxModelLen = 65_536,
                MaxNumSeqs = 16,
                MaxNumBatchedTokens = 4096,
                MambaCacheMode = "align",
                CompilationConfig = Fields("""{"mode":3}"""),
                Image = "repo/vllm:a",
                ImageDigest = Digest1,
                ExtraArgs = ["--enable-chunked-prefill"],
            },
            RuntimeKind.LlamaCpp => model with
            {
                ToolCallParser = null,
                ReasoningParser = null,
                LlamaCpp = new LlamaCppSettings { ModelFile = id + "/model-q4.gguf", Delivery = LaunchDelivery.Process },
            },
            RuntimeKind.Mlx => model with
            {
                ToolCallParser = null,
                ReasoningParser = null,
                Mlx = new MlxSettings { ModelFolder = id },
            },
            RuntimeKind.Sglang => Container(model, "lmsysorg/sglang:v1", ["--mem-fraction-static", "0.8"]),
            RuntimeKind.Nim => Container(model, "nvcr.io/nim/meta/llama-3.1-8b-instruct:1.0", []) with
            {
                Container = Container(model, "nvcr.io/nim/meta/llama-3.1-8b-instruct:1.0", []).Container! with
                {
                    SecretEnv = new Dictionary<string, string> { ["NGC_API_KEY"] = "ngc key" },
                    RegistryLogin = new ContainerRegistryLogin("nvcr.io", "$oauthtoken", "ngc key"),
                },
            },
            RuntimeKind.TensorFold => Container(model, "ghcr.io/parity/tensorfold:1", []) with { MaxModelLen = 32_768, MaxNumSeqs = 4, KvCacheDtype = "fp8" },
            _ => Container(model, "ghcr.io/parity/basalt:1", []) with
            {
                MaxModelLen = 8192,
                MaxNumSeqs = 1,
                KvCacheDtype = "auto",
                Basalt = new BasaltSettings { ModelFile = "model.basalt", Delivery = LaunchDelivery.Container },
            },
        };
    }

    private static ModelDefinition Container(ModelDefinition model, string image, IReadOnlyList<string> extraArgs) => model with
    {
        ToolCallParser = null,
        ReasoningParser = null,
        Container = new ContainerRuntimeSettings
        {
            Image = image,
            ImageDigest = Digest1,
            Env = new Dictionary<string, string> { ["LOG_LEVEL"] = "info" },
            ExtraArgs = extraArgs,
        },
    };

    /// <summary><see cref="Seed"/> with every switch on and every optional setting of the runtime filled.</summary>
    private static ModelDefinition Full(RuntimeKind runtime)
    {
        var model = Seed(runtime) with { AutoStart = true, StartOnRequest = true, StopToMakeRoom = true, KeepServingDuringJobs = true,
            InstallRecipeId = "recipe-parity", HostMemoryBudgetGiB = 12 }; // two members with no field: kept from the stored model
        var full = runtime switch
        {
            RuntimeKind.Vllm => model with
            {
                Quantization = "fp8",
                CudaGraphMode = "PIECEWISE",
                AsyncScheduling = true,
                Speculative = SpeculativeDecoding.FromFields(Fields("""{"method":"mtp","num_speculative_tokens":2,"model":"/models/draft-a","moe_backend":"triton"}""")),
            },
            RuntimeKind.LlamaCpp => model with
            {
                Placement = new ModelPlacement("pc", [Gpu0, Gpu1], [0, 1]),
                MemoryBudgetGiB = 48.5,
                LlamaCpp = model.LlamaCpp! with
                {
                    ProjectorFile = "par-llamacpp/mmproj.gguf",
                    SplitMode = LlamaCppSplitMode.Layer, // no field: kept from the stored model
                    DraftModelFile = "drafts/small.gguf",
                    ContextSize = 16_384,
                    Parallel = 2,
                    GpuLayers = 40,
                    FlashAttention = true,
                    CacheTypeK = "q8_0",
                    CacheTypeV = "q8_0",
                    BatchSize = 1024,
                    MicroBatchSize = 256,
                    ChatTemplate = "builtin:chatml",
                    Reasoning = false,
                    Threads = 8,
                    GpuBudgetsGiB = [20, 28.5],
                    ExecutableVersion = "b11400",
                    ExtraArgs = ["--mlock"],
                },
            },
            RuntimeKind.Mlx => model with
            {
                Mlx = model.Mlx! with
                {
                    ContextSize = 16_384,
                    Parallel = 2,
                    PromptCacheGiB = 1.5,
                    MaxTokens = 2048,
                    KvBits = 8,
                    ChatTemplateArgs = """{"enable_thinking": false}""",
                    TrustRemoteCode = true,
                    DraftModelFolder = "drafts/mlx-small",
                    NumDraftTokens = 4,
                    AdapterFolder = "adapters/a1",
                    ExecutableVersion = "0.32.2",
                    ExtraArgs = ["--temp", "0.7"],
                },
            },
            RuntimeKind.Sglang => model with
            {
                Speculative = new SpeculativeDecoding("EAGLE3", 4) { DraftModel = "/models/draft-sg" },
                Container = model.Container! with
                {
                    SecretEnv = new Dictionary<string, string> { ["HF_TOKEN"] = "hf token" },
                    RegistryLogin = new ContainerRegistryLogin("docker.io", "parity-bot", "registry token"),
                },
            },
            RuntimeKind.TensorFold => model with { Speculative = new SpeculativeDecoding("dflash2", 0) { DraftModel = "/models/tf-draft" } },
            RuntimeKind.Basalt => model with { Basalt = model.Basalt! with { ShortRead = 32, Vision = "cpu", ReasoningEffort = "medium", SpecDepth = 4 } },
            _ => model,
        };

        // Phase 8: what a request that turns thinking off sends, where the runtime takes it, and the recipe refresh's pin on
        // every container image (never typed; the save keeps it while the image stays).
        if (ReasoningEffort.TakesTopLevelEffort(runtime))
        {
            full = full with { ThinkingOff = ThinkingOffMode.LowestEffort };
        }

        return full.Container is { } container ? full with { Container = container with { PinnedImageId = PinnedId } } : full;
    }

    private const string PinnedId = "sha256:bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

    private const string CheckpointConfig = """
        {
          "architectures": ["LlamaForCausalLM"],
          "model_type": "llama",
          "hidden_size": 1024,
          "num_hidden_layers": 4,
          "num_attention_heads": 8,
          "num_key_value_heads": 2,
          "max_position_embeddings": 32768,
          "torch_dtype": "bfloat16"
        }
        """;

    // ================================================================ fixtures

    private static string ToJson(ModelDefinition model) => JsonSerializer.Serialize(model, Json).ReplaceLineEndings("\n") + "\n";

    /// <summary>
    /// Compares <paramref name="actual"/> with the fixture copied next to the test assembly; with <c>PARITY_RECORD=1</c> writes
    /// it into the source tree instead (then commit it and build again).
    /// </summary>
    private static void MatchFixture(string name, string actual, [CallerFilePath] string sourceFile = "")
    {
        if (Environment.GetEnvironmentVariable("PARITY_RECORD") == "1")
        {
            string dir = Path.Combine(Path.GetDirectoryName(sourceFile)!, "Fixtures", "ModelEditorParity");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, name), actual);
            return;
        }

        string path = Path.Combine(AppContext.BaseDirectory, "Web", "Fixtures", "ModelEditorParity", name);
        Assert.True(File.Exists(path), $"No fixture {path}: record it on the old editor with PARITY_RECORD=1.");
        Assert.Equal(File.ReadAllText(path).ReplaceLineEndings("\n"), actual);
    }

    [GeneratedRegex("recipe-[0-9a-f]{32}")]
    private static partial Regex RecipeId();

    // ================================================================ the host

    private ParityHost Host(IReadOnlyList<ModelDefinition> models) => new(_root, models);

    private static NodeRecord PcNode() => ListOnlyNodeRegistry.Node("pc") with
    {
        Approved = true,
        DefaultVllmImage = "registry.lan/vllm:pc",
        DefaultVllmImageDigest = Digest3,
        LastCapabilities = new NodeCapabilities
        {
            Protocol = Protocol.Range,
            AgentVersion = "1.2.0",
            Os = new NodeOsInfo("linux", "Ubuntu 24.04", "6.8"),
            Arch = "amd64",
            Memory = new NodeMemoryInfo(MemoryModel.Discrete, 64),
            Features = [AgentFeatures.GpuSelectionUuids],
            Gpus =
            [
                new GpuCapability { Index = 0, Uuid = Gpu0, Name = "NVIDIA RTX PRO 6000", MemoryTotalGiB = 96 },
                new GpuCapability { Index = 1, Uuid = Gpu1, Name = "NVIDIA RTX PRO 6000", MemoryTotalGiB = 96 },
            ],
            Runtimes =
            [
                new RuntimeCapability { Kind = RuntimeKind.Vllm, Delivery = LaunchDelivery.Container, Available = true },
                new RuntimeCapability
                {
                    Kind = RuntimeKind.LlamaCpp,
                    Delivery = LaunchDelivery.Process,
                    Available = true,
                    Versions = [new RuntimeVersion("b11476", "13.0", Verified: true, Default: true), new RuntimeVersion("b11400", "13.0", Verified: true)],
                },
                new RuntimeCapability { Kind = RuntimeKind.Sglang, Delivery = LaunchDelivery.Container, Available = true },
                new RuntimeCapability { Kind = RuntimeKind.Nim, Delivery = LaunchDelivery.Container, Available = true },
                new RuntimeCapability { Kind = RuntimeKind.TensorFold, Delivery = LaunchDelivery.Container, Available = true },
                new RuntimeCapability { Kind = RuntimeKind.Basalt, Delivery = LaunchDelivery.Container, Available = true },
            ],
        },
    };

    private static NodeRecord MacNode() => ListOnlyNodeRegistry.Node("mac") with
    {
        Approved = true,
        LastCapabilities = new NodeCapabilities
        {
            Protocol = Protocol.Range,
            AgentVersion = "1.2.0",
            Os = new NodeOsInfo("macos", "macOS 15", "24.0"),
            Arch = "arm64",
            Memory = new NodeMemoryInfo(MemoryModel.Unified, 64),
            Runtimes =
            [
                new RuntimeCapability
                {
                    Kind = RuntimeKind.Mlx,
                    Delivery = LaunchDelivery.Process,
                    Available = true,
                    Versions = [new RuntimeVersion("0.32.2", null, Verified: true, Default: true), new RuntimeVersion("0.31.0", null, Verified: true)],
                },
            ],
        },
    };

    /// <summary>The editor's services over the three-node fleet, with a registry that records every write.</summary>
    private sealed class ParityHost : IDisposable
    {
        private readonly BunitContext _ctx = new();

        public ParityHost(string root, IReadOnlyList<ModelDefinition> models)
        {
            Registry = new RecordingRegistry(models);
            _ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            _ctx.Services.AddSingleton<IModelRegistry>(Registry);
            _ctx.Services.AddSingleton<IModelRuntime>(new FakeModelRuntime()); // every model stopped: Save never asks to restart
            _ctx.Services.AddSingleton<IMemoryProbe>(new FakeMemoryProbe(new MemorySnapshot(128, 64)));
            _ctx.Services.AddSingleton(Options.Create(new MirbadLLMOptions()));
            _ctx.Services.AddNodeSourcing(root);
            _ctx.Services.AddSingleton<IHuggingFaceDownloader>(Downloader);
            _ctx.Services.AddSingleton<IHuggingFaceRepoInspector>(Inspector);
            _ctx.Services.AddSingleton<INodeRegistry>(new ListOnlyNodeRegistry(ListOnlyNodeRegistry.Node("dgx") with { Approved = true }, PcNode(), MacNode()));
        }

        public RecordingRegistry Registry { get; }

        public FakeHuggingFaceDownloader Downloader { get; } = new();

        public FakeHuggingFaceRepoInspector Inspector { get; } = new();

        /// <summary>Settings of <paramref name="id"/>, or Add model when null, once the form and the Placement section are drawn.</summary>
        public IRenderedComponent<ModelEditor> Open(string? id)
        {
            var cut = _ctx.Render<ModelEditor>(p =>
            {
                p.Add(x => x.LiveRefreshInterval, TimeSpan.FromHours(1));
                if (id is not null)
                {
                    p.Add(x => x.Id, id);
                }
            });
            cut.WaitForElement("[data-testid=model-form]", Wait);
            cut.WaitForElement("[data-testid=placement-section]", Wait);
            return cut;
        }

        public void Dispose() => _ctx.Dispose();
    }

    /// <summary>The registry the editor writes to: every <see cref="UpsertAsync"/> argument is kept as the editor sent it.</summary>
    private sealed class RecordingRegistry(IEnumerable<ModelDefinition> seed) : IModelRegistry
    {
        private readonly FakeModelRegistry _inner = new(seed);

        public List<ModelDefinition> Saves { get; } = [];

        public ModelDefinition SingleSave() => Assert.Single(Saves);

        public Task<IReadOnlyList<ModelDefinition>> ListAsync(CancellationToken ct = default) => _inner.ListAsync(ct);

        public Task<ModelDefinition?> GetAsync(string id, CancellationToken ct = default) => _inner.GetAsync(id, ct);

        public async Task UpsertAsync(ModelDefinition model, CancellationToken ct = default)
        {
            await _inner.UpsertAsync(model, ct);
            Saves.Add(model);
        }

        public Task<bool> DeleteAsync(string id, CancellationToken ct = default) => _inner.DeleteAsync(id, ct);
    }

    // ================================================================ the drivers

    /// <summary>
    /// Drives the editor's fields by their <c>data-testid</c> only. <see cref="Reach"/> is the one place that knows how a field
    /// is brought into view; everything else is the same on every screen.
    /// </summary>
    private abstract class EditorDriver(IRenderedComponent<ModelEditor> cut)
    {
        protected IRenderedComponent<ModelEditor> Cut { get; } = cut;

        protected static string Sel(string testId) => $"[data-testid=\"{testId}\"]";

        /// <summary>Brings the field into view (a tab, a step); the field may not be drawn yet when this is called.</summary>
        protected abstract void Reach(string testId);

        /// <summary>True when the element is drawn (a row, a button that only some states show).</summary>
        public bool Has(string testId) => Cut.FindAll(Sel(testId)).Count > 0;

        /// <summary>Types or picks <paramref name="value"/>: a text, number, select or text area, on change or as typed.</summary>
        public void Set(string testId, string value)
        {
            var element = Visible(testId);
            if (element.HasAttribute("blazor:oninput") && !element.HasAttribute("blazor:onchange"))
            {
                Raise(testId, e => e.InputAsync(new ChangeEventArgs { Value = value }));
            }
            else
            {
                Cut.ChangeAt(Sel(testId), value);
            }
        }

        /// <summary>Turns a switch or check box on or off.</summary>
        public void Switch(string testId, bool on)
        {
            var element = Visible(testId);
            if (element.GetAttribute("role") == "switch" && element.TagName == "BUTTON")
            {
                // Option C draws an on/off setting as a switch button (changes.md 3, new 6): press it when it differs.
                if (element.GetAttribute("aria-checked") != (on ? "true" : "false"))
                {
                    Cut.ClickAt(Sel(testId));
                }
            }
            else
            {
                Cut.ChangeAt(Sel(testId), on);
            }
        }

        /// <summary>Picks a radio option: the radio itself, or the one inside the labelled option.</summary>
        public void Choose(string testId)
        {
            string radio = $"input[type=radio]{Sel(testId)}, {Sel(testId)} input[type=radio]";
            Reach(testId);
            Cut.WaitForElement(radio, Wait);
            Cut.ChangeAt(radio, "on");
        }

        public void Click(string testId)
        {
            Visible(testId);
            Cut.ClickAt(Sel(testId));
        }

        /// <summary>Uploads a file through the <see cref="InputFile"/> that carries <paramref name="testId"/>.</summary>
        public void Upload(string testId, byte[] content, string fileName)
        {
            Visible(testId);
            var input = Cut.FindComponents<InputFile>().Single(c => c.Find("input").GetAttribute("data-testid") == testId);
            input.UploadFiles(InputFileContent.CreateFromBinary(content, fileName));
        }

        /// <summary>Waits until the field shows <paramref name="value"/> (a value the page fills in by itself).</summary>
        public void WaitForValue(string testId, string value) =>
            Cut.WaitForAssertion(() => Assert.Equal(value, Cut.Find(Sel(testId)).GetAttribute("value")), Wait);

        /// <summary>Presses Save (Add model on the wizard) and checks that the editor wrote the model.</summary>
        public abstract void Save();

        protected void Submit()
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    Cut.InvokeAsync(() => Cut.Find("form").SubmitAsync()).GetAwaiter().GetResult();
                    break;
                }
                catch (UnknownEventHandlerIdException) when (attempt < 5)
                {
                    // A render retired the handler id first; nothing was delivered.
                }
            }

            string refused = string.Join(" | ", Cut.FindAll("[data-testid=save-error], [data-testid=wizard-next-hint], .validation-message")
                .Select(e => e.TextContent.Trim()));
            Assert.True(Cut.Services.GetRequiredService<IModelRegistry>() is RecordingRegistry { Saves.Count: > 0 }, "Nothing was saved: " + refused);
        }

        private IElement Visible(string testId)
        {
            Reach(testId);
            var element = Cut.WaitForElement(Sel(testId), Wait);
            Assert.True(element.Closest("[hidden]") is null, $"{testId} is drawn but hidden: the driver did not bring it into view.");
            return element;
        }

        private void Raise(string testId, Func<IElement, Task> raise)
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    Task handler = Task.CompletedTask;
                    Cut.InvokeAsync(() => { handler = raise(Cut.Find(Sel(testId))); }).GetAwaiter().GetResult();
                    handler.WaitAsync(Wait).GetAwaiter().GetResult();
                    return;
                }
                catch (UnknownEventHandlerIdException) when (attempt < 5)
                {
                    // A render retired the handler id first; nothing was delivered.
                }
            }
        }
    }

    /// <summary>Settings: three tabs (Where and what, How it runs, Server and lifecycle); the driver opens the field's tab.</summary>
    private sealed class SettingsDriver(IRenderedComponent<ModelEditor> cut) : EditorDriver(cut)
    {
        protected override void Reach(string testId)
        {
            // Every tab is drawn and only the selected one shown: the field's tab is the panel around it.
            if (Cut.FindAll(Sel(testId)) is [var first, ..] && first.Closest("[data-settings-tab]")?.GetAttribute("data-settings-tab") is { } tab &&
                Cut.Find($"[data-testid=settings-tab-{tab}]").GetAttribute("aria-selected") != "true")
            {
                Cut.ClickAt($"[data-testid=settings-tab-{tab}]");
            }
        }

        public override void Save() => Submit();
    }

    /// <summary>Add model: each field sits in a step; the driver walks to it with Next (or the stepper for an earlier step).</summary>
    private sealed class WizardDriver(IRenderedComponent<ModelEditor> cut) : EditorDriver(cut)
    {
        /// <summary>
        /// As <see cref="EditorDriver.Set"/>, except the node: option C's Add model draws the nodes as cards
        /// (changes.md 3, new 13), so picking one presses its card.
        /// </summary>
        public new void Set(string testId, string value)
        {
            if (testId == "field-node" && Cut.FindAll($"button{Sel($"node-option-{value}")}").Count > 0)
            {
                Choose($"node-option-{value}");
                return;
            }

            base.Set(testId, value);
        }

        /// <summary>
        /// As <see cref="EditorDriver.Choose"/>, except an option card (a pressed button in option C: runtime, node,
        /// checkpoint source), which is pressed when it is not already.
        /// </summary>
        public new void Choose(string testId)
        {
            Reach(testId);
            if (Cut.WaitForElement(Sel(testId), Wait) is { TagName: "BUTTON" } card)
            {
                if (card.GetAttribute("aria-pressed") != "true")
                {
                    Cut.ClickAt(Sel(testId));
                }

                return;
            }

            base.Choose(testId);
        }

        protected override void Reach(string testId)
        {
            // The recipe file is drawn only once its source card is chosen (changes.md 3, B 23).
            if (testId == "field-recipe-file" && Cut.FindAll(Sel(testId)).Count == 0)
            {
                Choose("source-recipe-tab");
            }

            // Every step is drawn and only the current one shown: the field's step is the section around it.
            if (Cut.FindAll(Sel(testId)) is [var first, ..] && first.Closest("[data-wizard-step]")?.GetAttribute("data-wizard-step") is { } step)
            {
                GoTo(step);
            }
        }

        public override void Save()
        {
            GoTo("review");
            Submit();
        }

        private string Current() => Cut.Find("[data-testid^='wizard-step-'][aria-current=step]").GetAttribute("data-testid")!["wizard-step-".Length..];

        private void GoTo(string step)
        {
            for (int moves = 0; moves < 8; moves++)
            {
                string current = Current();
                if (current == step)
                {
                    return;
                }

                var order = Cut.FindAll("[data-testid^='wizard-step-']").Select(b => b.GetAttribute("data-testid")!["wizard-step-".Length..]).ToList();
                Cut.ClickAt(order.IndexOf(step) > order.IndexOf(current) ? "[data-testid=wizard-next]" : $"[data-testid=wizard-step-{step}]");
                if (Current() == current)
                {
                    string hint = Cut.FindAll("[data-testid=wizard-next-hint]") is [var h, ..] ? h.TextContent.Trim() : "no hint";
                    Assert.Fail($"The wizard stayed on {current} on the way to {step}: {hint}");
                }
            }

            Assert.Fail($"The wizard did not reach {step}.");
        }
    }
}
