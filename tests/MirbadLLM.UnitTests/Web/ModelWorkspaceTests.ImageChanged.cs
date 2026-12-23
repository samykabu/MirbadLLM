using Bunit;
using MirbadLLM.Core;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>Phase 8, runtime package: "Image changed" on the model page (header and Overview).</summary>
public sealed partial class ModelWorkspaceTests
{
    private const string PinnedImage = "sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string CurrentImage = "sha256:fedcba9876543210fedcba9876543210fedcba9876543210fedcba9876543210";

    private static readonly ModelDefinition Pinned = Alpha with
    {
        Runtime = RuntimeKind.Sglang,
        Placement = new ModelPlacement("dgx"),
        InstallRecipeId = "recipe-x",
        Container = new ContainerRuntimeSettings { Image = "lmsysorg/sglang:v1", PinnedImageId = PinnedImage },
    };

    [Fact]
    public void Header_ImageChanged_ShowsTheBadgeBesideTheState()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Stopped) { ImageChanged = new ImageChange(PinnedImage, CurrentImage) });
        using var ctx = MakeContext(runtime, Pinned);

        var cut = ctx.Render<ModelHeader>(p => p.Add(x => x.ModelId, "alpha").Add(x => x.Current, "settings"));

        var badge = cut.Find("[data-testid=model-header-image-changed]");
        Assert.Equal("Image changed", badge.TextContent.Trim());
        Assert.Equal("models/alpha/overview", badge.GetAttribute("href"));
        Assert.NotNull(cut.Find("[data-testid=model-header-state]"));
    }

    [Fact]
    public void Header_WithoutAChange_ShowsNoBadge()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Stopped));
        using var ctx = MakeContext(runtime, Pinned);

        var cut = ctx.Render<ModelHeader>(p => p.Add(x => x.ModelId, "alpha").Add(x => x.Current, "overview"));

        Assert.Empty(cut.FindAll("[data-testid=model-header-image-changed]"));
    }

    [Fact]
    public void Overview_ImageChanged_SaysTheStartRefusal_AndOffersTheRefreshBehindItsConfirmation()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Stopped) { ImageChanged = new ImageChange(PinnedImage, CurrentImage) });
        using var ctx = MakeContext(runtime, Pinned);

        var cut = Overview(ctx);

        cut.WaitForElement("[data-testid=image-changed]", Wait);
        Assert.Equal(
            $"Model 'alpha' was not started: its image lmsysorg/sglang:v1 changed on node 'dgx' (pinned {PinnedImage}, now {CurrentImage}). Refresh the recipe image, or pin the new one.",
            cut.Find("[data-testid=image-changed-refusal]").TextContent.Trim());
        Assert.Equal("Refresh the recipe image", cut.Find("[data-testid=image-changed-refresh]").TextContent.Trim());
        Assert.Equal("false", cut.Find("[data-testid=image-refresh-dialog]").GetAttribute("data-open")); // never on load

        // Without a MoveService on this master the refresh is refused in the dialog, in words.
        cut.Find("[data-testid=image-changed-refresh]").Click();
        cut.Find("[data-testid=confirm-image-refresh]").Click();
        cut.WaitForAssertion(() => Assert.Equal("Refreshing a recipe image is not available on this master.",
            cut.Find("[data-testid=image-refresh-dialog-refusal]").TextContent.Trim()), Wait);
    }
}
