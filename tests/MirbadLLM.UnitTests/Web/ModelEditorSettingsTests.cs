using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.UnitTests.Downloads.Fakes;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web.Components.Ui;
using MirbadLLM.Web.Components.Pages;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names

/// <summary>
/// Settings, option C (phase 5; changes.md 3, new 1 to 5; MO-09 to MO-12; B 16): the three tabs with their change counts
/// and error marks, the save bar that names each change and the restarts, the refusal that goes to its field, the
/// failed model's callout, the loading state and the leave question.
/// </summary>
public sealed class ModelEditorSettingsTests : IDisposable
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);
    private const string Module = "./Components/Pages/ModelEditor.razor.js";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mirbadllm-settings-tests-" + Guid.NewGuid().ToString("N"));

    public ModelEditorSettingsTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static ModelDefinition Model => new() { Id = "m1", ServedName = "M1", ModelPath = "m1", MemoryBudgetGiB = 36 };

    private BunitContext Context(IModelRegistry registry, FakeModelRuntime? runtime = null)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(registry);
        ctx.Services.AddSingleton<IModelRuntime>(runtime ?? new FakeModelRuntime());
        ctx.Services.AddSingleton<IMemoryProbe>(new FakeMemoryProbe(new MemorySnapshot(128, 64)));
        ctx.Services.AddSingleton(Options.Create(new MirbadLLMOptions()));
        ctx.Services.AddNodeSourcing(_root);
        ctx.Services.AddSingleton<IHuggingFaceDownloader>(new FakeHuggingFaceDownloader());
        ctx.Services.AddSingleton<IHuggingFaceRepoInspector>(new FakeHuggingFaceRepoInspector());
        return ctx;
    }

    private static FakeModelRuntime Running()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("m1", ModelState.Ready));
        return runtime;
    }

    private static bool Shown(IRenderedComponent<ModelEditor> cut, string tab) => !cut.Find($"[data-settings-tab={tab}]").HasAttribute("hidden");

    private static void AddTag(IRenderedComponent<ModelEditor> cut, string tag)
    {
        cut.Find("[data-testid=field-tag-input]").Input(tag);
        cut.Find("[data-testid=tag-add]").Click();
    }

    [Fact]
    public void TheSaveBar_NamesEachChange_HowManyNeedARestart_AndTheTabsCountThem()
    {
        using var ctx = Context(new FakeModelRegistry([Model]), Running());
        var cut = ctx.Render<ModelEditor>(p => p.Add(x => x.Id, "m1"));

        // Nothing changed: no bar, no counts.
        Assert.Empty(cut.FindAll("[data-testid=settings-savebar]"));
        Assert.Empty(cut.FindAll("[data-testid$=-changed]"));
        Assert.True(Shown(cut, "g-where"));

        Assert.Equal("24", cut.Find("[data-testid=field-tag-input]").GetAttribute("maxlength")); // a tag's own limit (cov 266)
        cut.Find("[data-testid=field-memory-budget]").Change("40");
        AddTag(cut, "long-context");

        string changes = cut.Find("[data-testid=save-changes]").TextContent;
        Assert.Contains("2 unsaved changes", changes, StringComparison.Ordinal);
        Assert.Contains("Memory budget", changes, StringComparison.Ordinal);
        Assert.Contains("→", changes, StringComparison.Ordinal);
        Assert.Contains("long-context", changes, StringComparison.Ordinal);
        Assert.Equal("Restart needed for 1; Tags applies at once.", cut.Find("[data-testid=save-restart]").TextContent.Trim());
        Assert.Equal("1 changed", cut.Find("[data-testid=settings-tab-g-where-changed]").TextContent.Trim());
        Assert.Equal("1 changed", cut.Find("[data-testid=settings-tab-g-run-changed]").TextContent.Trim());
        Assert.Empty(cut.FindAll("[data-testid=settings-tab-g-server-changed]"));

        // Discard puts back what is stored, and the bar goes.
        cut.Find("[data-testid=save-discard]").Click();
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=settings-savebar]")), Wait);
        Assert.Equal("36", cut.Find("[data-testid=field-memory-budget]").GetAttribute("value"));
        Assert.Empty(cut.FindAll("[data-testid=tag-custom-long-context]"));
    }

    [Fact]
    public async Task ARefusedSave_NamesTheTabAndField_MarksTheTab_AndGoToFieldOpensIt()
    {
        var registry = new FakeModelRegistry([Model]);
        using var ctx = Context(registry);
        var module = ctx.JSInterop.SetupModule(Module);
        module.SetupVoid("focusField", _ => true).SetVoidResult();
        var cut = ctx.Render<ModelEditor>(p => p.Add(x => x.Id, "m1"));

        cut.Find("[data-testid=field-served-name]").Change("");
        cut.Find("[data-testid=settings-tab-g-run]").Click();
        cut.Find("form").Submit();

        Assert.Equal("Not saved: 1 field needs fixing.", cut.Find("[data-testid=save-error]").TextContent.Trim());
        string where = cut.Find("[data-testid=save-error-where]").TextContent.Trim();
        Assert.StartsWith("Where and what › Served name", where, StringComparison.Ordinal);
        Assert.Contains("Give the model a served name", where, StringComparison.Ordinal); // the product's words, not "The ServedName field is required"
        Assert.Equal("1 error", cut.Find("[data-testid=settings-tab-g-where-error]").TextContent.Trim());
        Assert.Equal("M1", (await registry.GetAsync("m1", Xunit.TestContext.Current.CancellationToken))!.ServedName);

        // The refusal already went to the field; from another tab, Go to field goes back and focuses it.
        Assert.True(Shown(cut, "g-where"));
        cut.Find("[data-testid=settings-tab-g-server]").Click();
        Assert.False(Shown(cut, "g-where"));
        cut.Find("[data-testid=save-error-go]").Click();
        Assert.True(Shown(cut, "g-where"));
        cut.WaitForAssertion(() => Assert.Contains(module.Invocations, i => i.Identifier == "focusField" && Equals(i.Arguments[0], "field-served-name")), Wait);
    }

    [Fact]
    public void TheAddressHash_OpensItsTab()
    {
        using var ctx = Context(new FakeModelRegistry([Model]));
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("models/m1/settings#g-server");
        var cut = ctx.Render<ModelEditor>(p => p.Add(x => x.Id, "m1"));

        Assert.True(Shown(cut, "g-server"));
        Assert.False(Shown(cut, "g-where"));
        Assert.Equal("true", cut.Find("[data-testid=settings-tab-g-server]").GetAttribute("aria-selected"));
    }

    [Fact]
    public void AFailedModel_ShowsItsCause_TheSettingsThatDecideIt_AndWhereToLook()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("m1", ModelState.Failed, Error: "CUDA out of memory while allocating the KV cache"));
        using var ctx = Context(new FakeModelRegistry([Model]), runtime);
        var cut = ctx.Render<ModelEditor>(p => p.Add(x => x.Id, "m1"));

        string callout = cut.Find("[data-testid=settings-failed]").TextContent;
        Assert.Contains("M1 failed", callout, StringComparison.Ordinal);
        Assert.Contains("CUDA out of memory", callout, StringComparison.Ordinal);
        Assert.Contains("Memory budget", callout, StringComparison.Ordinal);
        Assert.Equal(ObjectLinks.Model("m1"), cut.Find("[data-testid=settings-failed-fixes]").GetAttribute("href"));
        Assert.Equal(ObjectLinks.ModelLogs("m1"), cut.Find("[data-testid=settings-failed-log]").GetAttribute("href"));

        using var ready = Context(new FakeModelRegistry([Model]), Running());
        Assert.Empty(ready.Render<ModelEditor>(p => p.Add(x => x.Id, "m1")).FindAll("[data-testid=settings-failed]"));
    }

    [Fact]
    public void WhileTheModelIsRead_ThePageSaysSo()
    {
        var gate = new TaskCompletionSource();
        using var ctx = Context(new GatedRegistry(new FakeModelRegistry([Model]), gate.Task));
        var cut = ctx.Render<ModelEditor>(p => p.Add(x => x.Id, "m1"));

        Assert.NotNull(cut.Find("[data-testid=settings-loading]"));
        Assert.Empty(cut.FindAll("[data-testid=model-form]"));

        gate.SetResult();
        cut.WaitForElement("[data-testid=model-form]", Wait);
        Assert.Empty(cut.FindAll("[data-testid=settings-loading]"));
    }

    [Fact]
    public void AnUnknownModel_SaysSo_WithBothWaysOut()
    {
        using var ctx = Context(new FakeModelRegistry([Model]));
        var cut = ctx.Render<ModelEditor>(p => p.Add(x => x.Id, "gone"));

        var empty = cut.WaitForElement("[data-testid=editor-not-found]", Wait);
        Assert.Contains("No model called \"gone\"", empty.TextContent, StringComparison.Ordinal);
        Assert.Equal(["models", "models/new"], empty.QuerySelectorAll("a").Select(a => a.GetAttribute("href")));
        Assert.Empty(cut.FindAll("[data-testid=model-form]"));
    }

    [Fact]
    public void LeavingWithChanges_AsksTheQuestion_AndTheYesLeaves()
    {
        using var ctx = Context(new FakeModelRegistry([Model]));
        var go = ctx.JSInterop.SetupVoid("mirbadllmLeave.go");
        go.SetVoidResult();
        var module = ctx.JSInterop.SetupModule(Module);
        var commit = module.SetupVoid("commitOnInput");
        commit.SetVoidResult();
        var cut = ctx.Render<ModelEditor>(p => p.Add(x => x.Id, "m1"));

        // A typed text field commits at once (the browser's Back never sends "change"), hooked once per page.
        cut.WaitForAssertion(() => Assert.Single(commit.Invocations), Wait);

        Assert.Equal("clean", cut.Find("[data-leave-guard]").GetAttribute("data-leave-guard"));
        cut.Find("[data-testid=field-memory-budget]").Change("40");
        Assert.Equal("dirty", cut.Find("[data-leave-guard]").GetAttribute("data-leave-guard"));

        // Back (the shell presses the guard's button) asks the page's own question; Stay keeps the edit.
        cut.Find("[data-testid=leave-guard-ask]").Click();
        Assert.Equal("true", cut.Find("[data-testid=settings-leave]").GetAttribute("data-open"));
        Assert.Empty(go.Invocations);
        cut.Find("[data-testid=settings-leave-confirm]").Click();
        cut.WaitForAssertion(() => Assert.Single(go.Invocations), Wait);
    }

    [Fact]
    public async Task RegistryLogin_IsASelectOfTheSavedTokens_AndKeepsAnUnsavedName()
    {
        var ct = Xunit.TestContext.Current.CancellationToken;
        var model = new ModelDefinition
        {
            Id = "sg", ServedName = "SG", ModelPath = "sg", Runtime = RuntimeKind.Sglang, ToolCallParser = null, ReasoningParser = null,
            Container = new ContainerRuntimeSettings { Image = "nvcr.io/team/sglang:1", RegistryLogin = new ContainerRegistryLogin("nvcr.io", "$oauthtoken", "old-login") },
        };
        var registry = new FakeModelRegistry([model]);
        using var tokens = new MirbadLLM.Orchestration.JsonTokenStore(
            Options.Create(new MirbadLLMOptions { DataPath = _root }), new Microsoft.AspNetCore.DataProtection.EphemeralDataProtectionProvider(), TimeProvider.System);
        await tokens.AddAsync("ngc-team", "nvapi-secret-value", ct);
        using var ctx = Context(registry);
        ctx.Services.AddSingleton<ITokenStore>(tokens);
        var cut = ctx.Render<ModelEditor>(p => p.Add(x => x.Id, "sg"));

        var select = cut.WaitForElement("select[data-testid=field-registry-token]", Wait);
        Assert.Equal(["No login", "ngc-team", "old-login (not saved)"], select.QuerySelectorAll("option").Select(o => o.TextContent.Trim()));
        Assert.DoesNotContain("nvapi-secret-value", cut.Markup, StringComparison.Ordinal); // names only, never a value

        select.Change("ngc-team");
        cut.Find("form").Submit();
        cut.WaitForAssertion(() => Assert.Equal("ngc-team", registry.GetAsync("sg", ct).GetAwaiter().GetResult()!.Container!.RegistryLogin!.TokenName), Wait);
    }

    [Theory]
    [InlineData("Tags", "g-where")]
    [InlineData("During jobs on this node", "g-where")]
    [InlineData("Per-GPU budgets", "g-where")]
    [InlineData("Image digest", "g-server")]
    [InlineData("llama.cpp version", "g-server")]
    [InlineData("With MirbadLLM", "g-server")]
    [InlineData("Speculative decoding", "g-run")] // llama.cpp's draft GGUF sits in its tuning card, as on every runtime
    [InlineData("A name this page does not know", "g-run")]
    public void AChange_CountsOnTheTabOfItsField(string label, string tab) =>
        Assert.Equal(tab, ModelEditor.TabOf(label));

    [Fact]
    public void TheDimensionsSwitch_OfAnEmbeddingModel_IsAChangeThatAppliesNow_UnderItsFormName()
    {
        var before = Model with { Runtime = RuntimeKind.LlamaCpp, LlamaCpp = new LlamaCppSettings { ModelFile = "e.gguf", Embedding = true } };
        var after = before with { LlamaCpp = before.LlamaCpp! with { EmulateDimensions = false } };

        var change = Assert.Single(ModelEditor.AppliesNow(before, after));
        Assert.Equal(("Dimensions", "answered", "off"), (change.Label, change.Old, change.New));
        Assert.Empty(MirbadLLM.Web.SettingChanges.AllRestartNeeded(before, after)); // the router reads it: no restart

        // A chat model has no such switch: turning embedding on is the Model kind change alone.
        var chat = before with { LlamaCpp = before.LlamaCpp! with { Embedding = false } };
        Assert.DoesNotContain(ModelEditor.AppliesNow(chat, before), c => c.Label == "Dimensions");
    }

    /// <summary>A registry whose reads wait for the test, to see the page before the model is read.</summary>
    private sealed class GatedRegistry(IModelRegistry inner, Task gate) : IModelRegistry
    {
        public async Task<IReadOnlyList<ModelDefinition>> ListAsync(CancellationToken ct = default)
        {
            await gate.WaitAsync(ct);
            return await inner.ListAsync(ct);
        }

        public async Task<ModelDefinition?> GetAsync(string id, CancellationToken ct = default)
        {
            await gate.WaitAsync(ct);
            return await inner.GetAsync(id, ct);
        }

        public Task UpsertAsync(ModelDefinition model, CancellationToken ct = default) => inner.UpsertAsync(model, ct);

        public Task<bool> DeleteAsync(string id, CancellationToken ct = default) => inner.DeleteAsync(id, ct);
    }
}
