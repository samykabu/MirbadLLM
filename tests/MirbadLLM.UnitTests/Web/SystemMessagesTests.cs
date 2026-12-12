using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.Orchestration.Recovery;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Layout;
using MirbadLLM.Web.Components.Ui;
using FakeModelRegistry = MirbadLLM.UnitTests.Orchestration.Fakes.FakeModelRegistry;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

namespace MirbadLLM.UnitTests.Web;

/// <summary>
/// The system messages of redesign option C, phase 1 (docs/design/2026-12-redesign/option-c/phase1/messages.md): the
/// recovery notices, the pause notice with its stop dialog, and What's new. The takeover notice is in
/// <see cref="TakeoverBannerTests"/>; the reconnect dialog and the page error bar in <see cref="HardeningTests"/>.
/// </summary>
public sealed partial class SystemMessagesTests
{
    // ---- recovery (changes.md 1.12, missed.md 1.16) -------------------------------------------------------------------

    [Fact]
    public void RecoveryMode_IsAnAlertBannerThatNeedsActionFirst_WithAButtonToRestore()
    {
        using var ctx = new BunitContext();
        ctx.Services.AddSingleton(new MasterBoot(RecoveryMode.FleetRestore));

        var cut = ctx.Render<RecoveryBanner>();

        var banner = cut.Find("[data-testid=recovery-mode-banner]");
        Assert.Equal(["c-ui", "c-banner", "c-banner--bad"], banner.ClassList);
        Assert.Equal("alert", banner.GetAttribute("role"));
        Assert.True(banner.HasAttribute("data-needs-action")); // contract 4: the tour waits for it
        Assert.Equal("Recovery mode.", banner.QuerySelector("b")!.TextContent);
        var restore = cut.Find("a[data-testid=recovery-open-restore]");
        Assert.Equal(("Open Restore", ObjectLinks.Restore), (restore.TextContent, restore.GetAttribute("href")));
        Assert.Empty(cut.FindAll("[data-testid=recovery-option-warning]"));
    }

    [Fact]
    public void TheRecoveryOptionStillSet_IsAStatusLine_NotAnAlert_AndTheTourDoesNotWaitForIt()
    {
        using var ctx = new BunitContext();
        ctx.Services.AddSingleton(new MasterBoot(RecoveryMode.None, RecoveryOptionStillSet: true));

        var cut = ctx.Render<RecoveryBanner>();

        var banner = cut.Find("[data-testid=recovery-option-warning]");
        Assert.Equal(["c-ui", "c-banner", "c-banner--warn"], banner.ClassList);
        Assert.Equal("status", banner.GetAttribute("role"));
        Assert.False(banner.HasAttribute("data-needs-action"));
        Assert.Contains("the option is ignored. Remove it from the master's configuration.", banner.TextContent, StringComparison.Ordinal);
        Assert.Equal(ObjectLinks.Restore, cut.Find("a[data-testid=recovery-option-restore]").GetAttribute("href"));
        Assert.Empty(cut.FindAll("[role=alert]"));
    }

    [Fact]
    public void ANormalBoot_ShowsNoRecoveryNotice()
    {
        using var ctx = new BunitContext();
        ctx.Services.AddSingleton(MasterBoot.Normal);

        Assert.Equal("", ctx.Render<RecoveryBanner>().Markup.Trim());
        using var bare = new BunitContext(); // a host without the boot record
        Assert.Equal("", bare.Render<RecoveryBanner>().Markup.Trim());
    }

    // ---- API paused (changes.md 1.13) -----------------------------------------------------------------------------------

    private static IRenderedComponent<MaintenanceBanner> Paused(BunitContext ctx, params MaintenanceState[] windows)
    {
        ctx.JSInterop.Mode = JSRuntimeMode.Loose; // the confirm dialog opens through its script
        var maintenance = new MaintenanceModeService();
        foreach (var window in windows)
        {
            maintenance.Enter(window);
        }

        ctx.Services.AddSingleton<IMaintenanceMode>(maintenance);
        ctx.Services.AddSingleton<IModelRegistry>(new FakeModelRegistry());
        return ctx.Render<MaintenanceBanner>();
    }

    private static MaintenanceState Window(string jobId, string kind, string model, string? node = null, IReadOnlyList<string>? paused = null) =>
        new(jobId, kind, model, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(5), node, paused);

