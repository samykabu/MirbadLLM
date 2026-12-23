using Bunit;
using MirbadLLM.Core;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Pages;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// Phase 8, runtime package: the rebuilt editor's new fields. Basalt's reasoning effort and draft depth (off, with the
/// backend's reason, on a Basalt older than 0.10.0), what a request that turns thinking off sends (only where the runtime
/// takes a top-level effort, and applied at once), the recipe refresh's pinned image (read-only) and the vLLM reasoning
/// parser list. Save parity of the same fields is in the main file (seeds, drivers and fixtures).
/// </summary>
public sealed partial class ModelEditorSaveParityTests
{
    private static ModelDefinition OldBasalt(ModelDefinition model) =>
        model with { Container = model.Container! with { Image = "ghcr.io/parity/basalt:0.9.0" } };

    [Fact]
    public void Basalt_OnBasaltOlderThan0_10_BothFieldsAreOff_WithTheBackendsReason_AndSaveSendsNeither()
    {
        var seed = OldBasalt(Seed(RuntimeKind.Basalt));
        using var host = Host([seed]);
        var cut = host.Open(seed.Id);

        const string Reason = "Basalt 0.9.0 on node 'pc' does not take reasoning effort or draft depth; they need Basalt 0.10.0 or later.";
        Assert.Contains(Reason, cut.Find("[data-testid=field-basalt-reasoning-effort-why]").TextContent, StringComparison.Ordinal);
        Assert.Contains(Reason, cut.Find("[data-testid=field-basalt-spec-depth-why]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=field-basalt-reasoning-effort]"));
        Assert.Empty(cut.FindAll("[data-testid=field-basalt-spec-depth]"));

        new SettingsDriver(cut).Save();
        var saved = host.Registry.SingleSave();
        Assert.Equal((null, null), (saved.Basalt!.ReasoningEffort, saved.Basalt.SpecDepth));
    }

    [Fact]
    public void Basalt_AStoredEffortOnAnOldBasalt_StaysEditable_IsRefusedBesideTheField_AndSavesOnceCleared()
    {
        var old = OldBasalt(Seed(RuntimeKind.Basalt));
        var seed = old with { Basalt = old.Basalt! with { ReasoningEffort = "high" } };
        using var host = Host([seed]);
        var cut = host.Open(seed.Id);
        var editor = new SettingsDriver(cut);

        string error = cut.Find("[data-testid=field-basalt-flags-error]").TextContent;
        Assert.Contains("Basalt 0.9.0 on node 'pc' does not take reasoning effort or draft depth", error, StringComparison.Ordinal);
        Assert.Equal("true", cut.Find("[data-testid=field-basalt-reasoning-effort]").GetAttribute("aria-invalid"));
        SubmitExpectingRefusal(cut);
        Assert.Empty(host.Registry.Saves);

        editor.Set("field-basalt-reasoning-effort", "");
        Assert.Empty(cut.FindAll("[data-testid=field-basalt-flags-error]"));
        editor.Save();
        Assert.Null(host.Registry.SingleSave().Basalt!.ReasoningEffort);
    }

    [Fact]
    public void Basalt_ADraftDepthAbove16_IsRefusedBesideTheField()
    {
        var seed = Seed(RuntimeKind.Basalt);
        using var host = Host([seed]);
        var cut = host.Open(seed.Id);
        var editor = new SettingsDriver(cut);

        editor.Set("field-basalt-spec-depth", "17");

        cut.WaitForAssertion(() => Assert.Equal("Basalt draft depth must be 0 to 16. Leave it unset for the pack's default.",
            cut.Find("[data-testid=field-basalt-flags-error]").TextContent.Trim()), Wait);
        SubmitExpectingRefusal(cut);
        Assert.Empty(host.Registry.Saves);

        editor.Set("field-basalt-spec-depth", "0"); // 0 turns drafting off: a value, not a refusal
        editor.Save();
        Assert.Equal(0, host.Registry.SingleSave().Basalt!.SpecDepth);
    }

    [Theory]
    [MemberData(nameof(Runtimes))]
    public void ThinkingOff_IsOfferedOnlyWhereTheRuntimeTakesATopLevelEffort_AndSaysItAppliesAtOnce(RuntimeKind runtime)
    {
        var seed = Seed(runtime);
        using var host = Host([seed]);
        var cut = host.Open(seed.Id);

        bool offered = runtime is RuntimeKind.Vllm or RuntimeKind.LlamaCpp or RuntimeKind.Sglang or RuntimeKind.Basalt;
        Assert.Equal(ReasoningEffort.TakesTopLevelEffort(runtime), offered);
        Assert.Equal(offered, cut.FindAll("[data-testid=field-thinking-off]").Count == 1);
        if (offered)
        {
            Assert.Equal(["The switch", "Lowest effort"], cut.FindAll("[data-testid=field-thinking-off] option").Select(o => o.TextContent.Trim()));
            Assert.StartsWith("Applies at once, no restart.", cut.Find("#field-thinking-off-hint").TextContent.Trim(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ThinkingOff_AloneNeedsNoRestart_AndIsListedAsApplyingNow()
    {
        var before = Seed(RuntimeKind.Vllm);
        var after = before with { ThinkingOff = ThinkingOffMode.LowestEffort };

        Assert.Empty(SettingChanges.AllRestartNeeded(before, after));
        var change = Assert.Single(ModelEditor.AppliesNow(before, after));
        Assert.Equal(("Thinking off sends", "the switch", "lowest effort"), (change.Label, change.Old, change.New));
    }

    [Fact]
    public void PinnedImage_IsShownReadOnly_AndSaidToBeDroppedWhenTheImageChanges()
    {
        var seed = Full(RuntimeKind.Sglang);
        using var host = Host([seed]);
        var cut = host.Open(seed.Id);
        var editor = new SettingsDriver(cut);

        var pin = cut.Find("[data-testid=field-pinned-image]");
        Assert.Equal(("SPAN", PinnedId), (pin.TagName, pin.TextContent.Trim()));
        Assert.StartsWith("Set by the last recipe image refresh; not typed.", cut.Find("[data-testid=field-pinned-image-hint]").TextContent.Trim(), StringComparison.Ordinal);

        editor.Set("field-image", "lmsysorg/sglang:v2");
        cut.WaitForAssertion(() => Assert.Equal("Dropped on save: the pin belongs to lmsysorg/sglang:v1.",
            cut.Find("[data-testid=field-pinned-image-hint]").TextContent.Trim()), Wait);
        editor.Save();
        Assert.Null(host.Registry.SingleSave().Container!.PinnedImageId);
    }

    [Fact]
    public void Vllm_ReasoningParserList_OffersMuseGlimmer()
    {
        var seed = Seed(RuntimeKind.Vllm);
        using var host = Host([seed]);
        var cut = host.Open(seed.Id);

        Assert.Contains("muse_glimmer", cut.FindAll("[data-testid=field-reasoning-parser] option").Select(o => o.GetAttribute("value")));
    }

    /// <summary>Presses Save and waits for the editor to settle without writing.</summary>
    private static void SubmitExpectingRefusal(IRenderedComponent<ModelEditor> cut)
    {
        cut.InvokeAsync(() => cut.Find("form").SubmitAsync()).GetAwaiter().GetResult();
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-testid=save-error], [data-testid=field-basalt-flags-error]")), Wait);
    }
}
