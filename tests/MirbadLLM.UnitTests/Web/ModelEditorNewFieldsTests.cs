using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Multinode;
using MirbadLLM.UnitTests.Downloads.Fakes;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Pages;

#pragma warning disable CA1707 // MethodUnderTest_Scenario_ExpectedBehavior test naming style, used throughout this project.

namespace MirbadLLM.UnitTests.Web;

/// <summary>
/// The old editor shows none of the runtime-settings fields (thinking off, Basalt reasoning effort and draft depth, the
/// recipe image pin), but a save of any other field must keep them, for every runtime it edits.
/// </summary>
public sealed class ModelEditorNewFieldsTests : IDisposable
{
    private const string Pin = "sha256:1111111111111111111111111111111111111111111111111111111111111111";
    private const string Gpu0 = "GPU-fake-d000-0000-0000-000000000000";
    private const string MlxFolder = "Qwen3-0.6B-4bit";
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(30);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "ss-new-fields-" + Guid.NewGuid().ToString("N"));

    public ModelEditorNewFieldsTests()
    {
        // MLX reads its folder on load; the others never look.
        string dir = Path.Combine(_root, MlxFolder);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "config.json"), """
            {"architectures": ["Qwen3ForCausalLM"], "dtype": "bfloat16", "max_position_embeddings": 40960, "num_hidden_layers": 4,
             "num_attention_heads": 8, "num_key_value_heads": 8, "head_dim": 64}
            """);
        File.WriteAllBytes(Path.Combine(dir, "model.safetensors"), new byte[256 * 1024]);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private static CancellationToken Ct => Xunit.TestContext.Current.CancellationToken;

    private static ModelDefinition Base(string id) => new()
    {
        Id = id, ServedName = id, ModelPath = id, ThinkingOff = ThinkingOffMode.LowestEffort, AutoStart = false,
    };

    [Fact]
    public async Task VllmEdit_KeepsThinkingOff()
    {
        var saved = await EditServedNameAsync(Base("vl"), node: null);

        Assert.Equal(ThinkingOffMode.LowestEffort, saved.ThinkingOff);
    }

    [Theory]
    [InlineData(RuntimeKind.Sglang)]
    [InlineData(RuntimeKind.Nim)]
    [InlineData(RuntimeKind.TensorFold)]
    public async Task ContainerEdit_KeepsThinkingOff_AndTheImagePin(RuntimeKind runtime)
    {
        var model = Base("ct") with
        {
            Runtime = runtime, ToolCallParser = null, ReasoningParser = null,
            Container = new ContainerRuntimeSettings { Image = "example/runtime:1", PinnedImageId = Pin },
        };

        var saved = await EditServedNameAsync(model, node: null);

        Assert.Equal((ThinkingOffMode.LowestEffort, Pin), (saved.ThinkingOff, saved.Container?.PinnedImageId));
    }

    [Theory]
    [InlineData(LaunchDelivery.Container)]
    [InlineData(LaunchDelivery.Process)]
    public async Task BasaltEdit_KeepsThinkingOff_TheEffort_TheDraftDepth_AndTheImagePin(LaunchDelivery delivery)
    {
        bool container = delivery == LaunchDelivery.Container;
        var model = Base("bs") with
        {
            Runtime = RuntimeKind.Basalt, ToolCallParser = null, ReasoningParser = null, MaxModelLen = 8192, MaxNumSeqs = 4, KvCacheDtype = "auto",
            Basalt = new BasaltSettings
            {
                ModelFile = "pack.basalt", Delivery = delivery, ExecutableVersion = container ? null : "0.10.0", ReasoningEffort = "high", SpecDepth = 16,
            },
            Container = container ? new ContainerRuntimeSettings { Image = "example/basalt:0.10.0", PinnedImageId = Pin } : null,
        };

        var saved = await EditServedNameAsync(model, node: null);

        Assert.Equal(ThinkingOffMode.LowestEffort, saved.ThinkingOff);
        Assert.Equal(("high", 16, delivery), (saved.Basalt?.ReasoningEffort, saved.Basalt?.SpecDepth, saved.Basalt?.Delivery));
        Assert.Equal(container ? Pin : null, saved.Container?.PinnedImageId);
    }

    [Fact]
    public async Task LlamaCppEdit_KeepsThinkingOff()
    {
        var model = Base("lc") with
        {
            Runtime = RuntimeKind.LlamaCpp, ModelPath = "lc", ToolCallParser = null, ReasoningParser = null,
            Placement = new ModelPlacement("pc-office", [Gpu0], [0]),
            LlamaCpp = new LlamaCppSettings { ModelFile = "lc/model.gguf", Delivery = LaunchDelivery.Process },
        };
        var pc = new NodeCapabilities
        {
            Protocol = Protocol.Range,
            AgentVersion = "1.2.0",
            Os = new NodeOsInfo("windows", "Windows 11 Pro", "10.0.26300"),
            Arch = "amd64",
            Memory = new NodeMemoryInfo(MemoryModel.Discrete, 64),
            Features = [AgentFeatures.RuntimeLlamaCppProcess],
            Gpus = [new GpuCapability { Index = 0, Uuid = Gpu0, Name = "NVIDIA GeForce RTX 5060 Ti", MemoryTotalGiB = 16 }],
            Runtimes = [new RuntimeCapability { Kind = RuntimeKind.LlamaCpp, Delivery = LaunchDelivery.Process, Available = true }],
        };

        var saved = await EditServedNameAsync(model, ("pc-office", pc));

        Assert.Equal((ThinkingOffMode.LowestEffort, "lc/model.gguf"), (saved.ThinkingOff, saved.LlamaCpp?.ModelFile));
    }

    [Fact]
    public async Task MlxEdit_KeepsThinkingOff()
    {
        var model = Base("mx") with
        {
            Runtime = RuntimeKind.Mlx, ModelPath = MlxFolder, MemoryBudgetGiB = 2.5, ToolCallParser = null, ReasoningParser = null,
            Placement = new ModelPlacement("mac-mini"),
            Mlx = new MlxSettings { ModelFolder = MlxFolder, ContextSize = 16_384, Parallel = 2 },
        };
        var mac = new NodeCapabilities
        {
            Protocol = Protocol.Range,
            AgentVersion = "1.3.0",
            Os = new NodeOsInfo("macos", "macOS 15.5", "24.5"),
            Arch = "arm64",
            Memory = new NodeMemoryInfo(MemoryModel.Unified, 8),
            Features = [AgentFeatures.RuntimeMlxProcess],
            Gpus = [],
            Runtimes = [new RuntimeCapability { Kind = RuntimeKind.Mlx, Delivery = LaunchDelivery.Process, Available = true }],
        };

        var saved = await EditServedNameAsync(model, ("mac-mini", mac));

        Assert.Equal((ThinkingOffMode.LowestEffort, RuntimeKind.Mlx), (saved.ThinkingOff, saved.Runtime));
    }

    /// <summary>Opens <paramref name="model"/> in the editor, renames it, saves, and returns what the registry holds.</summary>
    private async Task<ModelDefinition> EditServedNameAsync(ModelDefinition model, (string Id, NodeCapabilities Capabilities)? node)
    {
        var registry = new FakeModelRegistry([model]);
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelRegistry>(registry);
        ctx.Services.AddSingleton<IModelRuntime>(new FakeModelRuntime());
        ctx.Services.AddSingleton<IMemoryProbe>(new FakeMemoryProbe(new MemorySnapshot(128, 64)));
        ctx.Services.AddSingleton(Options.Create(new MirbadLLMOptions()));
        ctx.Services.AddNodeSourcing(_root);
        ctx.Services.AddSingleton<IHuggingFaceDownloader>(new FakeHuggingFaceDownloader());
        ctx.Services.AddSingleton<IHuggingFaceRepoInspector>(new FakeHuggingFaceRepoInspector());
        if (node is { } n)
        {
            ctx.Services.AddSingleton<INodeRegistry>(new ListOnlyNodeRegistry(
                ListOnlyNodeRegistry.Node(n.Id) with { Approved = true, LastCapabilities = n.Capabilities }));
        }

        // No live refresh: it re-renders every 5 s and retires handler ids mid-test.
        var cut = ctx.Render<ModelEditor>(p => p.Add(x => x.Id, model.Id).Add(x => x.LiveRefreshInterval, TimeSpan.FromHours(1)));
        cut.WaitForElement("[data-testid=model-form]", Wait);
        cut.ChangeAt("[data-testid=field-served-name]", model.ServedName + "-renamed");
        cut.InvokeAsync(() => cut.Find("form").SubmitAsync()).GetAwaiter().GetResult();

        // A refused save shows its reason in the failure message instead of only the old name.
        cut.WaitForAssertion(() => Assert.Equal(
            model.ServedName + "-renamed",
            registry.GetAsync(model.Id, Ct).Result?.ServedName + string.Concat(cut.FindAll("[data-testid=save-error]").Select(e => " " + e.TextContent.Trim()))), Wait);
        return (await registry.GetAsync(model.Id, Ct))!;
    }
}