    [Fact]
    public void ThePauseNotice_IsAStatusBanner_AndStopAsksBeforeAnythingIsStopped()
    {
        using var ctx = new BunitContext();
        var cut = Paused(ctx, Window("job-1", MaintenanceJobKinds.Tuning, "qwen"));

        var banner = cut.Find("[data-testid=maintenance-banner]");
        Assert.Equal(["c-ui", "c-banner", "c-banner--warn"], banner.ClassList);
        Assert.Equal("status", banner.GetAttribute("role"));
        Assert.False(banner.HasAttribute("data-needs-action"));
        Assert.Equal("tuning", banner.GetAttribute("data-kind"));
        Assert.Equal("API paused for tuning: about 5 min left.", banner.QuerySelector("b")!.TextContent);
        Assert.Equal(
            $"API paused for tuning: about 5 min left. MirbadLLM is running a tuning run on qwen; the API is paused until about {banner.QuerySelector("time")!.TextContent}. Clients get 503 with a Retry-After.",
            Squash(banner.QuerySelector(":scope > span")!.TextContent));
        var stop = cut.Find("[data-testid=maintenance-stop]");
        Assert.Equal(("Stop tuning…", "dialog"), (stop.TextContent.Trim(), stop.GetAttribute("aria-haspopup")));
        Assert.Equal("false", cut.Find("[data-testid=maintenance-stop-dialog]").GetAttribute("data-open"));

        stop.Click();

        var dialog = cut.Find("[data-testid=maintenance-stop-dialog]");
        Assert.Equal("true", dialog.GetAttribute("data-open"));
        Assert.Equal(["c-ui", "c-dlg"], dialog.ClassList); // option C's dialog, whatever page is under it
        Assert.Equal("Stop the tuning run on qwen?", dialog.QuerySelector("header h2")!.TextContent);
        // What is cancelled, what restarts, what is kept.
        string body = Squash(dialog.QuerySelector(".c-db")!.TextContent);
        Assert.Contains("The candidate being measured is cancelled and qwen restarts with its saved settings.", body, StringComparison.Ordinal);
        Assert.Contains("then the API serves again.", body, StringComparison.Ordinal);
        Assert.Contains("The candidates measured so far, on the model's Tune page, in a run that reads Cancelled", body, StringComparison.Ordinal);
        Assert.Equal("Stop tuning", cut.Find("[data-testid=maintenance-stop-dialog-confirm]").TextContent.Trim());
        Assert.Equal("Keep it running", cut.Find("[data-testid=maintenance-stop-dialog-cancel]").TextContent.Trim());

        // Keep it running: the dialog closes and the notice is as it was.
        cut.Find("[data-testid=maintenance-stop-dialog-cancel]").Click();
        Assert.Equal("false", cut.Find("[data-testid=maintenance-stop-dialog]").GetAttribute("data-open"));
        Assert.Equal("Stop tuning…", cut.Find("[data-testid=maintenance-stop]").TextContent.Trim());
        Assert.False(cut.Find("[data-testid=maintenance-stop]").HasAttribute("aria-disabled"));
    }

    [Fact]
    public void ABenchmarksStopDialog_SaysNothingRestarts_AndNamesTheNodeThatServesAgain()
    {
        using var ctx = new BunitContext();
        var cut = Paused(ctx, Window("job-1", MaintenanceJobKinds.Benchmark, "gemma", "office"));

        cut.Find("[data-testid=maintenance-stop]").Click();

        var dialog = cut.Find("[data-testid=maintenance-stop-dialog]");
        Assert.Equal("Stop the benchmark on gemma?", dialog.QuerySelector("header h2")!.TextContent);
        string body = Squash(dialog.QuerySelector(".c-db")!.TextContent);
        Assert.Contains("The measurement in progress is cancelled and is not saved. No model restarts: gemma keeps running as it is.", body, StringComparison.Ordinal);
        Assert.Contains("the models on office serve again.", body, StringComparison.Ordinal);
    }

    [Fact]
    public void AStopThatStopsNothing_StaysInTheDialogAndSaysSo()
    {
        // The job ended between the notice's last read and the click: nothing takes the cancellation.
        using var ctx = new BunitContext();
        var cut = Paused(ctx, Window("job-1", MaintenanceJobKinds.Benchmark, "qwen"));

        cut.Find("[data-testid=maintenance-stop]").Click();
        cut.Find("[data-testid=maintenance-stop-dialog-confirm]").Click();

        Assert.Equal("true", cut.Find("[data-testid=maintenance-stop-dialog]").GetAttribute("data-open"));
        Assert.Equal(
            "Nothing was stopped: no benchmark on qwen is running any more. The notice goes away when its pause ends.",
            cut.Find("[data-testid=maintenance-stop-dialog-refusal] .c-ct").TextContent.Trim());
        Assert.Equal("Stop benchmark…", cut.Find("[data-testid=maintenance-stop]").TextContent.Trim()); // not "Stopping…"
    }

