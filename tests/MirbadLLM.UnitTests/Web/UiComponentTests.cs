using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Ui;
using MirbadLLM.Web.Components.Layout;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>bUnit tests for the shared UI components: ConfirmDialog, StateBadge, StatTile, JobProgressPanel, Drawer, and
/// the shared number/state formatting in <see cref="UiFormat"/>.</summary>
public sealed class UiComponentTests
{
    // The rail's counts went with the rail. What they promised (a dash without sources, a count of zero not drawn, one
    // shared timer) is promised by the top bar and the second bar: ShellPartsTests.WithoutSources_TheReadoutsPrintADash_
    // AndNothingIsCounted and TheParts_ShareOneRefreshAndOneReading.

    // ---- ConfirmDialog ----

    [Fact]
    public void ConfirmDialog_Confirm_InvokesCallbackAndCloses()
    {
        using var ctx = new Bunit.BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        bool confirmed = false;
        bool? openAfter = null;

        var cut = ctx.Render<ConfirmDialog>(p => p
            .Add(x => x.Open, true)
            .Add(x => x.Title, "Delete demo?")
            .Add(x => x.ConfirmLabel, "Delete model")
            .Add(x => x.Destructive, true)
            .Add(x => x.OnConfirm, () => confirmed = true)
            .Add(x => x.OpenChanged, open => openAfter = open)
            .AddChildContent("<p>The checkpoint stays on disk.</p>"));

        var dialog = cut.Find("dialog");
        Assert.Equal("Delete demo?", cut.Find("h2").TextContent);
        Assert.Equal(cut.Find("h2").Id, dialog.GetAttribute("aria-labelledby"));
        Assert.Contains("stays on disk", cut.Find($"#{dialog.GetAttribute("aria-describedby")}").TextContent, StringComparison.Ordinal);
        Assert.Contains("c-btn--confirm-danger", cut.Find("[data-testid=confirm-dialog-confirm]").GetAttribute("class"), StringComparison.Ordinal);
        Assert.True(cut.Find("[data-testid=confirm-dialog-cancel]").HasAttribute("autofocus"));

        cut.Find("[data-testid=confirm-dialog-confirm]").Click();

        Assert.True(confirmed);
        Assert.False(openAfter);
    }

    [Fact]
    public void ConfirmDialog_Cancel_DoesNotConfirm()
    {
        using var ctx = new Bunit.BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        bool confirmed = false;
        bool cancelled = false;

        var cut = ctx.Render<ConfirmDialog>(p => p
            .Add(x => x.Open, true)
            .Add(x => x.Title, "Revoke key?")
            .Add(x => x.ConfirmLabel, "Revoke key")
            .Add(x => x.OnConfirm, () => confirmed = true)
            .Add(x => x.OnCancel, () => cancelled = true));

        cut.Find("[data-testid=confirm-dialog-cancel]").Click();

        Assert.False(confirmed);
        Assert.True(cancelled);
        Assert.Equal("false", cut.Find("dialog").GetAttribute("data-open"));
    }

    [Fact]
    public void ConfirmDialog_EscapeCancel_ClosesWithoutConfirming()
    {
        using var ctx = new Bunit.BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        bool confirmed = false;

        var cut = ctx.Render<ConfirmDialog>(p => p
            .Add(x => x.Open, true)
            .Add(x => x.Title, "Start anyway?")
            .Add(x => x.ConfirmLabel, "Start anyway")
            .Add(x => x.OnConfirm, () => confirmed = true));

        cut.Find("dialog").TriggerEvent("oncancel", EventArgs.Empty);

        Assert.False(confirmed);
        Assert.Equal("false", cut.Find("dialog").GetAttribute("data-open"));
    }

    [Fact]
    public void ConfirmDialog_OpeningCallsShowModal()
    {
        using var ctx = new Bunit.BunitContext();
        var module = ctx.JSInterop.SetupModule("./interop.js");
        module.SetupVoid("showDialog", _ => true);

        ctx.Render<ConfirmDialog>(p => p
            .Add(x => x.Open, true)
            .Add(x => x.Title, "T")
            .Add(x => x.ConfirmLabel, "Go"));

        Assert.Single(module.Invocations, i => i.Identifier == "showDialog");
    }

    // ---- StateBadge ----

    [Theory]
    [InlineData(ModelState.Stopped, "c-st--idle", "Stopped")]
    [InlineData(ModelState.Starting, "c-st--busy", "Starting")]
    [InlineData(ModelState.Ready, "c-st--ready", "Ready")]
    [InlineData(ModelState.Stopping, "c-st--busy", "Stopping")]
    [InlineData(ModelState.Failed, "c-st--failed", "Failed")]
    public void StateBadge_PairsClassWithTextAndIcon(ModelState state, string cssClass, string text)
    {
        using var ctx = new Bunit.BunitContext();

        var cut = ctx.Render<StateBadge>(p => p.Add(x => x.State, state).Add(x => x.TestId, "badge"));

        var badge = cut.Find("[data-testid=badge]");
        Assert.Contains(cssClass, badge.GetAttribute("class"), StringComparison.Ordinal);
        Assert.Contains(text, badge.TextContent, StringComparison.Ordinal);
        var svg = badge.QuerySelector("svg")!;
        Assert.Equal("true", svg.GetAttribute("aria-hidden"));
    }

