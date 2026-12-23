using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.UnitTests.Downloads.Fakes;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web.Components.Pages;

#pragma warning disable CA1707 // underscore test names

namespace MirbadLLM.UnitTests.Web;

/// <summary>
/// Add model rebuilt on option C (phase 5 wave 3; redesign changes.md 3, B 21 to 24 and new 12 to 18): the stepper and
/// the Plan card, the recipe as a source of its own, a failed download open with Copy, Add landing on the model, Add and
/// start, a refused Add that names its step, and the node chosen when Add model is opened from it.
/// </summary>
public sealed class ModelEditorNewCTests : IDisposable
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "mirbad-new-c-" + Guid.NewGuid().ToString("N"));

    public ModelEditorNewCTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private BunitContext Context(FakeModelRegistry registry, FakeModelRuntime? runtime = null, FakeHuggingFaceDownloader? downloader = null, INodeRegistry? nodes = null)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelRegistry>(registry);
        ctx.Services.AddSingleton<IModelRuntime>(runtime ?? new FakeModelRuntime());
        ctx.Services.AddSingleton<IMemoryProbe>(new FakeMemoryProbe(new MemorySnapshot(128, 64)));
        ctx.Services.AddSingleton(Options.Create(new MirbadLLMOptions()));
        ctx.Services.AddNodeSourcing(_root);
        ctx.Services.AddSingleton<IHuggingFaceDownloader>(downloader ?? new FakeHuggingFaceDownloader());
        ctx.Services.AddSingleton<IHuggingFaceRepoInspector>(new FakeHuggingFaceRepoInspector());
        if (nodes is not null)
        {
            ctx.Services.AddSingleton(nodes);
        }

        return ctx;
    }

    private static List<string> Steps(IRenderedComponent<ModelEditor> cut) =>
        [.. cut.FindAll("[data-testid=wizard-steps] button").Select(b => b.GetAttribute("data-testid")!["wizard-step-".Length..])];

    private static string Text(IRenderedComponent<ModelEditor> cut, string testId) =>
        System.Text.RegularExpressions.Regex.Replace(cut.Find($"[data-testid={testId}]").TextContent, @"\s+", " ").Trim();

    private static string Current(IRenderedComponent<ModelEditor> cut) =>
        cut.Find("[data-testid^='wizard-step-'][aria-current=step]").GetAttribute("data-testid")!["wizard-step-".Length..];

    /// <summary>A vLLM model on the one node, with a checkpoint, an id and a served name: every step can be reached.</summary>
    private static void FillTheDraft(IRenderedComponent<ModelEditor> cut)
    {
        cut.Find("[data-testid=field-model-path]").Change("checkpoints/m1");
        cut.Find("[data-testid=field-id]").Change("m1");
        cut.Find("[data-testid=field-served-name]").Change("M1");
    }

    private static void NextUntil(IRenderedComponent<ModelEditor> cut, string step)
    {
        for (int i = 0; i < 6 && Current(cut) != step; i++)
        {
            cut.ClickAt("[data-testid=wizard-next]");
        }

        Assert.Equal(step, Current(cut));
    }

    [Fact]
    public void Stepper_And_PlanCard_SayWhatIsDecided_AndTheFitCheckWaitsForTheCheckpoint()
    {
        using var ctx = Context(new FakeModelRegistry());
        var cut = ctx.Render<ModelEditor>();

        // A fleet of one with only vLLM: nothing to choose under Where, so the wizard starts at Checkpoint.
        Assert.Equal(["checkpoint", "identity", "memory", "tuning", "review"], Steps(cut));
        Assert.Equal("Step 1 of 5", Text(cut, "wizard-count"));
        Assert.Equal("wizard-lock-rule", cut.Find("[data-testid=wizard-step-identity]").GetAttribute("aria-describedby"));
        Assert.NotNull(cut.Find("#wizard-lock-rule"));

        // The Plan card names what Add will create; what a later step decides says which step.
        Assert.Equal("dgx", Text(cut, "plan-node"));
        Assert.Equal("vLLM", Text(cut, "plan-runtime"));
        Assert.Equal("— step 1", Text(cut, "plan-checkpoint"));
        Assert.Equal("— step 3", Text(cut, "plan-budget"));
        Assert.StartsWith("No fit check yet.", Text(cut, "plan-fit-none"), StringComparison.Ordinal);

        FillTheDraft(cut);
        cut.ClickAt("[data-testid=wizard-next]");

        // A finished step shows what it decided, and the fit check has a checkpoint to judge.
        Assert.Equal("identity", Current(cut));
        Assert.Contains("c-done", cut.Find("[data-testid=wizard-step-checkpoint]").ParentElement!.ClassList);
        Assert.Contains("checkpoints/m1", Text(cut, "wizard-step-checkpoint"), StringComparison.Ordinal);
        Assert.Equal("/models/checkpoints/m1", Text(cut, "plan-checkpoint"));
        Assert.Empty(cut.FindAll("[data-testid=plan-fit-none]"));
        Assert.NotNull(cut.Find("[data-testid=plan-fit]"));
    }

    [Fact]
    public void Recipe_IsASourceOfItsOwn_ItsRequirementsAreListed_AndAnUnreadableFileIsSaidInOwnWords()
    {
        using var ctx = Context(new FakeModelRegistry());
        var cut = ctx.Render<ModelEditor>();
        Assert.Empty(cut.FindAll("[data-testid=field-recipe-file]"));

        cut.ClickAt("[data-testid=source-recipe-tab]");
        Assert.Equal("true", cut.Find("[data-testid=source-recipe-tab]").GetAttribute("aria-pressed"));

        // XC-05: the reader's own words, never the parser's exception text.
        cut.FindComponent<Microsoft.AspNetCore.Components.Forms.InputFile>()
            .UploadFiles(InputFileContent.CreateFromBinary("{ not json"u8.ToArray(), "recipe.json"));
        cut.WaitForAssertion(() => Assert.StartsWith("Not read: the file is not valid JSON.", Text(cut, "recipe-notice"), StringComparison.Ordinal), Wait);
        Assert.DoesNotContain("JsonException", cut.Markup, StringComparison.Ordinal);

        var recipe = new DeploymentRecipe(1, "Gemma", "org/model", new string('b', 40), RuntimeKind.Vllm, "sha256:" + new string('a', 64), null,
            8192, 8, null, "auto", true, null, null, null, null);
        cut.FindComponent<Microsoft.AspNetCore.Components.Forms.InputFile>()
            .UploadFiles(InputFileContent.CreateFromBinary(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(recipe, BenchmarkStore.JsonOptions), "recipe.json"));

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=recipe-need-runtime]")), Wait);
        Assert.Contains("vLLM", Text(cut, "recipe-need-runtime"), StringComparison.Ordinal);
        Assert.NotNull(cut.Find("[data-testid=recipe-need-image]"));
        Assert.Contains("org/model", Text(cut, "recipe-need-checkpoint"), StringComparison.Ordinal);
        Assert.NotNull(cut.Find("[data-testid=apply-recipe]"));
    }

    [Fact]
    public void AFailedDownload_ShowsItsCauseAndTheWholeOutputOpen_WithRetryAndCopy()
    {
        const string Output = "Fetching 4 files\nrepo not found: org/missing\n401 Client Error: Unauthorized";
        var downloader = new FakeHuggingFaceDownloader
        {
            OnStart = r => new DownloadStatus(r.Folder ?? "missing", r.RepoId, r.Revision, DownloadState.Failed, 0, 0, null, Output),
        };
        using var ctx = Context(new FakeModelRegistry(), downloader: downloader);
        var copy = ctx.JSInterop.SetupModule("./interop.js");
        copy.Setup<bool>("copyText", _ => true).SetResult(true);
        var cut = ctx.Render<ModelEditor>();

        cut.ClickAt("[data-testid=source-download-tab]");
        cut.Find("[data-testid=field-repo-id]").Change("org/missing");
        cut.ClickAt("[data-testid=start-download-button]");

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=download-failed]")), Wait);
        Assert.Equal(Output, cut.Find("[data-testid=download-output]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=download-progress] details")); // new 16: no fold
        Assert.NotNull(cut.Find("[data-testid=retry-download-button]"));

        cut.ClickAt("[data-testid=copy-download-output]");
        cut.WaitForAssertion(() => Assert.Equal("Copied", Text(cut, "copy-download-output")), Wait);
        Assert.Equal(Output, copy.Invocations["copyText"][^1].Arguments[0]);
    }

    [Fact]
    public async Task Add_CreatesTheModelStopped_AndOpensIt()
    {
        var registry = new FakeModelRegistry();
        var runtime = new FakeModelRuntime();
        using var ctx = Context(registry, runtime);
        var cut = ctx.Render<ModelEditor>();
        FillTheDraft(cut);
        NextUntil(cut, "review");
        Assert.Equal("Nothing is created until you add. Add leaves the model stopped.", Text(cut, "wizard-review-note"));

        await cut.InvokeAsync(() => cut.Find("form").SubmitAsync());

        cut.WaitForAssertion(() => Assert.EndsWith("/models/m1/overview", ctx.Services.GetRequiredService<NavigationManager>().Uri, StringComparison.Ordinal), Wait);
        Assert.NotNull(await registry.GetAsync("m1", Xunit.TestContext.Current.CancellationToken));
        Assert.Empty(runtime.StartCalls);
    }

    [Fact]
    public async Task AddAndStart_StartsTheModelThroughTheProduct_AndOpensIt()
    {
        var registry = new FakeModelRegistry();
        var runtime = new FakeModelRuntime();
        using var ctx = Context(registry, runtime);
        var cut = ctx.Render<ModelEditor>();
        FillTheDraft(cut);
        NextUntil(cut, "review");

        cut.ClickAt("[data-testid=wizard-add-start]");

        cut.WaitForAssertion(() => Assert.EndsWith("/models/m1/overview", ctx.Services.GetRequiredService<NavigationManager>().Uri, StringComparison.Ordinal), Wait);
        Assert.NotNull(await registry.GetAsync("m1", Xunit.TestContext.Current.CancellationToken));
        Assert.Equal([("m1", false)], runtime.StartCalls);
    }

    [Fact]
    public async Task AddAndStart_WhenTheStartIsRefused_KeepsTheAddedModel_AndSaysWhyInTheProductsWords()
    {
        var registry = new FakeModelRegistry();
        var runtime = new FakeModelRuntime { Failure = new NotSupportedException("internal detail at Foo.Bar()") };
        using var ctx = Context(registry, runtime);
        var cut = ctx.Render<ModelEditor>();
        FillTheDraft(cut);
        NextUntil(cut, "review");
        string before = ctx.Services.GetRequiredService<NavigationManager>().Uri;

        cut.ClickAt("[data-testid=wizard-add-start]");

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=wizard-added]")), Wait);
        Assert.NotNull(await registry.GetAsync("m1", Xunit.TestContext.Current.CancellationToken));
        Assert.Equal(before, ctx.Services.GetRequiredService<NavigationManager>().Uri);
        Assert.Contains("Couldn't start M1: the request failed before its node answered.", Text(cut, "wizard-added-start-error"), StringComparison.Ordinal);
        Assert.DoesNotContain("internal detail", cut.Markup, StringComparison.Ordinal); // XC-05
        Assert.Equal("models/m1/overview", cut.Find("[data-testid=wizard-added-open]").GetAttribute("href"));
        Assert.Empty(cut.FindAll("[data-testid=save-button]")); // nothing to add twice
    }

    [Fact]
    public async Task ARefusedAdd_NamesTheStepThatHoldsTheField_AndGoesThere()
    {
        // The registry refuses what the steps cannot check: a served name another model already uses.
        var registry = new FakeModelRegistry([new ModelDefinition { Id = "other", ServedName = "M1", ModelPath = "other" }]);
        using var ctx = Context(registry);
        var cut = ctx.Render<ModelEditor>();
        FillTheDraft(cut);
        NextUntil(cut, "review");

        await cut.InvokeAsync(() => cut.Find("form").SubmitAsync());

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=wizard-refused]")), Wait);
        Assert.Contains("already in use", Text(cut, "save-error"), StringComparison.Ordinal);
        Assert.Contains("c-fail", cut.Find("[data-testid=wizard-step-identity]").ParentElement!.ClassList);
        Assert.Equal("Go to Name and tags", Text(cut, "save-error-go"));
        Assert.Null(await registry.GetAsync("m1", Xunit.TestContext.Current.CancellationToken));

        cut.ClickAt("[data-testid=save-error-go]");

        Assert.Equal("identity", Current(cut));
    }

    [Theory]
    [InlineData(DownloadState.Queued, "Waiting for the download container to start.")]
    [InlineData(DownloadState.Downloading, "Progress counts files as they finish, so it moves in steps.")]
    public void ARunningDownload_SaysWhatItsProgressMeans(DownloadState state, string words)
    {
        // cov 24, 268: one status box with the figures, the bar, what the progress means, and Cancel download.
        var downloader = new FakeHuggingFaceDownloader
        {
            OnStart = r => new DownloadStatus(r.Folder ?? "m1", r.RepoId, r.Revision, state, 1L << 30, 4L << 30, null, null),
        };
        using var ctx = Context(new FakeModelRegistry(), downloader: downloader);
        var cut = ctx.Render<ModelEditor>();
        cut.ClickAt("[data-testid=source-download-tab]");
        cut.Find("[data-testid=field-repo-id]").Change("org/m1");

        cut.ClickAt("[data-testid=start-download-button]");

        cut.WaitForAssertion(() => Assert.Equal(state.ToString(), Text(cut, "download-state")), Wait);
        Assert.Contains(words, cut.Find("[data-testid=download-percent]").ParentElement!.TextContent, StringComparison.Ordinal);
        Assert.Equal("25%", Text(cut, "download-percent"));
        Assert.NotNull(cut.Find("[data-testid=cancel-download-button]"));
    }

    [Theory]
    [InlineData("not-a-receipt", "Invalid publication identifier.")]
    [InlineData("0b3a3d3c-1c43-4f0e-9d62-2f6d0c1f6b11", "The portal recipe could not be loaded.")] // no portal here
    public void RecipeQuery_ThatCannotBeRead_OpensTheRecipeSource_WithTheReason(string receipt, string notice)
    {
        // cov 265, missed 1: ?recipe=<id> reads a published recipe; when it cannot, the Recipe source says why.
        using var ctx = Context(new FakeModelRegistry());
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("models/new?recipe=" + receipt);
        var cut = ctx.Render<ModelEditor>();

        cut.WaitForAssertion(() => Assert.Contains(notice, Text(cut, "recipe-notice"), StringComparison.Ordinal), Wait);
        Assert.Equal("true", cut.Find("[data-testid=source-recipe-tab]").GetAttribute("aria-pressed"));
    }

    [Fact]
    public void Nim_HasNoCheckpointStep()
    {
        // cov 5: the steps follow the runtime; a NIM image fetches its own model, so Checkpoint goes.
        var node = ListOnlyNodeRegistry.Node("dgx") with
        {
            Approved = true,
            LastCapabilities = new NodeCapabilities
            {
                Protocol = Protocol.Range,
                AgentVersion = "1.3.0",
                Os = new NodeOsInfo("linux", "Linux", "6.8"),
                Arch = "arm64",
                Memory = new NodeMemoryInfo(MemoryModel.Unified, 128),
                Runtimes =
                [
                    new RuntimeCapability { Kind = RuntimeKind.Vllm, Delivery = LaunchDelivery.Container, Available = true },
                    new RuntimeCapability { Kind = RuntimeKind.Nim, Delivery = LaunchDelivery.Container, Available = true },
                ],
            },
        };
        using var ctx = Context(new FakeModelRegistry(), nodes: new ListOnlyNodeRegistry(node));
        var cut = ctx.Render<ModelEditor>();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=placement-runtime-nim]")), Wait);
        Assert.Equal(["where", "checkpoint", "identity", "memory", "tuning", "review"], Steps(cut));

        cut.ClickAt("[data-testid=placement-runtime-nim]");

        Assert.Equal(["where", "identity", "memory", "tuning", "review"], Steps(cut));
        Assert.Equal("Step 1 of 5", Text(cut, "wizard-count"));
    }

    [Fact]
    public void ALlamaCppRecipe_OnANativeLlamaCppNode_ListsTheDigestLine_AndRefusesItNeedsAContainer()
    {
        // Owner's answer on phase 5 (missed 3): the image of the recipe's own runtime. A native llama-server has no image,
        // so its digest can't be checked, even though the node's default llama.cpp image has it. Owner's answer 3 on phase 6:
        // still refused, in the words "needs llama.cpp in a container"; the line is named "Digest matches".
        string digest = "sha256:" + new string('a', 64);
        var node = ListOnlyNodeRegistry.Node("pc") with
        {
            Approved = true,
            DefaultLlamaCppImage = "ghcr.io/ggml-org/llama.cpp:server",
            DefaultLlamaCppImageDigest = digest,
            LastCapabilities = new NodeCapabilities
            {
                Protocol = Protocol.Range,
                AgentVersion = "1.3.0",
                Os = new NodeOsInfo("linux", "Linux", "6.8"),
                Arch = "x64",
                Memory = new NodeMemoryInfo(MemoryModel.Unified, 64),
                Runtimes = [new RuntimeCapability { Kind = RuntimeKind.LlamaCpp, Delivery = LaunchDelivery.Process, Available = true }],
            },
        };
        using var ctx = Context(new FakeModelRegistry(), nodes: new ListOnlyNodeRegistry(node));
        var cut = ctx.Render<ModelEditor>();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=source-recipe-tab]")), Wait);
        cut.ClickAt("[data-testid=source-recipe-tab]");
        var recipe = new DeploymentRecipe(1, "Qwen", "org/model-gguf", new string('b', 40), RuntimeKind.LlamaCpp, digest, "model-Q4_K_M.gguf",
            8192, 4, null, "auto", null, null, null, null, null);
        cut.FindComponent<Microsoft.AspNetCore.Components.Forms.InputFile>()
            .UploadFiles(InputFileContent.CreateFromBinary(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(recipe, BenchmarkStore.JsonOptions), "recipe.json"));

        cut.WaitForAssertion(() => Assert.Contains("pc runs llama.cpp as a native process", Text(cut, "recipe-need-image"), StringComparison.Ordinal), Wait);
        Assert.Equal("Digest matches", cut.Find("[data-testid=recipe-need-image] th").TextContent.Trim());
        Assert.DoesNotContain("Image met", cut.Markup, StringComparison.Ordinal);
        cut.ClickAt("[data-testid=apply-recipe]");
        cut.WaitForAssertion(() => Assert.Equal(
            "This recipe needs llama.cpp in a container; pc runs llama.cpp as a native process.",
            cut.Find("[data-testid=recipe-notice] .c-ct").TextContent.Trim()), Wait);
    }

    [Fact]
    public void ALlamaCppRecipe_OnAContainerNodeWithTheDigest_SaysDigestMatches_AndThatTheNodeChecksApproval()
    {
        // Owner's answer 3 on phase 6: the line compares the digest; the node's approved list is checked by the node at start.
        string digest = "sha256:" + new string('a', 64);
        var node = ListOnlyNodeRegistry.Node("pc") with
        {
            Approved = true,
            DefaultLlamaCppImage = "ghcr.io/ggml-org/llama.cpp:server",
            DefaultLlamaCppImageDigest = digest,
            LastCapabilities = new NodeCapabilities
            {
                Protocol = Protocol.Range,
                AgentVersion = "1.3.0",
                Os = new NodeOsInfo("linux", "Linux", "6.8"),
                Arch = "x64",
                Memory = new NodeMemoryInfo(MemoryModel.Unified, 64),
                Runtimes = [new RuntimeCapability { Kind = RuntimeKind.LlamaCpp, Delivery = LaunchDelivery.Container, Available = true }],
            },
        };
        using var ctx = Context(new FakeModelRegistry(), nodes: new ListOnlyNodeRegistry(node));
        var cut = ctx.Render<ModelEditor>();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=source-recipe-tab]")), Wait);
        cut.ClickAt("[data-testid=source-recipe-tab]");
        var recipe = new DeploymentRecipe(1, "Qwen", "org/model-gguf", new string('b', 40), RuntimeKind.LlamaCpp, digest, "model-Q4_K_M.gguf",
            8192, 4, null, "auto", null, null, null, null, null);
        cut.FindComponent<Microsoft.AspNetCore.Components.Forms.InputFile>()
            .UploadFiles(InputFileContent.CreateFromBinary(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(recipe, BenchmarkStore.JsonOptions), "recipe.json"));

        cut.WaitForAssertion(() => Assert.Equal("Digest matches", cut.Find("[data-testid=recipe-need-image] th").TextContent.Trim()), Wait);
        Assert.Equal("Met", cut.Find("[data-testid=recipe-need-image] td").TextContent.Trim());
        Assert.Equal("The default image of pc has the recipe's digest. The node checks that the image is approved when the model starts.",
            cut.Find("[data-testid=recipe-need-image] td.c-small").TextContent.Trim());
    }

    [Fact]
    public async Task AnAddTheRegistryCannotWrite_IsSaidInReviewInPlainWords_WithoutTheExceptionText()
    {
        // XC-05: a failure no step holds names no step and carries no exception text.
        var registry = new FakeModelRegistry { WriteFailure = new IOException(@"Access to the path 'C:\data\models.json' is denied.") };
        using var ctx = Context(registry);
        var cut = ctx.Render<ModelEditor>();
        FillTheDraft(cut);
        NextUntil(cut, "review");

        await cut.InvokeAsync(() => cut.Find("form").SubmitAsync());

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=wizard-refused]")), Wait);
        Assert.Equal("The new model could not be written just now. Try again; if it keeps failing, the controller's log says why.", Text(cut, "save-error"));
        Assert.Empty(cut.FindAll("[data-testid=save-error-go]"));
        Assert.DoesNotContain("models.json", cut.Markup, StringComparison.Ordinal);
        Assert.Equal("review", Current(cut));
    }

    [Fact]
    public void AnEmptyId_HoldsNameAndTags_AndAClearedIdShowsTheOldEditorsMessage()
    {
        // cov 60: as in the old editor, an empty id holds the step with the step's own words, and a cleared id shows the
        // framework's text of its [Required] (it has no message of its own, before and after the rebuild).
        using var ctx = Context(new FakeModelRegistry());
        var cut = ctx.Render<ModelEditor>();
        cut.Find("[data-testid=field-model-path]").Change("checkpoints/m1");
        cut.ClickAt("[data-testid=wizard-next]");
        cut.Find("[data-testid=field-served-name]").Change("M1");

        Assert.Equal("Fill in the id and the served name.", Text(cut, "wizard-next-hint"));
        Assert.True(cut.Find("[data-testid=wizard-next]").HasAttribute("disabled"));

        cut.Find("[data-testid=field-id]").Change("m1");
        cut.Find("[data-testid=field-id]").Change("");

        Assert.Equal("identity", Current(cut));
        Assert.Equal("The Id field is required.", cut.Find("#field-id-error").TextContent.Trim());
    }

    [Fact]
    public void AFolderReadFromTheNode_PutsTheSuggestedBudgetAndItsFormulaUnderMemoryBudget()
    {
        // cov 33: the suggestion exists only once a folder was read, so only Add model has it (Settings never had it).
        string folder = Path.Combine(_root, "qwen-small");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "config.json"), """
            { "architectures": ["Qwen3ForCausalLM"], "dtype": "bfloat16", "max_position_embeddings": 32768, "num_hidden_layers": 4,
              "num_attention_heads": 8, "num_key_value_heads": 8, "head_dim": 64 }
            """);
        File.WriteAllBytes(Path.Combine(folder, "model.safetensors"), new byte[1024]);
        using var ctx = Context(new FakeModelRegistry());
        var cut = ctx.Render<ModelEditor>();

        cut.Find("[data-testid=field-source-folder]").Change("qwen-small");

        string hint = Text(cut, "memory-budget-hint");
        Assert.Contains("Suggested: ", hint, StringComparison.Ordinal);
        Assert.Contains("GiB weights + ", hint, StringComparison.Ordinal);
        Assert.Contains("GiB runtime overhead + ", hint, StringComparison.Ordinal);
        Assert.Contains("GiB KV cache (32,768 tokens @ fp8", hint, StringComparison.Ordinal);
    }

    [Fact]
    public void OpenedFromANode_ThatNodeIsChosen_AndTheWizardSaysSo()
    {
        var nodes = new ListOnlyNodeRegistry(ListOnlyNodeRegistry.Node("dgx") with { Approved = true }, ListOnlyNodeRegistry.Node("pc") with { Approved = true });
        using var ctx = Context(new FakeModelRegistry(), nodes: nodes);
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("models/new?node=pc");
        var cut = ctx.Render<ModelEditor>();

        cut.WaitForAssertion(() => Assert.Equal("true", cut.Find("[data-testid=node-option-pc]").GetAttribute("aria-pressed")), Wait);
        Assert.Equal("false", cut.Find("[data-testid=node-option-dgx]").GetAttribute("aria-pressed"));
        Assert.Contains("You came from pc, so pc is chosen", Text(cut, "placement-opened-from"), StringComparison.Ordinal);
        Assert.Equal("pc", Text(cut, "plan-node"));
    }
}
