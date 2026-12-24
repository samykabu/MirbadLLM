using MirbadLLM.Core;
using System.Net;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using Microsoft.AspNetCore.Mvc.Testing;
using MirbadLLM.UnitTests.Auth;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The app shell as actually served by the real host: the theme toggle is a plain button driven by
/// js/shell.js (the layout is statically rendered, so a Blazor @onclick there would never run), the theme is
/// set before first paint, assets are self-hosted, and every page sits in option C's frame: the top bar with the
/// five goals, the second bar with the goal's pages, the system messages, then the page (redesign changes.md 0.1 and
/// shell items 1, 6 and 7). A rebuilt page is drawn straight into the frame; any other page keeps its old frame
/// inside it and stays outside option C's scope.
/// </summary>
public sealed partial class ShellMarkupTests
{
    private static async Task<string> GetHtmlAsync(string path, CancellationToken ct)
    {
        using var factory = new AuthWebFactory { SignedInAs = UserRole.Admin };
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        return await client.GetStringAsync(path, ct);
    }

    private static Task<string> GetDashboardHtmlAsync(CancellationToken ct) => GetHtmlAsync("/", ct);

    private static async Task<IHtmlDocument> GetAsync(string path, CancellationToken ct) => new HtmlParser().ParseDocument(await GetHtmlAsync(path, ct));

    [Fact]
    public async Task ThemeToggle_IsAPlainButtonWithPressedState_DrivenByShellScript()
    {
        string html = await GetDashboardHtmlAsync(TestContext.Current.CancellationToken);

        var toggle = ThemeToggleTag().Match(html);
        Assert.True(toggle.Success, "theme toggle button not found");
        Assert.Contains("type=\"button\"", toggle.Value, StringComparison.Ordinal);
        Assert.Contains("aria-pressed=", toggle.Value, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Dark theme\"", toggle.Value, StringComparison.Ordinal);
        Assert.Contains("data-testid=\"theme-toggle\"", toggle.Value, StringComparison.Ordinal);
        Assert.Matches(ShellScript(), html);
        Assert.Matches(FrameScript(), html);

        // Set before paint from storage (or the OS preference), in <head>.
        int head = html.IndexOf("</head>", StringComparison.Ordinal);
        int themeScript = html.IndexOf("localStorage.getItem('mirbadllm-theme')", StringComparison.Ordinal);
        Assert.InRange(themeScript, 0, head);
    }