    [Fact]
    public void StateBadge_StartingShowsElapsed_ReadyDoesNot()
    {
        using var ctx = new Bunit.BunitContext();
        var now = new DateTimeOffset(2026, 9, 29, 12, 0, 0, TimeSpan.Zero);

        var starting = ctx.Render<StateBadge>(p => p
            .Add(x => x.State, ModelState.Starting)
            .Add(x => x.Since, now.AddSeconds(-125))
            .Add(x => x.Now, now)
            .Add(x => x.TestId, "s"));
        var ready = ctx.Render<StateBadge>(p => p
            .Add(x => x.State, ModelState.Ready)
            .Add(x => x.Since, now.AddSeconds(-125))
            .Add(x => x.Now, now)
            .Add(x => x.TestId, "r"));

        Assert.Equal("2:05", starting.Find("[data-testid=s-elapsed]").TextContent); // the running clock of KIT rule 11
        Assert.Empty(ready.FindAll("[data-testid=r-elapsed]"));
    }

    // ---- StatTile ----

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("—")]
    public void StatTile_MissingValue_ShowsDashAndHidesUnit(string? value)
    {
        using var ctx = new Bunit.BunitContext();

        var cut = ctx.Render<StatTile>(p => p
            .Add(x => x.Label, "TTFT p95")
            .Add(x => x.Value, value)
            .Add(x => x.Unit, "ms")
            .Add(x => x.TestId, "t"));

        Assert.Equal("—", cut.Find("[data-testid=t-value]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=t-unit]"));
        Assert.DoesNotContain("NaN", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void StatTile_WithValue_ShowsUnitAndDetail_AndNoTrendSlot()
    {
        // A trend is the chart the figure belongs to or a column of the table (phase 0 decision); the tile itself keeps
        // no empty trend slot, so it never says "Not enough data yet" beside a value.
        using var ctx = new Bunit.BunitContext();

        var cut = ctx.Render<StatTile>(p => p
            .Add(x => x.Label, "Generation")
            .Add(x => x.Value, "54.2")
            .Add(x => x.Unit, "tok/s")
            .Add(x => x.Detail, "Across 1 Ready model")
            .Add(x => x.TestId, "t"));

        Assert.Equal("54.2", cut.Find("[data-testid=t-value]").TextContent);
        Assert.Equal("tok/s", cut.Find("[data-testid=t-unit]").TextContent);
        Assert.Equal("Across 1 Ready model", cut.Find("[data-testid=t-detail]").TextContent);
        Assert.Equal("t-label", cut.Find("[data-testid=t]").GetAttribute("aria-labelledby"));
        Assert.Empty(cut.FindAll("[data-testid=t-trend], [data-testid=t-trend-empty], svg"));
        Assert.DoesNotContain("Not enough data", cut.Markup, StringComparison.Ordinal);
    }

    // ---- UiFormat ----

    [Fact]
    public void UiFormat_MissingValuesAreDashes()
    {
        Assert.Equal("—", UiFormat.Number(null));
        Assert.Equal("—", UiFormat.Number(double.NaN));
        Assert.Equal("—", UiFormat.GiB(null));
        Assert.Equal("—", UiFormat.Percent(double.NaN));
        Assert.Equal(("—", ""), UiFormat.Latency(null));
    }

    [Fact]
    public void UiFormat_LatencyPicksMillisecondsOrSeconds()
    {
        Assert.Equal(("412", "ms"), UiFormat.Latency(0.412));
        Assert.Equal(("1.24", "s"), UiFormat.Latency(1.2449));
    }

    [Fact]
    public void UiFormat_FailureSummary_PicksTheErrorLine()
    {
        string dump = "INFO starting\nValueError: max_model_len 300000 exceeds the model's 262144\nINFO exiting";
        Assert.Equal("ValueError: max_model_len 300000 exceeds the model's 262144", UiFormat.FailureSummary(dump));
        Assert.Equal("exit code 137", UiFormat.FailureSummary("exit code 137"));
        Assert.Equal("No details were reported.", UiFormat.FailureSummary(null));
    }

    [Fact]
    public void UiFormat_SpeculativeLabel_FormatsMtpAndNgramOrOff()
    {
        Assert.Equal("Off", UiFormat.SpeculativeLabel(null));
        Assert.Equal("MTP × 2", UiFormat.SpeculativeLabel(new MirbadLLM.Core.SpeculativeDecoding("mtp", 2)));
        Assert.Equal("n-gram × 4", UiFormat.SpeculativeLabel(new MirbadLLM.Core.SpeculativeDecoding("ngram", 4)));
    }

    [Fact]
    public void UiFormat_ContextLength_UsesTabularThousandsSeparators()
    {
        Assert.Equal("262,144", UiFormat.ContextLength(262_144));
    }

    [Fact]
    public void UiFormat_IsoUtcAndClockTimeUtc_AreAlwaysUtcRegardlessOfServerTimeZone()
    {
        var at = new DateTimeOffset(2026, 9, 29, 14, 5, 0, TimeSpan.FromHours(3)); // 11:05 UTC
        Assert.Equal("2026-09-29T11:05:00Z", UiFormat.IsoUtc(at));
        Assert.Equal("11:05 UTC", UiFormat.ClockTimeUtc(at));
    }

    // ---- JobProgressPanel ----

    private static JobSnapshot MakeJob(DateTimeOffset started, DateTimeOffset estimatedEnd, JobKind kind = JobKind.Benchmark) =>
        new("job-1", kind, "qwen", started, estimatedEnd, "Benchmarking: N=8, run 2 of 3", 2, 8, null, 0, 0, [], null, Cancelling: false);

    [Fact]
    public void JobProgressPanel_RendersAClientFormattedTimeElement_ForTheEstimatedEnd()
    {
        using var ctx = new Bunit.BunitContext();
        var now = new DateTimeOffset(2026, 9, 29, 13, 0, 0, TimeSpan.Zero);
        var end = new DateTimeOffset(2026, 9, 29, 14, 5, 0, TimeSpan.Zero);
        var job = MakeJob(now.AddMinutes(-2), end);

        var cut = ctx.Render<JobProgressPanel>(p => p.Add(x => x.Job, job).Add(x => x.Now, now));

        var time = cut.Find("[data-testid=job-left-time]");
        Assert.Equal("hm", time.GetAttribute("data-fmt"));
        Assert.Equal("2026-09-29T14:05:00Z", time.GetAttribute("datetime"));
        Assert.Equal("14:05 UTC", time.TextContent);
        Assert.Contains("until ~", cut.Find("[data-testid=job-left]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void JobProgressPanel_PastTheEstimate_SaysSoInsteadOfATime()
    {
        using var ctx = new Bunit.BunitContext();
        var now = new DateTimeOffset(2026, 9, 29, 15, 0, 0, TimeSpan.Zero);
        var job = MakeJob(now.AddMinutes(-10), now.AddMinutes(-1));

        var cut = ctx.Render<JobProgressPanel>(p => p.Add(x => x.Job, job).Add(x => x.Now, now));

        var left = cut.Find("[data-testid=job-left]");
        Assert.Equal("finishing", left.QuerySelector(".c-v")!.TextContent);
        Assert.Equal("longer than estimated", left.QuerySelector(".c-d")!.TextContent);
        Assert.Empty(cut.FindAll("[data-testid=job-left-time]"));
    }

    // ---- Drawer ----

    // RingGauge, LoadPips and NodeCard drew Monitoring's node cards; Monitoring merged into the Overview, which draws
    // the same readings as numbers with bars (phase 1 coverage rows 133 and 136, DashboardGroupingTests.Deck.cs), and
    // phase 8 removed the three unused parts with their tests.

    [Fact]
    public async Task Drawer_Closed_RendersNothingInside_Open_EscAndTheButtonClose()
    {
        using var ctx = new Bunit.BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        int closes = 0;

        var cut = ctx.Render<Drawer>(p => p
            .Add(x => x.Open, false)
            .Add(x => x.TitleId, "t")
            .Add(x => x.Header, "<h2 id=\"t\">Model-A</h2>")
            .Add(x => x.ChildContent, "<p>readout</p>")
            .Add(x => x.OnClose, () => closes++));

        var aside = cut.Find("aside");
        Assert.Equal("true", aside.GetAttribute("aria-hidden"));
        Assert.Empty(cut.FindAll("p"));

        cut.Render(p => p.Add(x => x.Open, true));

        aside = cut.Find("aside");
        Assert.Null(aside.GetAttribute("aria-hidden"));
        Assert.Equal("t", aside.GetAttribute("aria-labelledby"));
        Assert.Contains("c-open", aside.GetAttribute("class"), StringComparison.Ordinal);
        Assert.Equal("readout", cut.Find("p").TextContent);
        Assert.Equal("Close", cut.Find("[data-testid=drawer-close]").GetAttribute("aria-label"));

        aside.KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Enter" });
        Assert.Equal(0, closes);
        aside.KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Escape" });
        Assert.Equal(1, closes);
        cut.Find("[data-testid=drawer-close]").Click();
        Assert.Equal(2, closes);

        // Opening asks interop.js to watch for a press outside; that press closes it like the button.
        Assert.Contains(ctx.JSInterop.Invocations, i => i.Identifier == "closeOnPressOutside");
        await cut.InvokeAsync(() => cut.Instance.PressedOutside());
        Assert.Equal(3, closes);
    }
}