    [Fact]
    public void AServingRestorationWindow_NamesThePausedModelsAndOpensTheJob_WithNothingToStop()
    {
        // Phase 0 defect: the notice said "running a benchmark on serving restoration" and its Stop called
        // CancelJob("recover-…"), which matches no job. The window is the one a benchmark job holds on its node until
        // the models it paused are back (ModelJobService.HoldScenarioRecoveryWindow).
        using var ctx = new BunitContext();
        string id = ModelJobService.ScenarioRecoveryWindowPrefix + "0123456789abcdef0123456789abcdef";
        var window = Window(id, MaintenanceJobKinds.Benchmark, "serving restoration", "dgx", ["fake-coder", "fake-chat"]);
        var cut = Paused(ctx, window);

        var banner = cut.Find("[data-testid=maintenance-banner]");
        Assert.Equal("restoration", banner.GetAttribute("data-kind"));
        // The text as the browser shows it: Razor drops line breaks around code blocks, so the spaces are checked too.
        Assert.Equal(
            "dgx: a benchmark job has not restored its models yet. fake-coder, fake-chat are paused until the job has put back what dgx served. " +
            "Clients of a paused model get 503 with a Retry-After. Models on other nodes keep serving. " +
            "The job's page shows the restoration and has Retry serving restoration when it reads Recovery required.",
            Squash(banner.QuerySelector(":scope > span")!.TextContent));
        string text = Squash(banner.TextContent);
        Assert.DoesNotContain("serving restoration;", text, StringComparison.Ordinal);
        Assert.DoesNotContain("running a benchmark", text, StringComparison.Ordinal);
        Assert.DoesNotContain(" left", text, StringComparison.Ordinal); // its end is not an estimate of anything
        Assert.Empty(banner.QuerySelectorAll("time"));
        Assert.Equal(
            [("fake-coder", ObjectLinks.Model("fake-coder")), ("fake-chat", ObjectLinks.Model("fake-chat"))],
            banner.QuerySelectorAll("[data-testid=maintenance-paused] a").Select(a => (a.TextContent, a.GetAttribute("href")!)).ToArray());

        // What the operator can do: open the job. No button that does nothing.
        Assert.Empty(cut.FindAll("[data-testid=maintenance-stop]"));
        var open = Assert.Single(banner.QuerySelectorAll(".c-btns > *"));
        Assert.Equal(("Open job", ObjectLinks.Paused(window)), (open.TextContent, open.GetAttribute("href")));
    }

    [Fact]
    public void TheRecoveryModeWindow_SaysWhyTheApiIsPaused_WithoutATimeOrAStop_AndOpensRestore()
    {
        // The window recovery mode holds has an estimate that rolls forward for as long as the mode lasts.
        using var ctx = new BunitContext();
        var cut = Paused(ctx, Window("restore-1", MaintenanceJobKinds.Restore, "fleet"));

        var banner = cut.Find("[data-testid=maintenance-banner]");
        Assert.Equal("restore", banner.GetAttribute("data-kind"));
        Assert.Equal("API paused while this master is in recovery mode.", banner.QuerySelector("b")!.TextContent);
        Assert.Empty(banner.QuerySelectorAll("time"));
        Assert.DoesNotContain(" left", banner.TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=maintenance-stop]"));
        Assert.Empty(cut.FindAll("[data-testid=maintenance-view]"));
        var restore = Assert.Single(banner.QuerySelectorAll(".c-btns > *"));
        Assert.Equal(("Open Restore", ObjectLinks.Restore), (restore.TextContent, restore.GetAttribute("href")));
    }

    // ---- What's new (changes.md 1.14, missed.md 1.15) ---------------------------------------------------------------------

    private const string Module = "./Components/Layout/WhatsNew.razor.js";
    private const string Seen = "aaaaaaa0000";
    private const string Current = "ddddddd3333";

