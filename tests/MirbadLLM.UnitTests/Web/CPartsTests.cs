using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Core;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// bUnit tests for the shared parts of option C (phase 0): the scope root, card and grid, figures, key-value list,
/// the status word, the confirmation, the outcome, the button that cannot be off without a reason, the states of a
/// region, and the option C looks of PageHeader, Pager, Tabs, RowMenu and Drawer. Each part is also rendered without the
/// scope where it has an older look, to prove a page that is not rebuilt keeps its markup.
/// </summary>
public sealed class CPartsTests
{
    private static BunitContext NewContext()
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        return ctx;
    }

    // ---- scope ----

    [Fact]
    public void CPage_WritesTheScopeAndThePageFrame_AndItsPartsDrawOptionC()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<CPage>(p => p
            .Add(x => x.TestId, "page")
            .AddChildContent<StateBadge>(b => b.Add(x => x.State, ModelState.Ready)));

        var root = cut.Find("[data-testid=page]");
        Assert.Contains("c-ui", root.ClassList);
        Assert.Contains("c-page", root.ClassList);
        Assert.NotNull(root.QuerySelector(".c-st.c-st--ready"));
        Assert.Empty(cut.FindAll(".state"));
        // The toasts live beside the page, in their own scope, so an outcome can be said on any rebuilt page.
        Assert.Contains("c-ui", cut.Find("[data-testid=toasts]").ClassList);
    }

    [Fact]
    public void CScope_WritesTheScopeWithoutThePageFrame()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<CScope>(p => p.Add(x => x.Class, "c-banner").AddChildContent<StateBadge>(b => b.Add(x => x.State, ModelState.Failed)));

        Assert.Equal("c-ui c-banner", cut.Find("div").ClassName);
        Assert.NotNull(cut.Find(".c-st--failed"));
    }

    [Fact]
    public void WithoutAScope_ASharedPartDrawsOptionC()
    {
        // Phase 8: the old look is gone, so a part draws option C wherever it is rendered, also outside CPage and CScope.
        using var ctx = NewContext();
        var badge = ctx.Render<StateBadge>(p => p.Add(x => x.State, ModelState.Ready));
        Assert.NotNull(badge.Find(".c-st.c-st--ready"));
        Assert.Empty(badge.FindAll(".state"));

        var empty = ctx.Render<EmptyState>(p => p.Add(x => x.Title, "Nothing").Add(x => x.Actions, "<a class=\"c-btn\" href=\"models\">Go</a>"));
        Assert.NotNull(empty.Find(".c-empty .c-btns"));
        Assert.Empty(empty.FindAll(".empty"));

        var tile = ctx.Render<StatTile>(p => p.Add(x => x.Label, "Ready").Add(x => x.Value, "3"));
        Assert.NotNull(tile.Find(".c-kpi .c-v"));
        Assert.Empty(tile.FindAll(".tile"));

        var head = ctx.Render<PageHeader>(p => p.Add(x => x.Title, "Models"));
        Assert.NotNull(head.Find(".c-pagehead h1"));
        Assert.Empty(head.FindAll("header.page-header"));

        var dialog = ctx.Render<ConfirmDialog>(p => p.Add(x => x.Open, true).Add(x => x.Title, "Stop a?").Add(x => x.ConfirmLabel, "Stop"));
        Assert.NotNull(dialog.Find("dialog.c-ui.c-dlg"));
        Assert.Empty(dialog.FindAll(".ss-dialog"));
    }

    // ---- card and grid ----

    [Fact]
    public void Card_KeepsItsPartsInOneOrder_Header_Tools_Body_Footer()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<Card>(p => p
            .Add(x => x.Title, "Models")
            .Add(x => x.Span, 8)
            .Add(x => x.Wide, 6)
            .Add(x => x.Note, "whole fleet")
            .Add(x => x.State, "<span class=\"c-badge c-badge--ready\">Ready</span>")
            .Add(x => x.Actions, "<button class=\"c-btn\">Read again</button>")
            .Add(x => x.Tools, "<input class=\"c-input\" aria-label=\"Find\">")
            .Add(x => x.Footer, "<span>One line of meaning.</span>")
            .Add(x => x.FooterActions, "<button class=\"c-btn\">More</button>")
            .AddChildContent("<p>Body</p>"));

        var card = cut.Find("section");
        Assert.Equal("c-card c-s8 c-w6", card.ClassName);
        Assert.Equal("Models", card.GetAttribute("aria-label"));
        Assert.Equal(["c-ch", "c-tools", "c-cb", "c-cf"], card.Children.Select(c => c.ClassName));
        // Title, then state, then note, then the actions: the same places on every card.
        var header = card.Children[0];
        Assert.Equal(["H2", "SPAN", "SPAN", "DIV"], header.Children.Select(c => c.TagName));
        Assert.Equal(["", "c-badge c-badge--ready", "c-note", "c-btns"], header.Children.Select(c => c.ClassName ?? ""));
        Assert.Equal("whole fleet", header.Children[2].TextContent);
        Assert.Equal("c-btns", card.Children[3].LastElementChild!.ClassName);
    }

    [Fact]
    public void Card_WithoutTitleStateNoteOrActions_HasNoHeader_AndNamesItselfWithLabel()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<Card>(p => p.Add(x => x.Label, "No models").AddChildContent("<p>Body</p>"));

        Assert.Empty(cut.FindAll(".c-ch"));
        Assert.Empty(cut.FindAll(".c-cf"));
        Assert.Equal("No models", cut.Find("section").GetAttribute("aria-label"));
        Assert.Equal("c-card c-s12", cut.Find("section").ClassName);
    }

    [Fact]
    public void Card_BodyVariants_Table_Flush_Scroll_AndBusy()
    {
        using var ctx = NewContext();
        var table = ctx.Render<Card>(p => p.Add(x => x.Title, "T").Add(x => x.Table, true).Add(x => x.Busy, true).AddChildContent("<table class=\"c-tbl\"></table>"));
        Assert.Equal("c-cb c-cb--flush c-tbl-wrap", table.Find(".c-cb").ClassName);
        Assert.Equal("true", table.Find("section").GetAttribute("aria-busy"));

        var flush = ctx.Render<Card>(p => p.Add(x => x.Title, "T").Add(x => x.Flush, true).Add(x => x.Scroll, true).Add(x => x.Selected, true).Add(x => x.Span, 0).AddChildContent("<ul></ul>"));
        Assert.Equal("c-cb c-cb--flush c-scroll", flush.Find(".c-cb").ClassName);
        Assert.Equal("c-card c-card--sel", flush.Find("section").ClassName);
        Assert.False(flush.Find("section").HasAttribute("aria-busy"));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(11)]
    [InlineData(13)]
    public void Card_RefusesASpanTheGridDoesNotHave(int span)
    {
        using var ctx = NewContext();
        Assert.Throws<ArgumentOutOfRangeException>(() => ctx.Render<Card>(p => p.Add(x => x.Title, "T").Add(x => x.Span, span)));
    }

    [Fact]
    public void GridRow_AndGridCol_WriteTheGridClasses()
    {
        using var ctx = NewContext();
        var row = ctx.Render<GridRow>(p => p.Add(x => x.Fill, true).AddChildContent<GridCol>(c => c.Add(x => x.Span, 4).Add(x => x.Wide, 3).AddChildContent("<section class=\"c-card\"></section>")));

        Assert.Equal("c-g c-g--fill", row.Find("div").ClassName);
        Assert.Equal("c-col c-s4 c-w3", row.Find("div > div").ClassName);
        Assert.Equal("c-g", ctx.Render<GridRow>().Find("div").ClassName);
    }

    // ---- figures ----

    [Fact]
    public void Kpis_WithStatTiles_DrawLabelValueUnitAndOneLineOfContext()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<Kpis>(p => p
            .AddCascadingValue(UiKit.C)
            .Add(x => x.Label, "Model state, whole fleet")
            .AddChildContent<StatTile>(t => t.Add(x => x.Label, "Ready").Add(x => x.Value, "3").Add(x => x.Unit, "of 6")
                .Add(x => x.Tone, Tone.Ready).Add(x => x.Detail, "answering on /v1 now").Add(x => x.TestId, "ready")));

        var strip = cut.Find("section.c-kpis");
        Assert.Equal("Model state, whole fleet", strip.GetAttribute("aria-label"));
        var kpi = strip.QuerySelector(".c-kpi")!;
        Assert.Equal("Ready", kpi.QuerySelector(".c-k")!.TextContent);
        Assert.Equal("c-v c-ok", kpi.QuerySelector(".c-v")!.ClassName);
        Assert.Equal("3", cut.Find("[data-testid=ready-value]").TextContent);
        Assert.Equal("of 6", kpi.QuerySelector(".c-v small")!.TextContent);
        Assert.Equal("answering on /v1 now", kpi.QuerySelector(".c-d")!.TextContent);
        Assert.Equal(kpi.QuerySelector(".c-k")!.Id, kpi.GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void StatTile_OptionC_Tones_Link_AndMissingValue()
    {
        using var ctx = NewContext();
        var failed = ctx.Render<StatTile>(p => p.AddCascadingValue(UiKit.C).Add(x => x.Label, "Failed").Add(x => x.Value, "1").Add(x => x.Tone, Tone.Failed));
        Assert.Equal("c-v c-bad", failed.Find(".c-v").ClassName);
        Assert.Empty(failed.FindAll(".c-d"));

        var rate = ctx.Render<StatTile>(p => p.AddCascadingValue(UiKit.C).Add(x => x.Label, "Generation").Add(x => x.Value, "110").Add(x => x.Unit, "tok/s").Add(x => x.Accent, true).Add(x => x.Href, "models"));
        Assert.Equal("A", rate.Find(".c-kpi").TagName);
        Assert.Equal("models", rate.Find(".c-kpi").GetAttribute("href"));
        Assert.Equal("c-v c-amber", rate.Find(".c-v").ClassName);

        // A missing value is the dash, and the unit is not printed next to a dash.
        var missing = ctx.Render<StatTile>(p => p.AddCascadingValue(UiKit.C).Add(x => x.Label, "Speed").Add(x => x.Value, null).Add(x => x.Unit, "tok/s").Add(x => x.TestId, "speed"));
        Assert.Equal(UiFormat.Missing, missing.Find("[data-testid=speed-value]").TextContent);
        Assert.Empty(missing.FindAll("small"));
    }

    [Fact]
    public void StatTile_OptionC_DetailTitle_IsTheDetailsTooltip_AndANameKeepsItsOwnTitle()
    {
        using var ctx = NewContext();
        var served = ctx.Render<StatTile>(p => p.AddCascadingValue(UiKit.C).Add(x => x.Label, "Served").Add(x => x.Value, "18")
            .Add(x => x.Detail, "since 3 Nov").Add(x => x.DetailTitle, "since 3 Nov 05:11").Add(x => x.TestId, "served"));
        var detail = served.Find("[data-testid=served-detail]");
        Assert.Equal("since 3 Nov", detail.TextContent);
        Assert.Equal("since 3 Nov 05:11", detail.GetAttribute("title"));
        Assert.Equal("c-d", detail.ClassName); // a short form, not a name: never cut

        var plain = ctx.Render<StatTile>(p => p.AddCascadingValue(UiKit.C).Add(x => x.Label, "Tokens").Add(x => x.Value, "9").Add(x => x.Detail, "today"));
        Assert.False(plain.Find(".c-d").HasAttribute("title"));

        var named = ctx.Render<StatTile>(p => p.AddCascadingValue(UiKit.C).Add(x => x.Label, "GPU use").Add(x => x.Value, "40")
            .Add(x => x.Detail, "busiest: node-a").Add(x => x.DetailIsName, true).Add(x => x.DetailTitle, "ignored"));
        Assert.Equal("busiest: node-a", named.Find(".c-d").GetAttribute("title"));
    }

    [Fact]
    public void Kpis_Inline_IsAStripInsideACard_WithItsColumns()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<Kpis>(p => p.Add(x => x.Label, "Speed and requests").Add(x => x.Inline, true).Add(x => x.Columns, 3));

        var figs = cut.Find("div.c-figs");
        Assert.Equal("--n:3", figs.GetAttribute("style"));
        Assert.Equal("group", figs.GetAttribute("role"));
        Assert.Equal("Speed and requests", figs.GetAttribute("aria-label"));
    }

    [Fact]
    public void KeyValues_DrawPairsOfLabelAndValue()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<KeyValues>(p => p
            .Add(x => x.TwoPairs, true)
            .AddChildContent<KeyValue>(k => k.Add(x => x.Label, "Frees").Add(x => x.Numeric, true).AddChildContent("24.0 GiB on node-a")));

        Assert.Equal("c-kv c-kv--2", cut.Find("dl").ClassName);
        Assert.Equal("Frees", cut.Find("dt").TextContent);
        Assert.Equal("c-num", cut.Find("dd").ClassName);
        Assert.Equal("24.0 GiB on node-a", cut.Find("dd").TextContent);
        Assert.Equal("c-kv c-kv--r", ctx.Render<KeyValues>(p => p.Add(x => x.AlignRight, true)).Find("dl").ClassName);
    }

    // ---- status word ----

    [Theory]
    [InlineData(ModelState.Ready, "ready", "Ready")]
    [InlineData(ModelState.Starting, "busy", "Starting")]
    [InlineData(ModelState.Stopping, "busy", "Stopping")]
    [InlineData(ModelState.Stopped, "idle", "Stopped")]
    [InlineData(ModelState.Failed, "failed", "Failed")]
    public void StateBadge_OptionC_IsAnIconPlusAWord_InOneOfFourTones(ModelState state, string tone, string word)
    {
        using var ctx = NewContext();
        var cut = ctx.Render<StateBadge>(p => p.AddCascadingValue(UiKit.C).Add(x => x.State, state).Add(x => x.TestId, "s"));

        var badge = cut.Find("[data-testid=s]");
        Assert.Equal($"c-st c-st--{tone}", badge.ClassName);
        Assert.Equal(word, badge.TextContent.Trim());
        Assert.NotNull(badge.QuerySelector("svg.icon")); // never colour alone
        Assert.Equal(word.ToLowerInvariant(), badge.GetAttribute("data-state"));
    }

    [Fact]
    public void StateBadge_Failed_IsNeverDrawnAsStopped()
    {
        var failed = StateBadge.ModelWord(ModelState.Failed);
        var stopped = StateBadge.ModelWord(ModelState.Stopped);
        Assert.Equal(Tone.Failed, failed.Tone);
        Assert.Equal(Tone.Idle, stopped.Tone);
        Assert.NotEqual(stopped.Icon, failed.Icon);
        Assert.NotEqual(stopped.Label, failed.Label);
    }

    [Fact]
    public void StateBadge_OptionC_Badge_Elapsed_Node_AndFreeText()
    {
        using var ctx = NewContext();
        var now = new DateTimeOffset(2026, 12, 10, 14, 0, 0, TimeSpan.Zero);

        var header = ctx.Render<StateBadge>(p => p.AddCascadingValue(UiKit.C).Add(x => x.State, ModelState.Ready).Add(x => x.Badge, true));
        Assert.Equal("c-badge c-badge--ready", header.Find("span").ClassName);

        var starting = ctx.Render<StateBadge>(p => p.AddCascadingValue(UiKit.C).Add(x => x.State, ModelState.Starting)
            .Add(x => x.Since, now.AddSeconds(-102)).Add(x => x.Now, now).Add(x => x.TestId, "s"));
        Assert.Equal("Starting 1:42", starting.Find("[data-testid=s]").TextContent.Trim());
        Assert.Equal("1:42", starting.Find("[data-testid=s-elapsed]").TextContent);

        var node = ctx.Render<StateBadge>(p => p.AddCascadingValue(UiKit.C).Add(x => x.Node, NodeState.PendingApproval));
        Assert.Equal("c-st c-st--idle", node.Find("span").ClassName);
        Assert.Equal("Pending approval", node.Find("span").TextContent.Trim());
        Assert.Equal("pending-approval", node.Find("span").GetAttribute("data-state"));

        var degraded = ctx.Render<StateBadge>(p => p.AddCascadingValue(UiKit.C).Add(x => x.Node, NodeState.Degraded));
        Assert.Equal("c-st c-st--busy", degraded.Find("span").ClassName);

        var job = ctx.Render<StateBadge>(p => p.AddCascadingValue(UiKit.C).Add(x => x.Text, "Needs recovery").Add(x => x.Tone, Tone.Failed).Add(x => x.Badge, true));
        Assert.Equal("c-badge c-badge--failed", job.Find("span").ClassName);
        Assert.Equal("Needs recovery", job.Find("span").TextContent.Trim());
        Assert.Equal("needs-recovery", job.Find("span").GetAttribute("data-state"));
    }

    [Fact]
    public void StateBadge_FreeText_WithoutAScope_DrawsOptionCsStateWord()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<StateBadge>(p => p.Add(x => x.Text, "Running").Add(x => x.Tone, Tone.Busy));

        Assert.Equal("c-st c-st--busy", cut.Find("span").ClassName);
        Assert.Equal("Running", cut.Find("span").TextContent.Trim());
    }

    [Theory]
    [InlineData(7, "0:07")]
    [InlineData(102, "1:42")]
    [InlineData(3725, "1:02:05")]
    [InlineData(-5, "0:00")]
    public void ElapsedClock_IsTheRunningClockOfOptionC(int seconds, string expected)
    {
        var now = new DateTimeOffset(2026, 12, 10, 14, 0, 0, TimeSpan.Zero);
        Assert.Equal(expected, UiFormat.ElapsedClock(now.AddSeconds(-seconds), now));
    }

    // ---- confirmation ----

    private static IRenderedComponent<ConfirmDialog> StopDialog(BunitContext ctx, Func<Task<Outcome?>>? action = null, Action<bool>? openChanged = null, bool destructive = true) =>
        ctx.Render<ConfirmDialog>(p => p
            .AddCascadingValue(UiKit.C)
            .Add(x => x.Open, true)
            .Add(x => x.Title, "Stop  example-8b-instruct ?")
            .Add(x => x.ConfirmLabel, "Stop model")
            .Add(x => x.CancelLabel, "Keep it running")
            .Add(x => x.Destructive, destructive)
            .Add(x => x.Action, action)
            .Add(x => x.OpenChanged, open => openChanged?.Invoke(open))
            .AddChildContent("<p>Clients get 503 until it is started again.</p>"));

    [Fact]
    public void ConfirmDialog_OptionC_NamesTheObjectAndTheConsequence_AndHasTheDangerButton()
    {
        using var ctx = NewContext();
        var cut = StopDialog(ctx);

        var dialog = cut.Find("dialog");
        Assert.Equal("c-ui c-dlg", dialog.ClassName);
        var title = cut.Find("header h2");
        Assert.Equal("Stop example-8b-instruct?", title.TextContent);
        Assert.Equal(title.Id, dialog.GetAttribute("aria-labelledby"));
        Assert.Contains("503", cut.Find($"#{dialog.GetAttribute("aria-describedby")}").TextContent, StringComparison.Ordinal);
        Assert.Equal("c-btn c-btn--confirm-danger", cut.Find("[data-testid=confirm-dialog-confirm]").ClassName);
        Assert.Equal("Stop model", cut.Find("[data-testid=confirm-dialog-confirm]").TextContent.Trim());
        // Keyboard and focus: Cancel has the initial focus, the cross has a name, Esc is the dialog's own cancel event.
        Assert.True(cut.Find("[data-testid=confirm-dialog-cancel]").HasAttribute("autofocus"));
        Assert.Equal("Close", cut.Find("[data-testid=confirm-dialog-close]").GetAttribute("aria-label"));
        Assert.Empty(cut.FindAll("[data-testid=confirm-dialog-refusal]"));
        ctx.JSInterop.VerifyInvoke("showDialog");
    }

    [Fact]
    public void ConfirmDialog_OptionC_ANonDestructiveConfirmIsThePrimaryButton()
    {
        using var ctx = NewContext();
        var cut = StopDialog(ctx, destructive: false);
        Assert.Equal("c-btn c-btn--primary", cut.Find("[data-testid=confirm-dialog-confirm]").ClassName);
    }

    [Fact]
    public void ConfirmDialog_ActionThatGoesThrough_ClosesTheDialog()
    {
        using var ctx = NewContext();
        int runs = 0;
        bool? open = null;
        var cut = StopDialog(ctx, () => { runs++; return Task.FromResult<Outcome?>(null); }, o => open = o);

        cut.Find("[data-testid=confirm-dialog-confirm]").Click();

        Assert.Equal(1, runs);
        Assert.False(open);
    }

    [Fact]
    public void ConfirmDialog_Refusal_IsShownInTheDialog_AndTheDialogStaysOpen()
    {
        using var ctx = NewContext();
        bool? open = null;
        var cut = StopDialog(ctx, () => Task.FromResult<Outcome?>(Outcome.Fail("Stop refused: a benchmark is measuring example-8b-instruct.")), o => open = o);

        cut.Find("[data-testid=confirm-dialog-confirm]").Click();

        Assert.Null(open); // never asked to close
        var refusal = cut.Find("[data-testid=confirm-dialog-refusal]");
        Assert.Equal("alert", refusal.GetAttribute("role"));
        Assert.Contains("c-callout--bad", refusal.ClassList);
        Assert.Equal("Stop refused: a benchmark is measuring example-8b-instruct.", refusal.QuerySelector(".c-ct")!.TextContent);
        // The user can try again or cancel; both buttons are on again.
        Assert.False(cut.Find("[data-testid=confirm-dialog-confirm]").HasAttribute("disabled"));
        Assert.False(cut.Find("[data-testid=confirm-dialog-cancel]").HasAttribute("disabled"));
    }

    [Fact]
    public void ConfirmDialog_WhileTheActionRuns_BothButtonsAreOff_AndASecondClickIsDropped()
    {
        using var ctx = NewContext();
        var gate = new TaskCompletionSource<Outcome?>();
        int runs = 0;
        var cut = StopDialog(ctx, () => { runs++; return gate.Task; });

        cut.Find("[data-testid=confirm-dialog-confirm]").Click();

        Assert.True(cut.Find("[data-testid=confirm-dialog-confirm]").HasAttribute("disabled"));
        Assert.Equal("true", cut.Find("[data-testid=confirm-dialog-confirm]").GetAttribute("aria-busy"));
        Assert.True(cut.Find("[data-testid=confirm-dialog-cancel]").HasAttribute("disabled"));
        gate.SetResult(null);
        cut.WaitForAssertion(() => Assert.False(cut.Find("[data-testid=confirm-dialog-confirm]").HasAttribute("disabled")));
        Assert.Equal(1, runs);
    }

    [Fact]
    public void ConfirmDialog_ARefusalIsForgotten_WhenTheDialogIsCancelled()
    {
        using var ctx = NewContext();
        var cut = StopDialog(ctx, () => Task.FromResult<Outcome?>(Outcome.Fail("Refused.")));
        cut.Find("[data-testid=confirm-dialog-confirm]").Click();
        Assert.NotEmpty(cut.FindAll("[data-testid=confirm-dialog-refusal]"));

        cut.Find("[data-testid=confirm-dialog-cancel]").Click();

        Assert.Empty(cut.FindAll("[data-testid=confirm-dialog-refusal]"));
    }

    [Fact]
    public void ConfirmDialog_AConfirmThatIsOff_SaysWhatTurnsItOn()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<ConfirmDialog>(p => p.AddCascadingValue(UiKit.C).Add(x => x.Open, true).Add(x => x.Title, "Delete example-4b-mlx?")
            .Add(x => x.ConfirmLabel, "Delete model").Add(x => x.Destructive, true).Add(x => x.ConfirmDisabled, true)
            .Add(x => x.ConfirmDisabledReason, "Type the model id to confirm"));

        var confirm = cut.Find("[data-testid=confirm-dialog-confirm]");
        Assert.True(confirm.HasAttribute("disabled"));
        var why = cut.Find("[data-testid=confirm-dialog-why]");
        Assert.Equal(why.Id, confirm.GetAttribute("aria-describedby"));
        Assert.Equal("Type the model id to confirm", why.TextContent);
    }

    [Fact]
    public void ConfirmDialog_WithoutAScope_ShowsARefusalInOptionCsDialog()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<ConfirmDialog>(p => p.Add(x => x.Open, true).Add(x => x.Title, "Stop a?").Add(x => x.ConfirmLabel, "Stop")
            .Add(x => x.Action, () => Task.FromResult<Outcome?>(Outcome.Fail("Stop refused: node-a did not answer."))));

        cut.Find("[data-testid=confirm-dialog-confirm]").Click();

        var refusal = cut.Find("[data-testid=confirm-dialog-refusal]");
        Assert.Equal("alert", refusal.GetAttribute("role"));
        Assert.Contains("c-callout--bad", refusal.ClassList);
        Assert.Contains("node-a did not answer", refusal.TextContent, StringComparison.Ordinal);
        Assert.NotNull(cut.Find("dialog.c-ui.c-dlg"));
        Assert.Empty(cut.FindAll(".ss-dialog"));
    }

    [Fact]
    public void ConfirmDialog_RefusalParameter_IsShownToo()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<ConfirmDialog>(p => p.AddCascadingValue(UiKit.C).Add(x => x.Open, true).Add(x => x.Title, "Sign out everyone?")
            .Add(x => x.ConfirmLabel, "Sign out").Add(x => x.CloseOnConfirm, false).Add(x => x.Refusal, "Wrong password."));

        Assert.Equal("Wrong password.", cut.Find("[data-testid=confirm-dialog-refusal] .c-ct").TextContent);
    }

    // ---- outcome ----

    [Fact]
    public void Outcome_TonesHaveARoleAndAnIcon()
    {
        Assert.Equal((Tone.Ready, "status", "check"), (Outcome.Ok("done").Tone, Outcome.Ok("done").Role, Outcome.Ok("done").Icon));
        Assert.Equal((Tone.Busy, "status", "warning"), (Outcome.Warn("w").Tone, Outcome.Warn("w").Role, Outcome.Warn("w").Icon));
        Assert.Equal((Tone.Failed, "alert", "state-failed"), (Outcome.Fail("f").Tone, Outcome.Fail("f").Role, Outcome.Fail("f").Icon));
    }

    [Fact]
    public void ResultLine_IsALiveRegionThatExistsBeforeItsText()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<ResultLine>(p => p.Add(x => x.TestId, "r"));
        var line = cut.Find("[data-testid=r]");
        Assert.Equal("status", line.GetAttribute("role"));
        Assert.Equal("c-result", line.ClassName);
        Assert.Equal("", line.TextContent.Trim());

        cut.Render(p => p.Add(x => x.Outcome, Outcome.Ok("Read again: 3 of 6 Ready.")));
        line = cut.Find("[data-testid=r]");
        Assert.Equal("c-result c-ok", line.ClassName);
        Assert.Equal("status", line.GetAttribute("role"));
        Assert.Equal("Read again: 3 of 6 Ready.", line.TextContent.Trim());
        Assert.NotNull(line.QuerySelector("svg.icon"));

        cut.Render(p => p.Add(x => x.Outcome, Outcome.Warn("Saved. The change applies at the next restart.")));
        Assert.Equal("c-result c-warn", cut.Find("[data-testid=r]").ClassName);

        cut.Render(p => p.Add(x => x.Outcome, Outcome.Fail("Not saved: node-a did not answer within 10 s.")));
        Assert.Equal("c-result c-bad", cut.Find("[data-testid=r]").ClassName);
        Assert.Equal("alert", cut.Find("[data-testid=r]").GetAttribute("role"));
    }

    [Fact]
    public void Toasts_KeepTheNewest_AndDismissOne()
    {
        var toasts = new Toasts();
        int changes = 0;
        toasts.Changed += () => changes++;

        var first = toasts.Ok("one");
        for (int i = 0; i < Toasts.Limit; i++)
        {
            toasts.Warn($"more {i}");
        }

        Assert.Equal(Toasts.Limit, toasts.Entries.Count);
        Assert.DoesNotContain(first, toasts.Entries);
        var last = toasts.Fail("failed");
        Assert.Equal(last, toasts.Entries[^1]);
        Assert.Equal(toasts.Lifetime * 2, toasts.LifetimeOf(last)); // a failure stays twice as long
        Assert.Equal(toasts.Lifetime, toasts.LifetimeOf(toasts.Entries[0]));

        int before = changes;
        toasts.Dismiss(last.Id);
        Assert.DoesNotContain(last, toasts.Entries);
        Assert.Equal(before + 1, changes);
        toasts.Dismiss(last.Id); // already gone: no second notice
        Assert.Equal(before + 1, changes);
    }

    [Fact]
    public void ToastHost_DrawsEachOutcomeAsItsOwnLiveRegion_AndRemovesItAfterItsTime()
    {
        using var ctx = NewContext();
        var toasts = new Toasts { Lifetime = TimeSpan.FromMilliseconds(800) }; // long enough to be seen on a loaded runner
        ctx.Services.AddSingleton(toasts);
        var cut = ctx.Render<ToastHost>();
        Assert.Equal("c-ui c-toasts", cut.Find("[data-testid=toasts]").ClassName);
        Assert.Empty(cut.FindAll("[data-testid=toast]"));

        toasts.Ok("example-8b-instruct stopped. 24.0 GiB freed on node-a.");
        toasts.Fail("Start refused: node-c is Offline.");

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-testid=toast]").Count));
        var shown = cut.FindAll("[data-testid=toast]");
        Assert.Equal(("c-toast c-ok", "status"), (shown[0].ClassName, shown[0].GetAttribute("role")));
        Assert.Equal(("c-toast c-bad", "alert"), (shown[1].ClassName, shown[1].GetAttribute("role")));
        Assert.Equal("Start refused: node-c is Offline.", shown[1].TextContent.Trim());

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=toast]")), TimeSpan.FromSeconds(15));
        Assert.Empty(toasts.Entries);
    }

    [Fact]
    public void ToastHost_WithoutTheService_IsAnEmptyRegion()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<ToastHost>();
        Assert.Empty(cut.Find("[data-testid=toasts]").Children);
    }

    [Fact]
    public void ToastHost_ShowsAToastThatWasReportedBeforeThePageOpened()
    {
        // "Deleted" is said on the list the user lands on: the toast waits in the service across the navigation.
        using var ctx = NewContext();
        var toasts = new Toasts();
        ctx.Services.AddSingleton(toasts);
        toasts.Ok("example-4b-mlx deleted.");

        var cut = ctx.Render<ToastHost>();

        Assert.Equal("example-4b-mlx deleted.", cut.Find("[data-testid=toast]").TextContent.Trim());
    }

    // ---- disabled with a reason ----

    [Fact]
    public void ActionButton_ThatIsOff_PrintsItsReasonNextToIt_AndTiesItWithAriaDescribedBy()
    {
        using var ctx = NewContext();
        int clicks = 0;
        var cut = ctx.Render<ActionButton>(p => p.Add(x => x.DisabledReason, "Needs a state reading").Add(x => x.Icon, "play")
            .Add(x => x.Small, true).Add(x => x.TestId, "start").Add(x => x.OnClick, () => clicks++).AddChildContent("Start"));

        var button = cut.Find("button");
        Assert.True(button.HasAttribute("disabled"));
        var why = cut.Find("[data-testid=start-why]");
        Assert.Equal("c-why-off", why.ClassName);
        Assert.Equal("Needs a state reading", why.TextContent);
        Assert.Equal(why.Id, button.GetAttribute("aria-describedby"));
        Assert.False(string.IsNullOrEmpty(why.Id));
        // The reason is text in the page, right before the button: not a tooltip, not hidden.
        Assert.Equal(why.Id, button.PreviousElementSibling!.Id);
        Assert.False(why.HasAttribute("hidden"));
        Assert.Null(button.GetAttribute("title"));
        Assert.Equal(0, clicks);
    }

    [Fact]
    public void ActionButton_ThatIsOn_HasNoReason_AndRunsItsHandlerOnce()
    {
        using var ctx = NewContext();
        int clicks = 0;
        var cut = ctx.Render<ActionButton>(p => p.Add(x => x.Kind, ButtonKind.Primary).Add(x => x.TestId, "add").Add(x => x.OnClick, () => clicks++).AddChildContent("Add model"));

        var button = cut.Find("button");
        Assert.Equal("c-btn c-btn--primary", button.ClassName);
        Assert.False(button.HasAttribute("disabled"));
        Assert.False(button.HasAttribute("aria-describedby"));
        Assert.Empty(cut.FindAll(".c-why-off"));
        button.Click();
        Assert.Equal(1, clicks);
    }

    [Fact]
    public void ActionButton_TwoOffButtons_HaveTheirOwnReasonIds()
    {
        using var ctx = NewContext();
        var a = ctx.Render<ActionButton>(p => p.Add(x => x.DisabledReason, "queued").AddChildContent("Queued"));
        var b = ctx.Render<ActionButton>(p => p.Add(x => x.DisabledReason, "wait until it is Stopped").AddChildContent("Start"));

        Assert.NotEqual(a.Find("button").GetAttribute("aria-describedby"), b.Find("button").GetAttribute("aria-describedby"));
    }

    [Theory]
    [InlineData(ButtonKind.Default, false, "c-btn")]
    [InlineData(ButtonKind.Ghost, true, "c-btn c-btn--ghost c-btn--sm")]
    [InlineData(ButtonKind.Danger, false, "c-btn c-btn--danger")]
    [InlineData(ButtonKind.ConfirmDanger, false, "c-btn c-btn--confirm-danger")]
    public void ActionButton_Kinds(ButtonKind kind, bool small, string expected)
    {
        using var ctx = NewContext();
        var cut = ctx.Render<ActionButton>(p => p.Add(x => x.Kind, kind).Add(x => x.Small, small).AddChildContent("Go"));
        Assert.Equal(expected, cut.Find("button").ClassName);
    }

    [Fact]
    public void ActionButton_AsALink_AndALinkThatIsOffBecomesAButtonWithTheReason()
    {
        using var ctx = NewContext();
        var link = ctx.Render<ActionButton>(p => p.Add(x => x.Href, "models/new").Add(x => x.Icon, "plus").AddChildContent("Add model"));
        Assert.Equal("models/new", link.Find("a.c-btn").GetAttribute("href"));
        Assert.NotNull(link.Find("a svg.icon"));

        var off = ctx.Render<ActionButton>(p => p.Add(x => x.Href, "chat?model=x").Add(x => x.DisabledReason, "start it first").AddChildContent("Chat"));
        Assert.Empty(off.FindAll("a"));
        Assert.True(off.Find("button").HasAttribute("disabled"));
        Assert.Equal("start it first", off.Find(".c-why-off").TextContent);
    }

    [Fact]
    public void ActionButton_IconOnly_NeedsAName()
    {
        using var ctx = NewContext();
        Assert.Throws<InvalidOperationException>(() => ctx.Render<ActionButton>(p => p.Add(x => x.IconOnly, true).Add(x => x.Icon, "close")));

        var named = ctx.Render<ActionButton>(p => p.Add(x => x.IconOnly, true).Add(x => x.Icon, "close").Add(x => x.Label, "Close").Add(x => x.Kind, ButtonKind.Ghost));
        Assert.Equal("Close", named.Find("button").GetAttribute("aria-label"));
        Assert.Equal("c-btn c-btn--ghost c-btn--icon", named.Find("button").ClassName);
    }

    // ---- states of a region ----

    private static IRenderedComponent<Region> RenderRegion(BunitContext ctx, RegionStatus status, bool withFragments = true) =>
        ctx.Render<Region>(p =>
        {
            p.AddCascadingValue(UiKit.C).Add(x => x.Status, status).Add(x => x.LoadingLabel, "Reading models and their live state…").Add(x => x.TestId, "region")
                .AddChildContent("<table class=\"c-tbl\" data-testid=\"content\"></table>");
            if (withFragments)
            {
                p.Add(x => x.Empty, "<div data-testid=\"empty\">No models yet</div>")
                    .Add(x => x.NoMatch, "<div data-testid=\"nomatch\">No model matches</div>")
                    .Add(x => x.Error, "<div data-testid=\"error\">Live state was not read</div>");
            }
        });

    [Theory]
    [InlineData(RegionStatus.Ready, "content")]
    [InlineData(RegionStatus.Empty, "empty")]
    [InlineData(RegionStatus.NoMatch, "nomatch")]
    [InlineData(RegionStatus.Error, "error")]
    public void Region_DrawsExactlyOneState_InPlaceOfTheContent(RegionStatus status, string shown)
    {
        using var ctx = NewContext();
        var cut = RenderRegion(ctx, status);

        foreach (string id in new[] { "content", "empty", "nomatch", "error" })
        {
            Assert.Equal(id == shown ? 1 : 0, cut.FindAll($"[data-testid={id}]").Count);
        }

        Assert.Empty(cut.FindAll(".c-skel"));
    }

    [Fact]
    public void Region_Loading_IsSkeletonLinesWithALabelForScreenReaders()
    {
        using var ctx = NewContext();
        var cut = RenderRegion(ctx, RegionStatus.Loading);

        var region = cut.Find("[data-testid=region]");
        Assert.Equal("status", region.GetAttribute("role"));
        Assert.Equal("true", region.GetAttribute("aria-busy"));
        Assert.Equal("loading", region.GetAttribute("data-region"));
        Assert.Equal("Reading models and their live state…", region.QuerySelector(".c-sr")!.TextContent);
        Assert.Equal(5, cut.FindAll(".c-skel").Count);
        Assert.All(cut.FindAll(".c-skel"), s => Assert.Equal("true", s.GetAttribute("aria-hidden")));
        Assert.Empty(cut.FindAll("[data-testid=content]"));
    }

    [Fact]
    public void Region_AStateWithoutItsFragment_FallsBackToTheContent()
    {
        using var ctx = NewContext();
        var cut = RenderRegion(ctx, RegionStatus.NoMatch, withFragments: false);
        Assert.Single(cut.FindAll("[data-testid=content]"));
    }

    [Fact]
    public void EmptyState_OptionC_TeachesAndOffersTheNextStep()
    {
        using var ctx = NewContext();
        var empty = ctx.Render<EmptyState>(p => p.AddCascadingValue(UiKit.C).Add(x => x.Title, "No models yet").Add(x => x.TestId, "e")
            .Add(x => x.ChildContent, "A model is a checkpoint plus the settings to serve it on one node.")
            .Add(x => x.Actions, "<a class=\"c-btn c-btn--primary\" href=\"models/new\">Add model</a>"));

        var root = empty.Find("[data-testid=e]");
        Assert.Equal("c-empty", root.ClassName);
        Assert.Equal("empty", root.GetAttribute("data-empty"));
        Assert.Equal(["svg", "H3", "P", "DIV"], root.Children.Select(c => c.TagName));
        Assert.Equal("No models yet", root.QuerySelector("h3")!.TextContent);
        Assert.Equal("models/new", root.QuerySelector(".c-btns a")!.GetAttribute("href"));

        var noMatch = ctx.Render<EmptyState>(p => p.AddCascadingValue(UiKit.C).Add(x => x.Title, "No model matches").Add(x => x.NoMatch, true)
            .Add(x => x.Actions, "<button class=\"c-btn\">Clear the find box</button>"));
        Assert.Equal("no-match", noMatch.Find(".c-empty").GetAttribute("data-empty"));
        Assert.Contains("m20 20-3.5-3.5", noMatch.Find(".c-empty svg").InnerHtml, StringComparison.Ordinal); // the search icon
        Assert.True(IconPaths.Has("search") && IconPaths.Has("user"));
    }

    [Theory]
    [InlineData(Tone.Failed, "c-callout c-callout--bad", "alert")]
    [InlineData(Tone.Busy, "c-callout c-callout--warn", "status")]
    [InlineData(Tone.Ready, "c-callout c-callout--ok", "status")]
    [InlineData(Tone.Idle, "c-callout c-callout--info", "status")]
    public void Callout_SaysWhatHappened_Why_AndTheNextAction(Tone tone, string css, string role)
    {
        using var ctx = NewContext();
        var cut = ctx.Render<Callout>(p => p.Add(x => x.Tone, tone).Add(x => x.Title, "Live state was not read").Add(x => x.Announce, true).Add(x => x.TestId, "c")
            .AddChildContent("The status service did not answer within 5 s.")
            .Add(x => x.Actions, "<button class=\"c-btn c-btn--sm\">Read again</button>"));

        var callout = cut.Find("[data-testid=c]");
        Assert.Equal(css, callout.ClassName);
        Assert.Equal(role, callout.GetAttribute("role"));
        Assert.Equal(["svg", "DIV", "DIV", "DIV"], callout.Children.Select(c => c.TagName));
        Assert.Equal(["c-ct", "c-cb c-why", "c-btns"], callout.Children.Skip(1).Select(c => c.ClassName));
        Assert.Equal("Live state was not read", callout.QuerySelector(".c-ct")!.TextContent);

        // A notice that is part of the page from the start is not announced.
        var quiet = ctx.Render<Callout>(p => p.Add(x => x.Tone, tone).Add(x => x.Title, "Start queued"));
        Assert.False(quiet.Find(".c-callout").HasAttribute("role"));
    }

    // ---- option C looks of the older shared parts ----

    [Fact]
    public void PageHeader_OptionC_IsOneLine_Title_Stamp_Context_Actions()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<PageHeader>(p => p.AddCascadingValue(UiKit.C).Add(x => x.Title, "Models")
            .Add(x => x.Stamp, "6 models · 3 nodes · figures 3 s old")
            .Add(x => x.Subtitle, "whole fleet")
            .Add(x => x.Actions, "<a class=\"c-btn c-btn--primary\" href=\"models/new\">Add model</a>"));

        var head = cut.Find(".c-pagehead");
        Assert.Equal(["H1", "SPAN", "SPAN", "DIV"], head.Children.Select(c => c.TagName));
        Assert.Equal(["c-stamp", "c-sub", "c-btns"], head.Children.Skip(1).Select(c => c.ClassName));
        Assert.Equal("Models", cut.Find("h1[data-testid=page-title]").TextContent);
        Assert.Equal("-1", cut.Find("h1").GetAttribute("tabindex")); // focus lands here after a navigation
        Assert.Empty(cut.FindAll(".page-header-back")); // the sub-menu says where the page is
    }

    [Fact]
    public void Pager_OptionC_AlwaysStatesTheRange_AndOffersOnlyTheMovesThatExist()
    {
        using var ctx = NewContext();
        int page = 1;
        var one = ctx.Render<Pager>(p => p.AddCascadingValue(UiKit.C).Add(x => x.Total, 6).Add(x => x.QueryPrefix, "").Add(x => x.TestId, "pg")
            .AddChildContent("<span>Groups are never split across pages.</span>"));
        Assert.Equal("1–6 of 6", one.Find("[data-testid=pg-range]").TextContent);
        Assert.Equal("Rows per page", one.Find("select.c-input").GetAttribute("aria-label"));
        Assert.Empty(one.FindAll("button"));
        Assert.Contains("Groups are never split", one.Find("nav.c-pager").TextContent, StringComparison.Ordinal);

        var many = ctx.Render<Pager>(p => p.AddCascadingValue(UiKit.C).Add(x => x.Total, 60).Add(x => x.Page, page).Add(x => x.PageChanged, v => page = v)
            .Add(x => x.QueryPrefix, "").Add(x => x.TestId, "pg"));
        Assert.Equal("1–25 of 60", many.Find("[data-testid=pg-range]").TextContent);
        Assert.Empty(many.FindAll("[data-testid=pg-prev]")); // the first page has no Previous, so nothing is disabled
        Assert.Empty(many.FindAll("button[disabled]"));
        many.Find("[data-testid=pg-next]").Click();
        Assert.Equal(2, page);

        many.Render(p => p.Add(x => x.Page, 3));
        Assert.Equal("51–60 of 60", many.Find("[data-testid=pg-range]").TextContent);
        Assert.Empty(many.FindAll("[data-testid=pg-next]"));
        Assert.Equal("Previous page", many.Find("[data-testid=pg-prev]").GetAttribute("aria-label"));
    }

    [Fact]
    public void Pager_WithoutAScope_StatesTheRangeEvenWhenEverythingFits()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<Pager>(p => p.Add(x => x.Total, 6).Add(x => x.QueryPrefix, ""));
        Assert.Equal("1–6 of 6", cut.Find("nav.c-pager [aria-live=polite]").TextContent);
        Assert.Empty(cut.FindAll("nav button"));
    }

    [Fact]
    public void Tabs_OptionC_KeepRolesSelectionCountsAndTheReasonOfATabThatIsOff()
    {
        using var ctx = NewContext();
        string selected = "overview";
        IReadOnlyList<TabItem> items =
        [
            new("overview", "Overview"),
            new("services", "Services", Count: 11, CountNoun: "services"),
            new("gpus", "GPUs", Disabled: true, DisabledReason: "unified memory: no separate GPUs"),
        ];
        var cut = ctx.Render<Tabs>(p => p.AddCascadingValue(UiKit.C).Add(x => x.Items, items).Add(x => x.SelectedId, selected)
            .Add(x => x.SelectedIdChanged, v => selected = v).Add(x => x.AriaLabel, "Node pages").Add(x => x.TestId, "t")
            .Add(x => x.ChildContent, id => $"<p data-testid=\"pane\">{id}</p>"));

        var list = cut.Find("[role=tablist]");
        Assert.Equal("c-tabs", list.ClassName);
        Assert.True(list.HasAttribute("data-roving-tabs")); // js/shell.js moves focus with the arrow keys
        var tabs = cut.FindAll("[role=tab]");
        Assert.Equal(["true", "false", "false"], tabs.Select(t => t.GetAttribute("aria-selected")));
        Assert.Equal(["0", "-1", "-1"], tabs.Select(t => t.GetAttribute("tabindex")));
        Assert.Equal("11", cut.Find("[data-testid=t-tab-services-count]").TextContent);
        var panel = cut.Find("[role=tabpanel]");
        Assert.Equal(tabs[0].GetAttribute("aria-controls"), panel.Id);
        Assert.Equal("overview", cut.Find("[data-testid=pane]").TextContent);

        var off = tabs[2];
        Assert.True(off.HasAttribute("disabled"));
        var why = cut.Find($"#{off.GetAttribute("aria-describedby")}");
        Assert.Equal("unified memory: no separate GPUs", why.TextContent);
        Assert.Equal("c-why-off", why.ClassName);

        tabs[1].Click();
        Assert.Equal("services", selected);

        var seg = ctx.Render<Tabs>(p => p.AddCascadingValue(UiKit.C).Add(x => x.Items, items).Add(x => x.SelectedId, "overview")
            .Add(x => x.AriaLabel, "View").Add(x => x.Variant, TabsVariant.Segmented));
        Assert.Equal("c-seg", seg.Find("[role=tablist]").ClassName);
    }

    [Fact]
    public void RowMenu_OptionC_IsAMenuButtonWithANameAndAPopover()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<RowMenu>(p => p.AddCascadingValue(UiKit.C).Add(x => x.Id, "kit example-8b").Add(x => x.Label, "More actions for example-8b-instruct")
            .Add(x => x.TestId, "more").AddChildContent("<a role=\"menuitem\" tabindex=\"-1\" href=\"models/example-8b/logs\">Logs</a>"));

        var button = cut.Find("[data-testid=more]");
        Assert.Equal("c-btn c-btn--sm c-btn--ghost c-btn--icon", button.ClassName);
        Assert.Equal("More actions for example-8b-instruct", button.GetAttribute("aria-label"));
        Assert.Equal("menu", button.GetAttribute("aria-haspopup"));
        Assert.True(button.HasAttribute("data-row-menu-trigger")); // keys and focus: js/shell.js
        var menu = cut.Find("[role=menu]");
        Assert.Equal("c-pop", menu.ClassName);
        Assert.True(menu.HasAttribute("popover"));
        Assert.Equal(menu.Id, button.GetAttribute("popovertarget"));
        Assert.Equal("rowmenu-kit-example-8b", menu.Id);
        Assert.Equal("c-menu", cut.Find("span").ClassName);
    }

    [Fact]
    public void Drawer_OptionC_SlidesOverAScrim_WithANamedCloseButton_AndIsEmptyWhileClosed()
    {
        using var ctx = NewContext();
        int closed = 0;
        var cut = ctx.Render<Drawer>(p => p.AddCascadingValue(UiKit.C).Add(x => x.Open, true).Add(x => x.TitleId, "act-title").Add(x => x.Width, "400px")
            .Add(x => x.Header, "<h2 id=\"act-title\">Activity</h2>").Add(x => x.Footer, "<a class=\"c-btn\" href=\"jobs\">All jobs</a>")
            .Add(x => x.OnClose, () => closed++).Add(x => x.TestId, "d").AddChildContent("<p>Needs you</p>"));

        var drawer = cut.Find("aside");
        Assert.Equal("c-ui c-drawer c-open", drawer.ClassName);
        Assert.Equal("--w:400px", drawer.GetAttribute("style"));
        Assert.Equal("act-title", drawer.GetAttribute("aria-labelledby"));
        Assert.False(drawer.HasAttribute("aria-hidden"));
        Assert.Equal(["HEADER", "DIV", "FOOTER"], drawer.Children.Select(c => c.TagName));
        Assert.Equal("c-scrim c-open", cut.Find(".c-scrim").ClassName);
        Assert.Equal("Close", cut.Find("[data-testid=d-close]").GetAttribute("aria-label"));

        cut.Find("[data-testid=d-close]").Click();
        Assert.Equal(1, closed);
        drawer.KeyDown("Escape");
        Assert.Equal(2, closed);

        cut.Render(p => p.Add(x => x.Open, false));
        Assert.Equal("c-ui c-drawer", cut.Find("aside").ClassName);
        Assert.Equal("true", cut.Find("aside").GetAttribute("aria-hidden"));
        Assert.Empty(cut.Find("aside").Children);
        Assert.Equal("c-scrim", cut.Find(".c-scrim").ClassName);
    }

    [Fact]
    public void Drawer_WithoutAScope_IsOptionCsDrawerOverAScrim()
    {
        using var ctx = NewContext();
        var cut = ctx.Render<Drawer>(p => p.Add(x => x.Open, true).Add(x => x.TitleId, "t").AddChildContent("<p>x</p>"));
        Assert.NotNull(cut.Find("aside.c-ui.c-drawer.c-open"));
        Assert.NotNull(cut.Find(".c-scrim.c-open"));
        Assert.Empty(cut.FindAll(".side-panel"));
    }

    [Fact]
    public void CClass_Span_AndTones()
    {
        Assert.Equal("c-s4", CClass.Span(4));
        Assert.Equal("c-s8 c-w6", CClass.Span(8, 6));
        Assert.Null(CClass.Span(0));
        Assert.Equal("c-w3", CClass.Span(0, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => CClass.Span(4, 10));
        Assert.Equal(["idle", "ready", "busy", "failed"], new[] { Tone.Idle, Tone.Ready, Tone.Busy, Tone.Failed }.Select(CClass.Slug));
        Assert.Equal([null, "c-ok", "c-warn", "c-bad"], new[] { Tone.Idle, Tone.Ready, Tone.Busy, Tone.Failed }.Select(CClass.ToneClass));
        Assert.Equal("a b", CClass.Join("a", null, " ", "b"));
    }
}