    [Fact]
    public async Task Assets_AreSelfHosted()
    {
        string html = await GetDashboardHtmlAsync(TestContext.Current.CancellationToken);

        Assert.DoesNotContain("cdn.jsdelivr.net", html, StringComparison.Ordinal);
        // Every stylesheet and script comes from the console itself (the box is LAN-only); Bootstrap went in phase 8.
        var assets = AssetUrl().Matches(html).Select(m => m.Groups[1].Value).ToList();
        Assert.Contains(assets, a => a.StartsWith("app.", StringComparison.Ordinal) && a.EndsWith(".css", StringComparison.Ordinal));
        Assert.Contains(assets, a => a.StartsWith("c.", StringComparison.Ordinal) && a.EndsWith(".css", StringComparison.Ordinal));
        Assert.All(assets, a => Assert.False(a.StartsWith("http", StringComparison.OrdinalIgnoreCase) || a.StartsWith("//", StringComparison.Ordinal), a));
        Assert.DoesNotContain("bootstrap", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Shell_HasTheSkipLinkTheTwoBarsAndTheReadouts_AndNoRailDrawerOrBottomBar()
    {
        using var doc = await GetAsync("/", TestContext.Current.CancellationToken);

        Assert.Equal("#main", doc.QuerySelector("a[data-skip-link]")?.GetAttribute("href"));
        var main = doc.QuerySelector("main#main")!;
        Assert.Equal("-1", main.GetAttribute("tabindex"));
        Assert.NotNull(doc.QuerySelector("header.c-topbar [data-testid=status-readouts]"));
        Assert.Equal("Goals", doc.QuerySelector("header.c-topbar nav.c-goals")?.GetAttribute("aria-label"));
        Assert.Equal("Overview pages", doc.QuerySelector("nav.c-subnav")?.GetAttribute("aria-label"));

        // The side rail, its drawer, the backdrop and the phone's bottom bar are gone: the five goals are in the top
        // bar at every width (redesign shell item 1; review SH-08, SH-09).
        Assert.Null(doc.QuerySelector("#sidenav"));
        Assert.Null(doc.QuerySelector("[data-nav-toggle]"));
        Assert.Null(doc.QuerySelector("[data-nav-backdrop]"));
        Assert.Null(doc.QuerySelector(".bottomnav"));
        Assert.Null(doc.QuerySelector(".statusbar"));
    }

    [Fact]
    public async Task TheFrame_IsInOneOrder_BarsThenMessagesThenThePage_ThenThePanels()
    {
        using var doc = await GetAsync("/models", TestContext.Current.CancellationToken);
        var frame = doc.QuerySelector("div.c-app")!;

        // The frame itself carries no "c-ui": each shell piece writes its own.
        Assert.DoesNotContain("c-ui", frame.ClassList);
        Assert.Equal(["header", "nav", "div", "main"], frame.Children.Select(c => c.LocalName));
        Assert.Contains("c-topbar", frame.Children[0].ClassList);
        Assert.Contains("c-ui", frame.Children[0].ClassList);
        Assert.Contains("c-subnav", frame.Children[1].ClassList);
        Assert.Contains("c-ui", frame.Children[1].ClassList);
        Assert.Contains("c-notices", frame.Children[2].ClassList);
        Assert.NotNull(frame.Children[2].QuerySelector("#tip-slot[data-permanent]"));
        Assert.Equal("main", frame.Children[3].Id);

        // After the frame: the shortcuts list, the tour's host and the page error bar.
        var body = doc.Body!;
        var children = body.Children.ToList();
        int At(string selector) => children.IndexOf(body.QuerySelector(selector)!);
        Assert.True(At("div.c-app") < At("#shortcuts-dialog"));
        Assert.True(At("#shortcuts-dialog") < At("#tour-root"));
        Assert.True(At("#tour-root") < At("#blazor-error-ui"));
        Assert.True(doc.QuerySelector("#tour-root")!.HasAttribute("data-permanent"));
        // The body sets no bar-height token any more: the old frame's rules that read it went in phase 8.
        Assert.False(body.HasAttribute("style"));
    }

    [Fact]
    public async Task TopBar_HoldsTheFiveGoalsInOrder_AndTheHelpMenuKeepsWhatTheRailsFootHeld()
    {
        using var doc = await GetAsync("/", TestContext.Current.CancellationToken);
        var bar = doc.QuerySelector("header.c-topbar")!;

        var goals = bar.QuerySelectorAll("nav.c-goals a");
        Assert.Equal(["Overview", "Serve", "Evaluate", "Operate", "Access"], goals.Select(a => a.QuerySelector(".c-lbl")!.TextContent));
        Assert.Equal(["", "models", "evaluate", "nodes", "access"], goals.Select(a => a.GetAttribute("href")));
        Assert.Equal(["Overview"], bar.QuerySelectorAll("nav.c-goals a[aria-current=page] .c-lbl").Select(l => l.TextContent));
        Assert.Equal("goals", bar.QuerySelector("nav.c-goals")!.GetAttribute("data-tour"));
        Assert.Equal(["Fleet now"], doc.QuerySelectorAll("nav.c-subnav a[aria-current=page]").Select(a => a.TextContent.Trim()));
        // On the Overview the second bar's right end holds its controls in place of the trail (phase 9).
        Assert.Null(doc.QuerySelector("nav.c-subnav .c-here"));
        Assert.Equal("add-model", doc.QuerySelector("nav.c-subnav [data-testid=subnav-controls] [data-testid=subnav-add-model]")?.GetAttribute("data-tour"));

        // The tour, the shortcuts, the version with its link to Releases and the documentation were buttons of the
        // status bar and of the rail's foot. They have one entry point now, the Help menu (review SH-07).
        var help = bar.QuerySelector("#help-menu")!;
        Assert.Single(bar.QuerySelectorAll("[data-tour-start]"));
        Assert.NotNull(help.QuerySelector("[data-tour-start]"));
        Assert.NotNull(help.QuerySelector("[data-shortcuts-open]"));
        Assert.NotNull(help.QuerySelector("[data-whatsnew-open] [data-testid=controller-version]"));
        Assert.Equal("releases", help.QuerySelector("[data-testid=controller-version-link]")?.GetAttribute("href"));
        Assert.Equal("https://mirbadllm.vektragrid.com/docs/", help.QuerySelector("[data-testid=docs-link]")?.GetAttribute("href"));
        Assert.Equal("help", bar.QuerySelector("[data-testid=help-toggle]")?.GetAttribute("data-tour"));

        // Find, and the account with its name.
        Assert.NotNull(bar.QuerySelector("button.c-searchbtn[data-find-open]"));
        Assert.Equal("Account: admin", bar.QuerySelector("[data-testid=account-toggle]")?.GetAttribute("aria-label"));
        Assert.Equal("profile", bar.QuerySelector("#account-menu a[role=menuitem]")?.GetAttribute("href"));
    }

    [Fact]
    public async Task WithNoAdminPassword_TheChipIsALinkToAdminProfile_AndTheAccountMenuHasNoSignOut()
    {
        using var doc = await GetAsync("/", TestContext.Current.CancellationToken);

        var chip = doc.QuerySelector("header.c-topbar [data-testid=auth-disabled-banner]")!;
        Assert.Equal(("a", "profile", "Admin login is off"), (chip.LocalName, chip.GetAttribute("href"), chip.TextContent.Trim()));
        // No inference key exists on a new data folder and none is required: /v1 is open, and the chip leads to API keys.
        Assert.Equal("access/keys", doc.QuerySelector("header.c-topbar a[data-testid=v1-open-banner]")?.GetAttribute("href"));
        Assert.Null(doc.QuerySelector("[data-testid=logout]"));
        Assert.NotNull(doc.QuerySelector("#account-menu [data-testid=account-no-session]"));
    }

    private static void AssertPlace(IHtmlDocument doc, string? goal, string page, string trail)
    {
        Assert.Equal(goal is null ? [] : [goal], doc.QuerySelectorAll("nav.c-goals a[aria-current=page] .c-lbl").Select(l => l.TextContent));
        var current = doc.QuerySelectorAll("nav.c-subnav a[aria-current=page]");
        Assert.Single(current);
        Assert.StartsWith(page, current[0].TextContent.Trim(), StringComparison.Ordinal);
        Assert.Equal(trail, Words(doc.QuerySelector("nav.c-subnav .c-here")!.TextContent));
    }

    [Theory]
    [InlineData("/backup", "Backups", "Operate / Backups")]
    [InlineData("/restore", "Restore", "Operate / Restore")]
    [InlineData("/releases", "Releases", "Operate / Releases")]
    public async Task BackupsAndRestore_AreRebuilt_AsTwoPagesOfOperate(string path, string page, string trail)
    {
        using var doc = await GetAsync(path, TestContext.Current.CancellationToken);

        // Phase 7 (changes.md 7.1): two pages of Operate in place of two tabs, each in option C's page.
        AssertPlace(doc, "Operate", page, trail);
        var main = doc.QuerySelector("main#main")!;
        Assert.Null(main.QuerySelector(".c-oldframe"));
        Assert.Contains("c-ui", main.QuerySelector(":scope > .c-page")!.ClassList);
    }

    [Theory]
    [InlineData("/access/keys", "API keys", "Access / API keys")]
    [InlineData("/keys", "API keys", "Access / API keys")]
    [InlineData("/access/tokens", "Tokens", "Access / Tokens")]
    [InlineData("/access", "Connect", "Access / Connect")]
    [InlineData("/connect", "Connect", "Access / Connect")]
    [InlineData("/access/mcp", "MCP", "Access / MCP")]
    [InlineData("/access/mcp?tab=tools", "MCP", "Access / MCP")]
    public async Task AccessPages_AreRebuilt_KeepTheirPlaceUnderAccess_AndLeaveTheOldFrame(string path, string page, string trail)
    {
        using var doc = await GetAsync(path, TestContext.Current.CancellationToken);

        // Phase 7 rebuilt the four Access pages (changes.md 7.25-7.48): each keeps its place in Access's second bar.
        AssertPlace(doc, "Access", page, trail);
        var main = doc.QuerySelector("main#main")!;
        Assert.Null(main.QuerySelector(".c-oldframe"));
        Assert.Contains("c-ui", main.QuerySelector(":scope > .c-page")!.ClassList);
    }

    [Fact]
    public async Task Services_IsRebuilt_KeepsItsPlaceUnderOperate_AndLeavesTheOldFrame()
    {
        using var doc = await GetAsync("/services", TestContext.Current.CancellationToken);

        // Phase 6 rebuilt Services (changes.md 6.30): it keeps its place in Operate's second bar and sits in option C's page.
        AssertPlace(doc, "Operate", "Services", "Operate / Services");
        var main = doc.QuerySelector("main#main")!;
        Assert.Null(main.QuerySelector(".c-oldframe"));
        Assert.Contains("c-ui", main.QuerySelector(":scope > .c-page")!.ClassList);
    }

    [Fact]
    public async Task AdminProfile_IsRebuilt_KeepsItsPlaceInTheSecondBar_AndLeavesTheOldFrame()
    {
        using var doc = await GetAsync("/profile", TestContext.Current.CancellationToken);

        // No goal of the five is marked: the page is reached from the account menu.
        AssertPlace(doc, null, "Admin profile", "Account / Admin profile");
        var main = doc.QuerySelector("main#main")!;
        Assert.Null(main.QuerySelector(".c-oldframe"));
        Assert.Contains("c-ui", main.QuerySelector(":scope > .c-page")!.ClassList);
    }

    [Fact]
    public async Task Models_IsRebuilt_KeepsItsPlaceUnderServe_AndLeavesTheOldFrame()
    {
        using var doc = await GetAsync("/models", TestContext.Current.CancellationToken);

        AssertPlace(doc, "Serve", "Models", "Serve / Models");
        var main = doc.QuerySelector("main#main")!;
        Assert.Null(main.QuerySelector(".c-oldframe"));
        Assert.Contains("c-ui", main.QuerySelector(":scope > .c-page")!.ClassList);
    }

    [Fact]
    public async Task RunASuite_IsRebuilt_KeepsItsPlaceUnderEvaluate_AndLeavesTheOldFrame()
    {
        using var doc = await GetAsync("/benchmark-jobs", TestContext.Current.CancellationToken);

        AssertPlace(doc, "Evaluate", "Run a suite", "Evaluate / Run a suite");
        var main = doc.QuerySelector("main#main")!;
        Assert.Null(main.QuerySelector(".c-oldframe"));
        Assert.Contains("c-ui", main.QuerySelector(":scope > .c-page")!.ClassList);
    }

    [Fact]
    public async Task TheEvidenceBoard_IsRebuilt_KeepsItsPlaceUnderEvaluate_AndLeavesTheOldFrame()
    {
        using var doc = await GetAsync("/jobs", TestContext.Current.CancellationToken);

        AssertPlace(doc, "Evaluate", "Evidence Board", "Evaluate / Evidence Board");
        var main = doc.QuerySelector("main#main")!;
        Assert.Null(main.QuerySelector(".c-oldframe"));
        Assert.Contains("c-ui", main.QuerySelector(":scope > .c-page")!.ClassList);
    }

    [Fact]
    public async Task TheSummary_IsRebuilt_IsEvaluatesFirstPage_AndEvaluatesLinkOpensIt()
    {
        using var doc = await GetAsync("/evaluate", TestContext.Current.CancellationToken);

        AssertPlace(doc, "Evaluate", "Summary", "Evaluate / Summary");
        var main = doc.QuerySelector("main#main")!;
        Assert.Null(main.QuerySelector(".c-oldframe"));
        Assert.Contains("c-ui", main.QuerySelector(":scope > .c-page")!.ClassList);
        Assert.Equal("Summary", doc.QuerySelector("nav.c-subnav a")!.TextContent.Trim());
        Assert.Equal("evaluate", doc.QuerySelectorAll("nav.c-goals a").Single(a => a.TextContent.Contains("Evaluate", StringComparison.Ordinal)).GetAttribute("href"));
    }

    [Fact]
    public async Task ThePlayground_IsRebuilt_KeepsItsPlaceUnderServe_AndLeavesTheOldFrame()
    {
        using var doc = await GetAsync("/chat", TestContext.Current.CancellationToken);

        AssertPlace(doc, "Serve", "Playground", "Serve / Playground");
        var main = doc.QuerySelector("main#main")!;
        Assert.Null(main.QuerySelector(".c-oldframe"));
        Assert.Contains("c-ui", main.QuerySelector(":scope > .c-page")!.ClassList);
    }

    [Fact]
    public async Task ARebuiltPage_IsDrawnStraightIntoTheFrame_WithoutTheOldOne()
    {
        // The development sample is the one rebuilt page so far (the test host runs in Development).
        using var doc = await GetAsync("/dev/kit", TestContext.Current.CancellationToken);

        var main = doc.QuerySelector("main#main")!;
        Assert.Null(main.QuerySelector(".c-oldframe"));
        Assert.Null(main.QuerySelector(":scope > .main"));
        Assert.Null(main.QuerySelector(":scope > * > .page"));
        var page = main.QuerySelector(":scope > .c-page");
        Assert.NotNull(page);
        Assert.Contains("c-ui", page!.ClassList); // the page writes its own scope
        Assert.Contains("c-notices--c", doc.QuerySelector(".c-notices")!.ClassList);

        // It is in the real shell now: both bars, no goal of the five marked, its place written out.
        Assert.NotNull(doc.QuerySelector("header.c-topbar"));
        Assert.Empty(doc.QuerySelectorAll("nav.c-goals a[aria-current]"));
        Assert.Equal("Development pages", doc.QuerySelector("nav.c-subnav")?.GetAttribute("aria-label"));
        Assert.Equal("Development / Option C parts", Words(doc.QuerySelector("nav.c-subnav .c-here")!.TextContent));
    }

    [Fact]
    public async Task AnUnknownAddress_HasTheTopBarOnly()
    {
        using var factory = new AuthWebFactory { SignedInAs = UserRole.Admin };
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var response = await client.GetAsync(new Uri("/no-such-page", UriKind.Relative), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using var doc = new HtmlParser().ParseDocument(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        Assert.NotNull(doc.QuerySelector("header.c-topbar nav.c-goals"));
        Assert.Empty(doc.QuerySelectorAll("nav.c-goals a[aria-current]"));
        Assert.Null(doc.QuerySelector("nav.c-subnav"));
        Assert.Contains("c-app--plain", doc.QuerySelector("div.c-app")!.ClassList);
    }

    [Fact]
    public async Task SignIn_HasNoShell()
    {
        using var factory = new AuthWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var doc = new HtmlParser().ParseDocument(await client.GetStringAsync("/login", TestContext.Current.CancellationToken));

        Assert.NotNull(doc.QuerySelector("main#main.c-bare")); // the class c.css centres the card by
        Assert.Null(doc.QuerySelector(".c-topbar"));
        Assert.Null(doc.QuerySelector(".c-subnav"));
        Assert.Null(doc.QuerySelector(".c-app"));
    }

    [Fact]
    public async Task BenchmarkPagesShowTheBuiltInScenariosOnFirstVisit()
    {
        using var factory = new AuthWebFactory { SignedInAs = UserRole.Admin };
        using var client = factory.CreateClient();
        var ct = TestContext.Current.CancellationToken;
        string jobs = await client.GetStringAsync("/benchmark-jobs", ct);
        string designer = await client.GetStringAsync("/scenarios", ct);
        string[] titles = ["Read a bilingual invoice", "Reconcile two ledgers", "Find the rule in force",
            "Build a playable reaction game", "Infer the dispatch rule"];

        foreach (string title in titles)
        {
            Assert.Contains(title, jobs, StringComparison.Ordinal);
            Assert.Contains(title, designer, StringComparison.Ordinal);
        }
        Assert.DoesNotContain("Add five benchmark scenarios", designer, StringComparison.Ordinal);
    }

    private static string Words(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    [GeneratedRegex("<button[^>]*data-theme-toggle[^>]*>")]
    private static partial Regex ThemeToggleTag();

    [GeneratedRegex("<script src=\"[^\"]*js/shell[^\"]*\\.js\"")]
    private static partial Regex ShellScript();

    [GeneratedRegex("<script src=\"[^\"]*js/frame[^\"]*\\.js\"")]
    private static partial Regex FrameScript();

    [GeneratedRegex("<(?:link[^>]*href|script[^>]*src)=\"([^\"]*)\"")]
    private static partial Regex AssetUrl();
}
