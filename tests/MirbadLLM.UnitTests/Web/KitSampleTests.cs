using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The development sample (/dev/kit) composes the option C parts the way a phase composes a screen. These tests
/// follow the promises the parts make together: a state replaces its region, an action asks first and reports its
/// outcome, a refusal stays in the dialog, and nothing of it exists outside Development.
/// </summary>
public sealed class KitSampleTests
{
    private sealed class Env(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;

        public string ApplicationName { get; set; } = "MirbadLLM.Web";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static (BunitContext Ctx, Toasts Toasts) NewContext(string environment = "Development")
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var toasts = new Toasts();
        ctx.Services.AddSingleton(toasts);
        ctx.Services.AddSingleton<IHostEnvironment>(new Env(environment));
        return (ctx, toasts);
    }

    [Fact]
    public void TheSample_ShowsTheDesignsFleet_ThreeOfSixReady_FailedOnItsOwn()
    {
        var (ctx, _) = NewContext();
        using var _ctx = ctx;
        var cut = ctx.Render<KitSample>();

        Assert.Equal("3", cut.Find("[data-testid=kit-ready-value]").TextContent);
        Assert.Equal("of 6", cut.Find("[data-testid=kit-ready-unit]").TextContent);
        Assert.Equal("1", cut.Find("[data-testid=kit-failed-value]").TextContent);
        Assert.Equal("1", cut.Find("[data-testid=kit-stopped-value]").TextContent);
        // Failed has its own group and is not under Stopped.
        var groups = cut.FindAll("tr.c-group").Select(g => g.TextContent.Trim()).ToList();
        Assert.Equal(["Needs attention · 1", "Running · 4", "Stopped · 1"], groups);
        Assert.Equal("c-st c-st--failed", cut.Find("[data-testid=kit-state-vision-12b]").ClassName);
        Assert.Equal("Showing 6 of 6", cut.Find("[data-testid=kit-showing]").TextContent);
        Assert.Equal("1–6 of 6", cut.Find("[data-testid=kit-pager-range]").TextContent);
    }

    [Fact]
    public void AFilterThatHidesEverything_ReplacesTheTableWithNoMatch_AndItsButtonsBringTheListBack()
    {
        var (ctx, _) = NewContext();
        using var _ctx = ctx;
        var cut = ctx.Render<KitSample>();

        cut.Find("[data-testid=kit-find]").Input("no-such-model");

        Assert.Empty(cut.FindAll("[data-testid=kit-table]"));
        var noMatch = cut.Find("[data-testid=kit-nomatch]");
        Assert.Equal("no-match", noMatch.GetAttribute("data-empty"));
        Assert.Contains("\"no-such-model\"", noMatch.TextContent, StringComparison.Ordinal);
        Assert.Equal("no-match", cut.Find("[data-testid=kit-region]").GetAttribute("data-region"));

        noMatch.QuerySelector("button")!.Click(); // Clear the find box

        Assert.Single(cut.FindAll("[data-testid=kit-table]"));
        Assert.Empty(cut.FindAll("[data-testid=kit-nomatch]"));
    }

    [Theory]
    [InlineData("loading", "loading")]
    [InlineData("empty", "empty")]
    [InlineData("error", "error")]
    public void EachState_StandsInPlaceOfTheTable(string view, string region)
    {
        var (ctx, _) = NewContext();
        using var _ctx = ctx;
        var cut = ctx.Render<KitSample>();

        cut.Find($"[data-testid=kit-view-{view}]").Click();

        Assert.Empty(cut.FindAll("[data-testid=kit-table]"));
        Assert.Equal(region, cut.Find("[data-testid=kit-region]").GetAttribute("data-region"));
        Assert.Single(cut.FindAll("[data-region]"));
        if (view != "loading")
        {
            // Empty and error offer the next step.
            Assert.NotEmpty(cut.Find("[data-testid=kit-region]").QuerySelectorAll("a[href], button:not([disabled])"));
        }
    }

    [Fact]
    public void StatusNotRead_TurnsStartOff_WithTheReasonNextToIt()
    {
        var (ctx, _) = NewContext();
        using var _ctx = ctx;
        var cut = ctx.Render<KitSample>();

        cut.Find("[data-testid=kit-view-error]").Click();

        var off = cut.FindAll("[data-testid=kit-region] button[disabled]");
        Assert.Equal(2, off.Count);
        Assert.All(off, b => Assert.Equal("Needs a state reading", cut.Find($"#{b.GetAttribute("aria-describedby")}").TextContent));
    }

    [Fact]
    public void Stop_AsksFirst_NamesTheModel_AndReportsTheOutcome()
    {
        var (ctx, toasts) = NewContext();
        using var _ctx = ctx;
        var cut = ctx.Render<KitSample>();
        Assert.Equal("false", cut.Find("[data-testid=kit-stop-dialog]").GetAttribute("data-open"));

        cut.Find("[data-testid=kit-stop-example-8b]").Click();

        var dialog = cut.Find("[data-testid=kit-stop-dialog]");
        Assert.Equal("true", dialog.GetAttribute("data-open"));
        Assert.Equal("Stop example-8b-instruct?", dialog.QuerySelector("h2")!.TextContent);
        Assert.Contains("503", dialog.TextContent, StringComparison.Ordinal);
        Assert.Empty(toasts.Entries); // nothing happened yet

        cut.Find("[data-testid=kit-stop-dialog-confirm]").Click();

        cut.WaitForAssertion(() => Assert.Equal("false", cut.Find("[data-testid=kit-stop-dialog]").GetAttribute("data-open")));
        var said = Assert.Single(toasts.Entries);
        Assert.Equal(Tone.Ready, said.Outcome.Tone);
        Assert.Contains("example-8b-instruct", said.Outcome.Text, StringComparison.Ordinal);
        cut.WaitForAssertion(() => Assert.Contains("24.0 GiB freed on node-a", cut.Find("[data-testid=toast]").TextContent, StringComparison.Ordinal));
    }

    [Fact]
    public void ARefusedRestart_StaysInTheDialog_AndSaysWhy()
    {
        var (ctx, toasts) = NewContext();
        using var _ctx = ctx;
        var cut = ctx.Render<KitSample>();

        cut.Find("[data-testid=kit-more-example-8b-menu] button[role=menuitem]").Click(); // Restart…
        Assert.Equal("true", cut.Find("[data-testid=kit-restart-dialog]").GetAttribute("data-open"));
        cut.Find("[data-testid=kit-restart-dialog-confirm]").Click();

        cut.WaitForAssertion(() => Assert.Contains("node-a did not answer", cut.Find("[data-testid=kit-restart-dialog-refusal]").TextContent, StringComparison.Ordinal));
        Assert.Equal("true", cut.Find("[data-testid=kit-restart-dialog]").GetAttribute("data-open"));
        Assert.Empty(toasts.Entries);
    }

    [Fact]
    public void OutsideDevelopment_TheSampleDoesNotExist()
    {
        var (ctx, _) = NewContext("Production");
        using var _ctx = ctx;
        // NavigationManager.NotFound() is how a page answers "no such page"; nothing of the sample is drawn.
        try
        {
            var cut = ctx.Render<KitSample>();
            Assert.Empty(cut.FindAll("[data-testid=kit-sample]"));
        }
        catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException)
        {
            // The test host has no not-found handler; reaching it is the point.
        }
    }
}
