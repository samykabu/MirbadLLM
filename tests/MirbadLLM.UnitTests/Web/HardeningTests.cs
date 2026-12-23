using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Bunit;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.UnitTests.Auth;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The hardening pass: skip link, keyboard shortcuts and their help overlay, the connection-lost banner and
/// its non-dismissible dialog, container-query tables, the chat live region, radiogroups, aria-describedby
/// wiring, column help, and tidy dialog titles. Markup is checked as served by the real host; browser
/// behaviour that lives in js/shell.js is checked through the script's own contract.
/// </summary>
public sealed partial class HardeningTests
{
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

    private static async Task<string> GetHtmlAsync(string path, string? adminPassword = null)
    {
        using var factory = new AuthWebFactory { AdminPassword = adminPassword };
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        return await client.GetStringAsync(path, Xunit.TestContext.Current.CancellationToken);
    }

    // ---------- Shell: skip link, shortcuts, reconnect ----------

    [Fact]
    public async Task SkipLink_IsWiredForScriptedFocus_OnAFocusableMain()
    {
        string html = await GetHtmlAsync("/");

        Assert.Matches(SkipLink(), html);
        Assert.Matches(MainTarget(), html);

        string shell = RepoFile("src/MirbadLLM.Web/wwwroot/js/shell.js");
        Assert.Contains("closest('[data-skip-link]')", shell, StringComparison.Ordinal);
        Assert.Contains("main.focus()", shell, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ShortcutsHelp_IsAnAccessibleDialog_ListingEveryShortcut()
    {
        string html = await GetHtmlAsync("/");

        Assert.Matches(ShortcutsDialog(), html);
        Assert.Contains("id=\"shortcuts-title\"", html, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Close keyboard shortcuts\"", html, StringComparison.Ordinal);
        // Its one opener on the page is the Help menu's entry (it was a status bar button and a rail button).
        Assert.Contains("data-shortcuts-open aria-haspopup=\"dialog\" aria-controls=\"shortcuts-dialog\"", html, StringComparison.Ordinal);
        using var doc = new AngleSharp.Html.Parser.HtmlParser().ParseDocument(html);
        var dialog = doc.QuerySelector("#shortcuts-dialog")!;
        string[] destinations = [.. dialog.QuerySelectorAll("[data-testid=shortcuts-go-list] dd").Select(d => string.Join(' ', d.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)))];
        // The pages by their names in the menu (redesign changes.md shell item 9): Overview, and g e for Evaluate, are new.
        Assert.Equal(
            ["Overview (g d still works)", "Serve › Models", "Serve › Playground", "Evaluate", "Operate › Nodes", "Operate › Services", "Operate › Backups", "Access › Connect and API keys"],
            destinations);
        Assert.DoesNotContain("Monitoring", dialog.TextContent, StringComparison.Ordinal); // merged into the Overview

        // Every key is printed as a key cap: 18 keys in four groups.
        Assert.Equal(18, dialog.QuerySelectorAll("dt[data-key]").Length);
        string[] caps = [.. dialog.QuerySelectorAll("dt[data-key] kbd").Select(k => k.TextContent)];
        foreach (string cap in new[] { "g", "o", "e", "Ctrl", "K", "a", "n", ".", "?", "Esc", "/", "←", "→", "b", "t" })
        {
            Assert.Contains(cap, caps);
        }
    }

    [Fact]
    public void Shortcuts_AreIgnoredWhileTyping_AndCoverEveryDestination()
    {
        string shell = RepoFile("src/MirbadLLM.Web/wwwroot/js/shell.js");

        // Typing in a text field, a select or a contenteditable never triggers a shortcut (Ctrl K and Esc are the two
        // keys that also work there; ShortcutsTests checks the order).
        Assert.Contains("if (id === null || isTyping(event.target)) {", shell, StringComparison.Ordinal);
        Assert.Contains("tag === 'TEXTAREA' || tag === 'SELECT'", shell, StringComparison.Ordinal);
        Assert.Contains("el.isContentEditable", shell, StringComparison.Ordinal);
        // The destinations are no longer a table in the script: each "g" key reads its address from the shortcuts list,
        // which the server writes from the menu map (Layout/Shortcuts.cs).
        Assert.Contains("goToKey(event, 'g ' + id.toLowerCase());", shell, StringComparison.Ordinal);
        Assert.Equal(
            [("g o", ""), ("g m", "models"), ("g c", "chat"), ("g e", "evaluate"), ("g n", "nodes"), ("g s", "services"), ("g b", "backup"), ("g k", "access")],
            MirbadLLM.Web.Components.Layout.Shortcuts.For(MirbadLLM.Web.Components.Layout.NavMap.Find("/")).Single(g => g.Key == "go").Keys.Select(k => (k.Id, k.Href!)).ToArray());
        Assert.Contains("[data-shortcut-filter]", shell, StringComparison.Ordinal);
        Assert.Contains("'b': modelShortcut,", shell, StringComparison.Ordinal);
        Assert.Contains("'t': modelShortcut", shell, StringComparison.Ordinal);
        Assert.Contains("document.querySelector('[data-shortcut=\"' + (id === 'b' ? 'benchmark' : 'tune') + '\"]')", shell, StringComparison.Ordinal);
    }

    [Fact]
    public void TabsKeyboardFocus_MovesInTheBrowser_BeforeTheServerSyncsSelection()
    {
        string shell = RepoFile("src/MirbadLLM.Web/wwwroot/js/shell.js");

        int focus = shell.IndexOf("next.focus();", StringComparison.Ordinal);
        int click = shell.IndexOf("next.click();", StringComparison.Ordinal);
        Assert.True(focus > 0 && click > focus, "focus must move before the click is sent to the server");
        Assert.Contains("closest('[data-roving-tabs]')", shell, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Reconnect_ShowsANonBlockingBannerFirst_AndTheDialogCannotBeEscapedWhileDown()
    {
        string html = await GetHtmlAsync("/");

        Assert.Matches(ConnectionBanner(), html);
        using var doc = new AngleSharp.Html.Parser.HtmlParser().ParseDocument(html);
        // A status line: the page stays readable under it, and it says how old the page's figures are.
        var banner = doc.QuerySelector("#connection-banner")!;
        Assert.Equal("Connection lost, reconnecting…", banner.QuerySelector("b")!.TextContent);
        Assert.Contains("The figures on this page are from", banner.TextContent, StringComparison.Ordinal);
        Assert.NotNull(banner.QuerySelector("[data-conn-age]"));

        // The dialog (redesign changes.md 1.15): the countdown has Try now, and each dead end has Reload page next to
        // its own retry, so no state leaves the operator with nothing to press.
        var dialog = doc.QuerySelector("dialog#components-reconnect-modal")!;
        Assert.Equal(["c-ui", "c-dlg"], dialog.ClassList);
        Assert.Equal("reconnect-title", dialog.GetAttribute("aria-labelledby"));
        Assert.Equal("Connection to the server lost", dialog.QuerySelector("#reconnect-title")!.TextContent);
        string[] States(string id) => [.. dialog.QuerySelector("#" + id)!.ClassList.Where(c => c.StartsWith("components-", StringComparison.Ordinal))];
        Assert.Equal(["components-reconnect-repeated-attempt-visible"], States("components-reconnect-now"));
        Assert.Equal("Try now", dialog.QuerySelector("#components-reconnect-now")!.TextContent.Trim());
        Assert.Equal(["components-reconnect-failed-visible"], States("components-reconnect-button"));
        Assert.Equal(["components-pause-visible", "components-resume-failed-visible"], States("components-resume-button"));
        Assert.Equal(["components-reconnect-failed-visible", "components-resume-failed-visible"], States("components-reload-button"));
        Assert.Equal("Reload page", dialog.QuerySelector("#components-reload-button")!.TextContent.Trim());
        Assert.All(dialog.QuerySelectorAll("button"), b => Assert.Equal("button", b.GetAttribute("type")));
        Assert.Contains("is lost on reload", dialog.QuerySelector("p.components-resume-failed-visible")!.TextContent, StringComparison.Ordinal);
        Assert.Equal("Esc does not close this while the connection is down.", dialog.QuerySelector("footer .c-left")!.TextContent);

        // The client gives up on a silent server after 4 s (the server pings every second), not SignalR's 30 s.
        Assert.Contains("withServerTimeout(4000)", html, StringComparison.Ordinal);
        Assert.Contains("autostart=\"false\"", html, StringComparison.Ordinal);

        string js = RepoFile("src/MirbadLLM.Web/Components/Layout/ReconnectModal.razor.js");
        Assert.Contains("addEventListener(\"cancel\"", js, StringComparison.Ordinal);
        Assert.Contains("event.preventDefault()", js, StringComparison.Ordinal);
        Assert.Contains("window.addEventListener(\"offline\"", js, StringComparison.Ordinal);
        // First attempt: banner only; the blocking dialog comes with "retrying".
        Assert.Matches(ShowIsBannerOnly(), js);
        // Try now runs the same attempt as Retry; Reload page loads the page again; a state change keeps the dialog's look.
        Assert.Contains("document.getElementById(\"components-reconnect-now\").addEventListener(\"click\", retry);", js, StringComparison.Ordinal);
        Assert.Contains("document.getElementById(\"components-reload-button\").addEventListener(\"click\", () => location.reload());", js, StringComparison.Ordinal);
        Assert.Contains("reconnectModal.className = \"c-ui c-dlg \" + className;", js, StringComparison.Ordinal);
        // The banner is outside the page's frame: while it shows, the root element says so and c.css moves the page down.
        Assert.Contains("document.documentElement.classList.add(\"is-disconnected\", \"c-offline\");", js, StringComparison.Ordinal);
        Assert.Contains(".c-offline .c-notices { padding-top: var(--c-conn-h, 0px); }", RepoFile("src/MirbadLLM.Web/wwwroot/c.css"), StringComparison.Ordinal);

        // Each state shows its own message and buttons only: the styles name every state's pair.
        string css = RepoFile("src/MirbadLLM.Web/Components/Layout/ReconnectModal.razor.css");
        Assert.Contains("#components-reconnect-modal.components-reconnect-retrying button.components-reconnect-repeated-attempt-visible,", css, StringComparison.Ordinal);
        Assert.Contains("#components-reconnect-modal.components-reconnect-resume-failed button.components-resume-failed-visible {", css, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ThePageErrorBar_OffersReloadAndOverview_AndSaysWhatDismissLeaves()
    {
        // Redesign changes.md 1.16. Blazor shows the bar and gives ".reload" and ".dismiss" their behaviour.
        using var doc = new AngleSharp.Html.Parser.HtmlParser().ParseDocument(await GetHtmlAsync("/"));

        var bar = doc.QuerySelector("#blazor-error-ui")!;
        Assert.Equal("alert", bar.GetAttribute("role"));
        Assert.Equal(["c-ui", "c-banner", "c-banner--bad"], bar.ClassList);
        Assert.Contains("Reload to continue: the page no longer reacts, and Dismiss only hides this bar.", bar.TextContent, StringComparison.Ordinal);
        var reload = bar.QuerySelector("a.reload")!;
        Assert.Equal("Reload", reload.TextContent);
        var overview = bar.QuerySelector("[data-testid=page-error-overview]")!;
        Assert.Equal(("Overview", "", "false"), (overview.TextContent, overview.GetAttribute("href"), overview.GetAttribute("data-enhance-nav")));
        var dismiss = bar.QuerySelector("button.dismiss")!;
        Assert.Equal("Dismiss: hides this bar, the page still needs a reload", dismiss.GetAttribute("aria-label"));
        Assert.Equal(3, bar.QuerySelectorAll(".c-btns > *").Length);
    }

    [Fact]
    public void Tables_StackByContainerWidth_AndScrollWithAVisibleAffordance()
    {
        string css = RepoFile("src/MirbadLLM.Web/wwwroot/app.css");

        Assert.Contains("container-type: inline-size;", css, StringComparison.Ordinal);
        Assert.Contains("@container (max-width: 759.98px) {\n    .data-table--stack thead { display: none; }", css.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        Assert.Contains("@container (max-width: 959.98px) {\n    .data-table--stack-wide thead { display: none; }", css.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        Assert.DoesNotContain("@media (max-width: 767.98px) {\n    .data-table--stack", css.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        Assert.Contains("scrollbar-width: thin;", css, StringComparison.Ordinal);
        Assert.DoesNotContain("--ss-border-strong", css, StringComparison.Ordinal);
    }

    [Fact]
    public void ScrollingTablePanels_NeverShowASpuriousVerticalScrollbar()
    {
        // overflow-x: auto alone makes overflow-y compute to auto, so a sub-pixel of vertical overflow drew a
        // vertical scrollbar on every table panel; overflow-y must be pinned to hidden in the same rule.
        string css = RepoFile("src/MirbadLLM.Web/wwwroot/app.css").ReplaceLineEndings("\n");
        var rule = Regex.Matches(css, @"\n\.panel--scroll-x \{(?<body>[^}]*)\}")
            .Single(m => m.Groups["body"].Value.Contains("overflow-x", StringComparison.Ordinal));
        Assert.Contains("overflow-x: auto;", rule.Groups["body"].Value, StringComparison.Ordinal);
        Assert.Contains("overflow-y: hidden;", rule.Groups["body"].Value, StringComparison.Ordinal);

        // Anything that pops out of a table opens in the top layer instead of being clipped by that panel.
        Assert.Contains(".row-menu-list {", css, StringComparison.Ordinal);
        Assert.Matches(@"@supports \(position-anchor: --a\) \{\s*\.row-menu-list \{\s*position: fixed;", css);
    }

    [Fact]
    public void RowMenus_AreDrivenInTheBrowser_WithMenuKeyboardAndFocusReturn()
    {
        string shell = RepoFile("src/MirbadLLM.Web/wwwroot/js/shell.js");

        Assert.Contains("[data-row-menu-trigger]", shell, StringComparison.Ordinal);
        Assert.Contains("trigger.setAttribute('aria-expanded', open ? 'true' : 'false');", shell, StringComparison.Ordinal);
        foreach (string key in new[] { "'ArrowDown'", "'ArrowUp'", "'Home'", "'End'", "'Escape'", "'Tab'" })
        {
            Assert.Contains($"case {key}:", shell, StringComparison.Ordinal);
        }

        Assert.Contains("menu.hidePopover();", shell, StringComparison.Ordinal);
        Assert.Contains("back.focus();", shell, StringComparison.Ordinal);
        Assert.Contains("targetMenu.showPopover();", shell, StringComparison.Ordinal);
    }

    [Fact]
    public void DarkAccentAndHover_KeepTheirButtonTextAtLeast4_5To1()
    {
        string css = RepoFile("src/MirbadLLM.Web/wwwroot/app.css");
        var dark = Regex.Match(css, @"\[data-bs-theme=dark\] \{(?<body>[^}]*)\}");
        string Token(string name)
        {
            var m = Regex.Match(dark.Groups["body"].Value, "--ss-" + name + @": (#[0-9a-f]{6})");
            Assert.True(m.Success, name);
            return m.Groups[1].Value;
        }

        string onAccent = Token("text-on-accent");
        foreach (string fill in new[] { Token("accent"), Token("accent-hover") })
        {
            Assert.True(Contrast(fill, onAccent) >= 4.5, $"{onAccent} text on {fill}");
        }
    }

    [Fact]
    public void LightAccent_KeepsButtonTextLinksAndFocusReadable()
    {
        // Amber is the brand's action colour: graphite ink on it, never white, and too light for text on paper,
        // so links use accent-text and the focus ring its own deeper amber.
        string css = RepoFile("src/MirbadLLM.Web/wwwroot/app.css");
        var light = Regex.Match(css, @":root,\s*\[data-bs-theme=light\] \{(?<body>[^}]*)\}");
        Assert.True(light.Success, "light token block");
        string Token(string name)
        {
            var m = Regex.Match(light.Groups["body"].Value, "--ss-" + name + @": (#[0-9a-f]{6})");
            Assert.True(m.Success, name);
            return m.Groups[1].Value;
        }

        foreach (string fill in new[] { Token("accent"), Token("accent-hover") })
        {
            Assert.True(Contrast(fill, Token("text-on-accent")) >= 4.5, $"button text on {fill}");
        }

        foreach (string ground in new[] { Token("page"), Token("panel"), Token("accent-subtle") })
        {
            Assert.True(Contrast(Token("accent-text"), ground) >= 4.5, $"accent text on {ground}");
        }

        Assert.True(Contrast(Token("focus"), Token("page")) >= 3, "focus ring on the page");
    }

    private static double Contrast(string a, string b)
    {
        static double Channel(int v)
        {
            double c = v / 255.0;
            return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        static double Luminance(string hex) =>
            0.2126 * Channel(Convert.ToInt32(hex.Substring(1, 2), 16))
            + 0.7152 * Channel(Convert.ToInt32(hex.Substring(3, 2), 16))
            + 0.0722 * Channel(Convert.ToInt32(hex.Substring(5, 2), 16));

        double la = Luminance(a);
        double lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    // ---------- Login ----------

    [Fact]
    public async Task Login_Error_MarksThePasswordInvalid_AndDescribesIt()
    {
        string html = await GetHtmlAsync("/login?state=wrong", adminPassword: "secret");

        Assert.Matches(InvalidPassword(), html);
        Assert.Contains("id=\"login-error\"", html, StringComparison.Ordinal);
    }

    // ---------- ConfirmDialog ----------

    [Theory]
    [InlineData("Stop  ComfyUI ?", "Stop ComfyUI?")]
    [InlineData("Revoke ?", "Revoke?")]
    [InlineData("  Manage   grafana?  ", "Manage grafana?")]
    [InlineData("Start 2 services?", "Start 2 services?")]
    public void DialogTitles_HaveNoDoubleSpaces_OrSpaceBeforePunctuation(string raw, string expected) =>
        Assert.Equal(expected, ConfirmDialog.TidyTitle(raw));

    // ---------- Column help ----------

    [Fact]
    public void BenchmarkResult_ColumnsExplainThemselves_WithTheUnitInEveryHeader()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var run = new RunMeasurement(1, 256, 4.2, 60, 60, 0.1, 0.2, 0, 1);
        var level = new LevelResult(1, [run], 60, 60, 0.1, 0.2, false);
        var result = new BenchmarkResult([level], null, new GuardrailResult(true, "ok", 8, 8, []), NoiseReport.Quiet);

        var cut = ctx.Render<BenchmarkResultView>(p => p.Add(x => x.Result, result).Add(x => x.TestId, "r"));

        // Option C (MB-02): each column says in words what it measures and its unit sits in the header, so no
        // abbreviation needs a legend; the bar column is named for screen readers.
        var headers = cut.FindAll("[data-testid=r-levels] thead th");
        Assert.Contains(headers, h => h.TextContent == "First tokenp95 · s" && h.QuerySelector("small")!.TextContent == "p95 · s");
        Assert.Contains(headers, h => h.TextContent == "Totaltok/s");
        Assert.Equal("Total as a bar", cut.Find("[data-testid=r-levels] th.c-bm-bar").GetAttribute("aria-label"));
        Assert.DoesNotContain("TTFT", cut.Markup, StringComparison.Ordinal);
    }

    [GeneratedRegex("<a class=\"skip-link\" href=\"#main\" data-skip-link")]
    private static partial Regex SkipLink();

    [GeneratedRegex("<main id=\"main\" tabindex=\"-1\"")]
    private static partial Regex MainTarget();

    [GeneratedRegex("<dialog id=\"shortcuts-dialog\" class=\"c-ui c-dlg c-dlg--wide\" aria-labelledby=\"shortcuts-title\"")]
    private static partial Regex ShortcutsDialog();

    [GeneratedRegex("<div id=\"connection-banner\" class=\"c-ui c-banner c-banner--warn c-conn\" role=\"status\" aria-live=\"polite\" hidden")]
    private static partial Regex ConnectionBanner();

    [GeneratedRegex("state === \"show\"\\) \\{\\s*// First attempt: banner only[^}]*syncBanner\\(\\);\\s*\\}")]
    private static partial Regex ShowIsBannerOnly();

    [GeneratedRegex("<input type=\"password\"[^>]*aria-invalid=\"true\"[^>]*aria-describedby=\"login-error\"")]
    private static partial Regex InvalidPassword();
}