    /// <summary>Three merged changes after the build the browser saw: nine lines, newest first a1 a2 f1 | a3 c1 c2 | f2 f3 c3 c4 c5.</summary>
    private static ReleaseNotes Notes() => new(
    [
        new ReleaseEntry { Number = 10, Commit = Seen, MergedAt = Day(1), Added = ["old"] },
        new ReleaseEntry { Number = 11, Commit = "bbbbbbb1111", MergedAt = Day(2), Fixed = ["f2", "f3"], Changed = ["c3", "c4", "c5"] },
        new ReleaseEntry { Number = 12, Commit = "ccccccc2222", MergedAt = Day(3), Url = "https://example.test/pull/12", Added = ["a3"], Changed = ["c1", "c2"] },
        new ReleaseEntry { Number = 13, Commit = Current, MergedAt = Day(4), Added = ["a1", "a2"], Fixed = ["f1"] },
    ]);

    private static DateTimeOffset Day(int day) => new(2026, 12, day, 0, 0, 0, TimeSpan.Zero);

    private static (IRenderedComponent<WhatsNew> Cut, BunitJSModuleInterop Js) WhatsNewWith(BunitContext ctx, ReleaseNotes? notes, string? seen, bool storeRefuses = false)
    {
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var module = ctx.JSInterop.SetupModule(Module);
        module.Mode = JSRuntimeMode.Loose;
        var read = ctx.JSInterop.Setup<string?>("localStorage.getItem", WhatsNew.StorageKey);
        if (storeRefuses)
        {
            read.SetException(new JSException("The operation is insecure."));
        }
        else
        {
            read.SetResult(seen);
        }

        if (notes is not null)
        {
            ctx.Services.AddSingleton(notes);
        }

        return (ctx.Render<WhatsNew>(p => p.Add(w => w.Build, Current)), module);
    }

    private static string[] Lines(IRenderedComponent<WhatsNew> cut, string group) =>
        [.. cut.FindAll($"[data-testid=whats-new-notes-{group}] li").Select(li => Squash(li.TextContent))];

    private static string Head(IRenderedComponent<WhatsNew> cut, string group) =>
        Squash(cut.Find($"[data-testid=whats-new-notes-{group}] > b").TextContent);

