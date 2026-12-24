using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using MirbadLLM.Web.Components.Layout;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The guided tour and the one-time tips (redesign changes.md shell item 10; review SH-01, SH-02), checked through the
/// script's own text because no browser runs here: nine steps that follow the five goals, no automatic start, a start
/// that waits while a banner needs the operator, a card that is never placed over a banner. These tests guard the
/// script's structure; the tour in a browser (its start rules, the wait, the card's place, its keys) is checked by
/// <c>tools/ui-check/keys.py</c>.
/// </summary>
public sealed partial class TourScriptTests
{
    private static string RepoFile(string relative, [CallerFilePath] string here = "")
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(here)!);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MirbadLLM.slnx")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return File.ReadAllText(Path.Combine(dir!.FullName, relative)).ReplaceLineEndings("\n");
    }

    private static string Tour() => RepoFile("src/MirbadLLM.Web/wwwroot/js/tour.js");

    private static List<(string Route, string[] Anchors, string Title, string Body)> Steps()
    {
        string steps = Regex.Match(Tour(), @"var STEPS = \[(?<body>.*?)\n    \];", RegexOptions.Singleline).Groups["body"].Value;
        return [.. StepEntry().Matches(steps).Select(m => (
            m.Groups["route"].Value,
            AnchorEntry().Matches(m.Groups["anchors"].Value).Select(a => a.Groups["a"].Value).ToArray(),
            m.Groups["title"].Value.Replace("\\'", "'", StringComparison.Ordinal),
            m.Groups["body"].Value.Replace("\\'", "'", StringComparison.Ordinal)))];
    }

    private static string Function(string name)
    {
        var match = Regex.Match(Tour(), $@"\n    function {Regex.Escape(name)}\([^)]*\) \{{(?<body>.*?)\n    \}}\n", RegexOptions.Singleline);
        Assert.True(match.Success, $"tour.js has no function {name}");
        return match.Groups["body"].Value;
    }

    [Fact]
    public void TheTour_HasNineSteps_ThatFollowTheFiveGoals()
    {
        var steps = Steps();

        Assert.Equal(
            [
                "Find your way by goal", "What needs you", "Memory a new model can get", "Service level at a glance", "Run a model",
                "Add a model", "Grow the fleet", "One endpoint for every model", "That is the tour",
            ],
            steps.Select(s => s.Title).ToArray());

        // What each step points at: the goals, the Activity button, two cards of the Overview, Models, Add model, Nodes,
        // Access, and the Help button last.
        Assert.Equal(
            [
                "[data-tour=\"goals\"]", "[data-tour=\"activity\"]", "[data-tour=\"overview-headroom\"]", "[data-tour=\"overview-service-level\"]",
                "[data-tour=\"model-start\"]|[data-tour=\"models-list\"]", "[data-tour=\"add-model\"]", "[data-tour=\"nodes-add\"]",
                "[data-tour=\"access-base-url\"]", "[data-tour=\"help\"]",
            ],
            steps.Select(s => string.Join('|', s.Anchors)).ToArray());

        Assert.Equal("Overview, Serve, Evaluate, Operate, Access; each goal's pages are in the row under it.", steps[0].Body);
        Assert.Equal("The counts in the menu and the Activity panel name every failure and running job.", steps[1].Body);
        Assert.Equal("Replay it from Help. Press ? for the keyboard shortcuts.", steps[8].Body);
        Assert.All(steps, s => Assert.False(string.IsNullOrWhiteSpace(s.Body)));

        // The first step names the goals of the menu, in the menu's order.
        Assert.StartsWith(string.Join(", ", NavMap.TopBar.Select(g => g.Label)) + ";", steps[0].Body, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryStep_LivesOnAPageOfTheProduct()
    {
        var steps = Steps();

        Assert.Equal(["", "", "/", "/", "/models", "/models", "/nodes", "/access", ""], steps.Select(s => s.Route).ToArray());
        Assert.All(steps.Where(s => s.Route.Length > 0), s => Assert.True(NavMap.Find(s.Route).Found, $"{s.Route} is not a route"));
        // A step whose element is not on the page is skipped, never faked.
        Assert.Contains("if (!el) { go(next + direction, direction); return; }", Tour(), StringComparison.Ordinal);
    }

    [Fact]
    public void TheTour_NeverStartsByItself()
    {
        string tour = Tour();

        // Opening a page shows the tips and nothing else (it used to start the tour 900 ms after the first visit to "/").
        Assert.Equal("showTips();", Function("onPage").Trim());
        Assert.DoesNotContain("900", tour, StringComparison.Ordinal);
        Assert.DoesNotContain("!read(DONE_KEY)", tour, StringComparison.Ordinal);

        // start() is reached from a data-tour-start element only: directly, or after the wait for a banner.
        var calls = Regex.Matches(tour, @"(?<!function )\bstart\(trigger\)");
        Assert.Equal(2, calls.Count);
        Assert.All(calls, c => Assert.InRange(c.Index, tour.IndexOf("function request(trigger)", StringComparison.Ordinal), tour.IndexOf("// One-time tips", StringComparison.Ordinal)));
        Assert.Contains("if (trigger && !trigger.closest('[data-testid=\"tour\"]')) { e.preventDefault(); request(trigger); }", tour, StringComparison.Ordinal);
        Assert.Contains("window.mirbadllmTour = { start: request,", tour, StringComparison.Ordinal);
    }

    [Fact]
    public void WhileABannerNeedsAction_TheTourWaitsAndSaysWhy()
    {
        string tour = Tour();
        string request = Function("request");

        Assert.Contains("var NEEDS_ACTION = '[data-needs-action]';", tour, StringComparison.Ordinal);
        Assert.Contains("if (!firstVisible(NEEDS_ACTION)) { start(trigger); return; }", request, StringComparison.Ordinal);
        Assert.Contains("The tour waits", request, StringComparison.Ordinal);
        Assert.Contains("A notice on this page needs you first. The tour starts when that notice is gone.", request, StringComparison.Ordinal);
        Assert.Contains("waiting.setAttribute('role', 'status');", request, StringComparison.Ordinal);
        Assert.Contains("Do not start", request, StringComparison.Ordinal);
        Assert.Contains("tipSlot().appendChild(waiting);", request, StringComparison.Ordinal); // in the page, under the banners
    }

    [Fact]
    public void TheCard_SitsBesideItsElement_NeverOverABanner()
    {
        string tour = Tour();
        string place = Function("place");

        // Every banner writes c-banner (SystemMessagesTests checks the banners' roots); the old class names are gone.
        Assert.Contains("var BANNERS = NEEDS_ACTION + ', .c-banner';", tour, StringComparison.Ordinal);
        Assert.DoesNotContain(".maintenance-banner", tour, StringComparison.Ordinal);
        Assert.DoesNotContain(".takeover-banner", tour, StringComparison.Ordinal);
        Assert.Contains("return !banners.some(function (b) { return overlaps(area, b); });", place, StringComparison.Ordinal);
        Assert.Contains("if (overlaps(area, r)) { return false; }", place, StringComparison.Ordinal); // beside the element, not on it
        Assert.Contains("var under = banners.reduce(function (low, b) { return Math.max(low, b.bottom); }, 0);", place, StringComparison.Ordinal);

        // The card is option C's dialog shown without a backdrop: the page stays visible and nothing is dimmed.
        Assert.Contains("<dialog class=\"c-dlg\" data-tour-card", tour, StringComparison.Ordinal);
        Assert.Contains("box.show();", tour, StringComparison.Ordinal);
        Assert.DoesNotContain("showModal", tour, StringComparison.Ordinal);
        Assert.DoesNotContain("tour-spot", tour, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCard_SaysTheStepAndHasSkipBackAndNext_AndItsKeys()
    {
        string tour = Tour();

        Assert.Contains("'Step ' + (index + 1) + ' of ' + STEPS.length", tour, StringComparison.Ordinal);
        Assert.Contains("data-tour-skip data-testid=\"tour-skip\">Skip the tour</button>", tour, StringComparison.Ordinal);
        Assert.Contains("data-tour-back data-testid=\"tour-back\">Back</button>", tour, StringComparison.Ordinal);
        Assert.Contains("data-tour-next data-testid=\"tour-next\">Next</button>", tour, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Close the tour\"", tour, StringComparison.Ordinal);
        Assert.Contains("<kbd>←</kbd> <kbd>→</kbd> move · <kbd>Esc</kbd> closes", tour, StringComparison.Ordinal);

        string keys = Function("onKey");
        Assert.Contains("if (e.key === 'Escape') { e.preventDefault(); end(true); return; }", keys, StringComparison.Ordinal);
        Assert.Contains("if (e.key === 'ArrowRight') { e.preventDefault(); go(index + 1, 1); }", keys, StringComparison.Ordinal);
        Assert.Contains("else if (e.key === 'ArrowLeft') { e.preventDefault(); go(index - 1, -1); }", keys, StringComparison.Ordinal);
        Assert.Contains("else if (e.key === 'Enter' && !(target && target.closest('button, a'))) { e.preventDefault(); go(index + 1, 1); }", keys, StringComparison.Ordinal);
        Assert.Contains("keyboardHeld()", keys, StringComparison.Ordinal); // a dialog, Find or the panel on top keeps its keys

        // Done or skipped is remembered in this browser, and focus goes back to what started the tour.
        Assert.Contains("write(DONE_KEY, skipped ? 'skipped' : 'done');", tour, StringComparison.Ordinal);
        Assert.Contains("var back = visible(restoreFocus) ? restoreFocus : firstVisible('[data-tour=\"help\"]');", tour, StringComparison.Ordinal);
    }

    [Fact]
    public void TheTwoTips_HaveTheDesignsWords_AndGotIt()
    {
        string tour = Tour();

        Assert.Contains("text: 'Pick the time window (5, 15 or 60 min) and a node under Scope; press Readout on a model. History is kept for one hour.'", tour, StringComparison.Ordinal);
        Assert.Contains("text: 'New to tuning? Pick a goal: the search finds a faster setting and never applies anything without asking.'", tour, StringComparison.Ordinal);
        Assert.Contains("title: 'Overview',", tour, StringComparison.Ordinal);
        Assert.Contains("title: 'Tune',", tour, StringComparison.Ordinal);
        Assert.Contains("data-tip-close>Got it</button>", tour, StringComparison.Ordinal);
        Assert.Contains("tipEl.className = 'c-ui c-callout c-callout--info';", tour, StringComparison.Ordinal);
        Assert.Contains("return document.getElementById('tip-slot') || tourRoot();", tour, StringComparison.Ordinal);
        Assert.Contains("write(TIP_KEY, JSON.stringify(seen));", tour, StringComparison.Ordinal); // shown once per browser

        // The pages still carry the hosts the tips look for; the Overview's only while its verdict is green (bUnit:
        // DashboardGroupingTests.TheTip_WaitsWhileTheVerdictIsNotGreen).
        Assert.Contains("data-tip=\"@(TipMayShow ? \"overview\" : null)\"", RepoFile("src/MirbadLLM.Web/Components/Pages/Dashboard.razor"), StringComparison.Ordinal);
        Assert.Contains("data-tip=\"tune\"", RepoFile("src/MirbadLLM.Web/Components/Pages/ModelTune.razor"), StringComparison.Ordinal);
    }

    [GeneratedRegex(@"\{\s*route: '(?<route>[^']*)',\s*anchors: \[(?<anchors>.*?)\],\s*title: '(?<title>(?:[^'\\]|\\.)*)',\s*body: '(?<body>(?:[^'\\]|\\.)*)'\s*\}", RegexOptions.Singleline)]
    private static partial Regex StepEntry();

    [GeneratedRegex(@"'(?<a>[^']+)'")]
    private static partial Regex AnchorEntry();
}