    [Fact]
    public void AfterAnUpdate_WhatsNewHoldsTheSixNewestLinesAcrossGroups_AndEachGroupSaysNOfM()
    {
        using var ctx = new BunitContext();
        var (cut, _) = WhatsNewWith(ctx, Notes(), Seen);

        var notice = cut.Find("[data-testid=whats-new]");
        Assert.Equal(["c-ui", "c-callout", "c-callout--info", "c-whatsnew"], notice.ClassList);
        Assert.Equal("status", notice.GetAttribute("role"));
        Assert.StartsWith("MirbadLLM was updated to", Squash(cut.Find("#whats-new-title").TextContent), StringComparison.Ordinal);
        Assert.Equal("· 11 changes since this browser last saw it. 6 are below, the newest first; the full list is on Releases.",
            cut.Find("[data-testid=whats-new-summary]").TextContent);

        // Owner's decision, 12 Dec 2026: the six newest lines, change by change, whatever their group. #13 gives
        // a1, a2 and f1, #12 gives a3, c1 and c2, and #11 is not reached.
        Assert.Equal(WhatsNew.LineLimit, cut.FindAll("[data-testid=whats-new-notes] li").Count);
        Assert.Equal("Added · 3 of 3", Head(cut, "added"));
        Assert.Equal(["#13 a1", "#13 a2", "#12 a3"], Lines(cut, "added"));
        Assert.Equal("Fixed · 1 of 3", Head(cut, "fixed"));
        Assert.Equal(["#13 f1"], Lines(cut, "fixed"));
        Assert.Equal("Changed · 2 of 5", Head(cut, "changed"));
        Assert.Equal(["#12 c1", "#12 c2"], Lines(cut, "changed"));
        Assert.DoesNotContain("old", notice.TextContent, StringComparison.Ordinal); // the build the browser saw is not news
        Assert.Equal("https://example.test/pull/12", cut.Find("[data-testid=whats-new-notes-changed] li a").GetAttribute("href"));
        Assert.Equal("releases", cut.Find("[data-testid=whats-new-releases]").GetAttribute("href"));
        Assert.Contains("opens once per browser after an update, and not on a first visit", cut.Find("[data-testid=whats-new-how]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void AGroupWhoseLinesAreNotAmongTheNewestStillSaysItsCount_AndAShortListIsShownWhole()
    {
        using var ctx = new BunitContext();
        var notes = new ReleaseNotes(
        [
            new ReleaseEntry { Number = 10, Commit = Seen, MergedAt = Day(1) },
            new ReleaseEntry { Number = 11, Commit = Current, MergedAt = Day(2), Added = ["a1", "a2", "a3", "a4", "a5", "a6", "a7"], Fixed = ["f1"] },
        ]);
        var (cut, _) = WhatsNewWith(ctx, notes, Seen);

        Assert.Equal("Added · 6 of 7", Head(cut, "added"));
        Assert.Equal("Fixed · 0 of 1", Head(cut, "fixed"));
        Assert.Empty(Lines(cut, "fixed"));
        Assert.Empty(cut.FindAll("[data-testid=whats-new-notes-changed]")); // a group without lines is not drawn
        Assert.Equal(WhatsNew.LineLimit, cut.FindAll("[data-testid=whats-new-notes] li").Count);

        using var few = new BunitContext();
        var two = new ReleaseNotes(
        [
            new ReleaseEntry { Number = 10, Commit = Seen, MergedAt = Day(1) },
            new ReleaseEntry { Number = 11, Commit = Current, MergedAt = Day(2), Fixed = ["f1", "f2"] },
        ]);
        var (all, _) = WhatsNewWith(few, two, Seen);
        Assert.Equal("· 2 changes since this browser last saw it.", all.Find("[data-testid=whats-new-summary]").TextContent);
        Assert.Equal("Fixed · 2 of 2", Head(all, "fixed"));
    }

    [Fact]
    public async Task GotIt_RemembersTheBuild_AndHelpOpensTheNoticeAgain()
    {
        using var ctx = new BunitContext();
        var (cut, js) = WhatsNewWith(ctx, Notes(), Seen);
        // The Help menu's entry (data-whatsnew-open) is heard by the notice's script, which calls ShowAgainAsync.
        Assert.Single(js.Invocations, i => i.Identifier == "listen");
        Assert.Contains("event.target.closest(\"[data-whatsnew-open]\")", RepoFile("src/MirbadLLM.Web/Components/Layout/WhatsNew.razor.js"), StringComparison.Ordinal);
        Assert.Contains("dotnet.invokeMethodAsync(\"ShowAgainAsync\")", RepoFile("src/MirbadLLM.Web/Components/Layout/WhatsNew.razor.js"), StringComparison.Ordinal);
        // The same script keeps the keyboard on the page when a notice above it goes away with the focused button
        // (seen in the browser; a script, so only its presence is checked here).
        Assert.Contains("main.focus({ preventScroll: true });", RepoFile("src/MirbadLLM.Web/Components/Layout/WhatsNew.razor.js"), StringComparison.Ordinal);

        cut.Find("[data-testid=whats-new-dismiss]").Click();

        Assert.Empty(cut.FindAll("[data-testid=whats-new]"));
        var stored = Assert.Single(ctx.JSInterop.Invocations, i => i.Identifier == "localStorage.setItem");
        Assert.Equal([WhatsNew.StorageKey, Current], stored.Arguments);
        Assert.DoesNotContain(js.Invocations, i => i.Identifier == "backToHelp"); // it opened by itself: no focus to give back

        await cut.InvokeAsync(() => cut.Instance.ShowAgainAsync());

        var notice = cut.Find("[data-testid=whats-new]");
        Assert.Equal("true", notice.GetAttribute("data-asked"));
        Assert.Equal("-1", notice.GetAttribute("tabindex")); // the focus moves to it
        Assert.StartsWith("What's new in MirbadLLM", Squash(cut.Find("#whats-new-title").TextContent), StringComparison.Ordinal);
        Assert.Equal(WhatsNew.LineLimit, cut.FindAll("[data-testid=whats-new-notes] li").Count);

        cut.Find("[data-testid=whats-new-dismiss]").Click();

        Assert.Empty(cut.FindAll("[data-testid=whats-new]"));
        Assert.Single(js.Invocations, i => i.Identifier == "backToHelp"); // Help asked for it: the focus returns there
    }

    [Fact]
    public async Task AFirstVisit_OnlyRemembersTheBuild_AndTheNoticeSaysSoWhenHelpOpensIt()
    {
        using var ctx = new BunitContext();
        var (cut, _) = WhatsNewWith(ctx, Notes(), seen: null);

        Assert.Empty(cut.FindAll("[data-testid=whats-new]"));
        var stored = Assert.Single(ctx.JSInterop.Invocations, i => i.Identifier == "localStorage.setItem");
        Assert.Equal([WhatsNew.StorageKey, Current], stored.Arguments);

        await cut.InvokeAsync(() => cut.Instance.ShowAgainAsync());

        // The latest changes of this build: the notes hold twelve lines, the notice six of them.
        Assert.Equal("· the latest 12 changes up to this build. 6 are below, the newest first; the full list is on Releases.",
            cut.Find("[data-testid=whats-new-summary]").TextContent);
        Assert.Equal("Added · 3 of 4", Head(cut, "added"));
        Assert.Contains("not on a first visit, which only remembers the build", cut.Find("[data-testid=whats-new-how]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ABrowserThatCannotStoreTheMarker_GetsNoNoticeByItself_AndTheNoticeSaysWhy()
    {
        using var ctx = new BunitContext();
        var (cut, _) = WhatsNewWith(ctx, Notes(), seen: null, storeRefuses: true);

        Assert.Empty(cut.FindAll("[data-testid=whats-new]"));
        Assert.DoesNotContain(ctx.JSInterop.Invocations, i => i.Identifier == "localStorage.setItem");

        await cut.InvokeAsync(() => cut.Instance.ShowAgainAsync());

        Assert.Equal(WhatsNew.LineLimit, cut.FindAll("[data-testid=whats-new-notes] li").Count);
        Assert.Equal(
            "This browser does not let MirbadLLM store which build it has seen, so this notice does not open by itself here. Help › What's new opens it.",
            cut.Find("[data-testid=whats-new-how]").TextContent);
    }

    [Fact]
    public async Task ABuildWithoutNotes_ShowsNothingByItself_AndHelpStillGetsAnAnswer()
    {
        using var ctx = new BunitContext();
        var (cut, _) = WhatsNewWith(ctx, notes: null, Seen);

        Assert.Empty(cut.FindAll("[data-testid=whats-new]"));

        await cut.InvokeAsync(() => cut.Instance.ShowAgainAsync());

        Assert.Equal("· this build carries no release notes. Releases shows what this master runs.", cut.Find("[data-testid=whats-new-summary]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=whats-new-notes]"));
        Assert.NotNull(cut.Find("[data-testid=whats-new-releases]"));
    }

    [Fact]
    public void TheSameBuild_ShowsNothing()
    {
        using var ctx = new BunitContext();
        var (cut, _) = WhatsNewWith(ctx, Notes(), seen: Current[..7]);

        Assert.Empty(cut.FindAll("[data-testid=whats-new]"));
        Assert.DoesNotContain(ctx.JSInterop.Invocations, i => i.Identifier == "localStorage.setItem");
    }

    // ---- shared rules ---------------------------------------------------------------------------------------------------

    [Fact]
    public void TheNoticesOwnRulesAreInTheirSectionOfTheStylesheet_AndTheTourKnowsEveryBanner()
    {
        string c = RepoFile("src/MirbadLLM.Web/wwwroot/c.css");
        int section = c.IndexOf("product additions, phase 1: system messages", StringComparison.Ordinal);
        Assert.True(section > 0);
        // Every notice is rebuilt, so the padding the frame gave a notice that was not is gone; a box above the page
        // (What's new, a tip) gets the page's side room, and a closed dialog takes none.
        Assert.DoesNotContain(".c-notices:has(", c, StringComparison.Ordinal);
        Assert.True(c.IndexOf(".c-notices > .c-callout, .c-notices > :not(.c-ui):not(dialog):not(:empty) {", StringComparison.Ordinal) > section);

        // Each banner is a "c-banner" (or carries data-needs-action), which js/tour.js already steps around.
        foreach (string file in new[] { "RecoveryBanner", "TakeoverBanner", "MaintenanceBanner" })
        {
            string razor = RepoFile($"src/MirbadLLM.Web/Components/Layout/{file}.razor");
            Assert.All(BannerRoot().Matches(razor), m => Assert.StartsWith("c-ui c-banner c-banner--", m.Groups[1].Value, StringComparison.Ordinal));
            Assert.NotEmpty(BannerRoot().Matches(razor));
        }

        Assert.Contains("'data-whatsnew-open'", RepoFile("tools/ui-check/check.py"), StringComparison.Ordinal);
    }

    [GeneratedRegex("<div class=\"([^\"]*)\" role=\"(?:alert|status)\"")]
    private static partial Regex BannerRoot();

    /// <summary>One space where the markup wraps a sentence over lines.</summary>
    private static string Squash(string text) => Whitespace().Replace(text, " ").Trim();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    private static string RepoFile(string relative, [CallerFilePath] string here = "")
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(here)!);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MirbadLLM.slnx")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return File.ReadAllText(Path.Combine(dir!.FullName, relative));
    }
}
