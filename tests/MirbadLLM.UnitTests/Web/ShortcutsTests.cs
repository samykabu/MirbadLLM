using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Web.Components.Layout;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The keyboard shortcuts (redesign changes.md shell item 9; review SH-15): 18 keys in four groups, listed by
/// <see cref="Shortcuts"/>, printed by <see cref="ShortcutsDialog"/> and handled by <c>wwwroot/js/shell.js</c>. The
/// list and the script must agree, and the script builds no address: it reads the one the server wrote beside the key.
/// <para>The tests that read <c>shell.js</c> as text guard its structure only (one table of keys, no address, the
/// hooks): no JavaScript runs here. What the keys do in a browser is checked by <c>tools/ui-check/keys.py</c>, which
/// presses every key of the list against a running preview.</para>
/// </summary>
public sealed partial class ShortcutsTests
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

    private static string Shell() => RepoFile("src/MirbadLLM.Web/wwwroot/js/shell.js");

    /// <summary>The keys of the script's handler table, <c>var SHORTCUTS = { 'g': startGo, … };</c>.</summary>
    private static string[] HandledKeys()
    {
        var table = HandlerTable().Match(Shell());
        Assert.True(table.Success, "shell.js has no SHORTCUTS table");
        return [.. HandlerEntry().Matches(table.Groups["body"].Value).Select(m => m.Groups["key"].Value)];
    }

    // ---------- The list ----------

    [Fact]
    public void TheList_HasEighteenKeysInFourGroups()
    {
        var groups = Shortcuts.For(NavMap.Find("/"));

        Assert.Equal(["Go to · g, then a letter", "Anywhere", "On this page", "On a model's pages"], groups.Select(g => g.Title).ToArray());
        Assert.Equal([8, 6, 2, 2], groups.Select(g => g.Keys.Count).ToArray());
        Assert.Equal(18, Shortcuts.All(NavMap.Find("/")).Count());
        Assert.Equal(["g o", "g m", "g c", "g e", "g n", "g s", "g b", "g k"], groups[0].Keys.Select(k => k.Id).ToArray());
        Assert.Equal(["ctrl+k", "a", "n", ".", "?", "esc"], groups[1].Keys.Select(k => k.Id).ToArray());
        Assert.Equal(["/", "arrows"], groups[2].Keys.Select(k => k.Id).ToArray());
        Assert.Equal(["b", "t"], groups[3].Keys.Select(k => k.Id).ToArray());
        Assert.Equal(18, Shortcuts.All(NavMap.Find("/")).Select(k => k.Id).Distinct().Count());
    }

    [Fact]
    public void AddAModelAndNewChat_AreListedUnderAnywhere()
    {
        // Review SH-15: "a" always opens Add model, so it does not belong to "On this page".
        var groups = Shortcuts.For(NavMap.Find("/nodes"));

        var anywhere = groups.Single(g => g.Key == "anywhere").Keys;
        Assert.Equal("Add a model", anywhere.Single(k => k.Id == "a").Label);
        Assert.Equal("New chat in the Playground; asks first when a chat is open", anywhere.Single(k => k.Id == "n").Label);
        Assert.DoesNotContain(groups.Single(g => g.Key == "page").Keys, k => k.Id is "a" or "n");
    }

    [Fact]
    public void GoKeys_LeadWhereTheMenuSays()
    {
        var go = Shortcuts.For(NavMap.Find("/")).Single(g => g.Key == "go").Keys;

        Assert.Equal(
            [
                ("g o", "Overview", ""), ("g m", "Serve › Models", "models"), ("g c", "Serve › Playground", "chat"), ("g e", "Evaluate", "evaluate"),
                ("g n", "Operate › Nodes", "nodes"), ("g s", "Operate › Services", "services"), ("g b", "Operate › Backups", "backup"),
                ("g k", "Access › Connect and API keys", "access"),
            ],
            go.Select(k => (k.Id, k.Label, k.Href!)).ToArray());
        Assert.Equal("g d", go[0].Alias); // the old key for Overview still works
        Assert.Equal(NavMap.Evaluate.Href, go.Single(k => k.Id == "g e").Href);
        Assert.All(go, k => Assert.True(NavMap.Find(k.Href!).Found, $"{k.Id} leads to {k.Href}, which is not a route"));
        Assert.Equal("models/new", Shortcuts.All(NavMap.Find("/")).Single(k => k.Id == "a").Href);
        Assert.Equal("chat", Shortcuts.All(NavMap.Find("/")).Single(k => k.Id == "n").Href);
    }

    [Theory]
    [InlineData("/models/example-8b/logs", "example-8b")]
    [InlineData("/models/example-8b", "example-8b")]
    [InlineData("/models/a%20b/overview", "a b")]
    [InlineData("/benchmark-history/example-8b", "example-8b")]
    public void OnAModelsPages_BAndTCarryThatModelsAddresses(string address, string modelId)
    {
        var keys = Shortcuts.For(NavMap.Find(address)).Single(g => g.Key == "model").Keys;

        Assert.Equal(ObjectLinks.ModelBenchmark(modelId), keys.Single(k => k.Id == "b").Href);
        Assert.Equal(ObjectLinks.ModelTune(modelId), keys.Single(k => k.Id == "t").Href);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/models")]
    [InlineData("/models/new")]
    [InlineData("/models/install")]
    [InlineData("/nodes/node-a")]
    public void OnOtherPages_BAndTLeadNowhere(string address)
    {
        var keys = Shortcuts.For(NavMap.Find(address)).Single(g => g.Key == "model").Keys;

        Assert.All(keys, k => Assert.Null(k.Href));
    }

    // ---------- The list against the script ----------

    [Fact]
    public void EveryListedKeyIsHandled_AndEveryHandledKeyIsListed()
    {
        // "g, then a letter" is one handler for every Go to key: it reads the letter's address from the list.
        var listed = Shortcuts.All(NavMap.Find("/")).Select(k => k.Id.StartsWith("g ", StringComparison.Ordinal) ? "g" : k.Id).Distinct().Order(StringComparer.Ordinal).ToArray();
        var handled = HandledKeys().Order(StringComparer.Ordinal).ToArray();

        Assert.Equal(listed, handled);
        Assert.Equal(handled.Length, handled.Distinct().Count());
    }

    [Fact]
    public void EveryHandlerOfTheTable_IsAFunctionOfTheScript_AndTheTableIsWhatTheKeysGoThrough()
    {
        string shell = Shell();
        var table = HandlerTable().Match(shell);

        foreach (Match entry in HandlerEntry().Matches(table.Groups["body"].Value))
        {
            Assert.Contains($"function {entry.Groups["handler"].Value}(", shell, StringComparison.Ordinal);
        }

        // One dispatch: the key's id is looked up in the table. The arrows are the tab rows' own listener.
        Assert.Contains("SHORTCUTS[id](event, id);", shell, StringComparison.Ordinal);
        Assert.Contains("document.addEventListener('keydown', SHORTCUTS.arrows, true);", shell, StringComparison.Ordinal);
        // A Go to key is any letter the list has an address for, the old "g d" included.
        Assert.Contains("goToKey(event, 'g ' + id.toLowerCase());", shell, StringComparison.Ordinal);
        Assert.Contains("rows[i].getAttribute('data-key') === id || rows[i].getAttribute('data-alias') === id", shell, StringComparison.Ordinal);
    }

    [Fact]
    public void TheScript_BuildsNoAddress_ItReadsTheOneTheServerWrote()
    {
        string shell = Shell();

        Assert.Contains("return rows[i].getAttribute('data-href');", shell, StringComparison.Ordinal);
        Assert.DoesNotMatch(GoWithALiteral(), shell); // go('models/new'), go("chat")
        Assert.DoesNotContain("var GO =", shell, StringComparison.Ordinal);
        Assert.DoesNotContain("location.pathname", shell, StringComparison.Ordinal); // no model id is cut out of the address
        foreach (string page in NavMap.Goals.SelectMany(g => g.Items).Select(i => i.Href).Where(h => h.Length > 0).Distinct())
        {
            Assert.DoesNotContain($"'{page}'", shell, StringComparison.Ordinal);
            Assert.DoesNotContain($"\"{page}\"", shell, StringComparison.Ordinal);
            Assert.DoesNotContain($"'{page}/", shell, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Shortcuts_AreOffWhileTyping_ButFindAndEscAreNot()
    {
        string shell = Shell();
        int dispatch = shell.IndexOf("var id = shortcutId(event);", StringComparison.Ordinal);
        int find = shell.IndexOf("if (id === 'ctrl+k' || id === 'esc') {", dispatch, StringComparison.Ordinal);
        int typing = shell.IndexOf("if (id === null || isTyping(event.target)) {", dispatch, StringComparison.Ordinal);
        int dialog = shell.IndexOf("if (openDialog() || activityIsOpen) {", dispatch, StringComparison.Ordinal);
        int table = shell.IndexOf("if (Object.prototype.hasOwnProperty.call(SHORTCUTS, id)) {", dispatch, StringComparison.Ordinal);

        // Ctrl K opens Find also from a field, and Esc closes the layer on top; every other key waits for both checks.
        Assert.True(dispatch > 0 && find > dispatch && typing > find && dialog > typing && table > dialog, "the order of the checks changed");
        Assert.Contains("tag === 'TEXTAREA' || tag === 'SELECT'", shell, StringComparison.Ordinal);
        Assert.Contains("el.isContentEditable", shell, StringComparison.Ordinal);
        Assert.Contains("(event.ctrlKey || event.metaKey) && !event.altKey && !event.shiftKey && (key === 'k' || key === 'K')", shell, StringComparison.Ordinal);
    }

    [Fact]
    public void Slash_FocusesThePagesFilter_AndOpensFindWhereThereIsNone()
    {
        string shell = Shell();
        var body = Regex.Match(shell, @"function focusFilterOrFind\(event\) \{(?<body>.*?)\n    \}\n", RegexOptions.Singleline).Groups["body"].Value;

        Assert.Contains("[data-shortcut-filter]", body, StringComparison.Ordinal);
        Assert.Contains("filters[0].focus();", body, StringComparison.Ordinal);
        Assert.Contains("openFind(document.activeElement);", body, StringComparison.Ordinal);
        Assert.True(body.IndexOf("filters[0].focus();", StringComparison.Ordinal) < body.IndexOf("openFind(", StringComparison.Ordinal));
    }

    [Fact]
    public void N_AsksFirstWhenAChatIsOpen_AndPressesThePagesOwnButtonOnlyAfterNewChat()
    {
        string shell = Shell();
        var body = Regex.Match(shell, @"function newChat\(event, id\) \{(?<body>.*?)\n    \}\n", RegexOptions.Singleline).Groups["body"].Value;

        Assert.Contains("if (chatIsOpen() && !button.hasAttribute('data-shortcut-asks') && ask && typeof ask.showModal === 'function') {", body, StringComparison.Ordinal);
        Assert.True(body.IndexOf("ask.showModal();", StringComparison.Ordinal) < body.IndexOf("button.click();", StringComparison.Ordinal));
        Assert.Contains("goToKey(event, id);", body, StringComparison.Ordinal); // from another page: the Playground
        Assert.Contains("dialog.id === 'newchat-dialog' && dialog.returnValue === 'confirm'", shell, StringComparison.Ordinal);

        // What "a chat is open" reads is still what the Playground draws (Pages/Chat.razor is not this package's file).
        Assert.Contains("'[data-chat-open], #chat-conversation .msg'", shell, StringComparison.Ordinal);
        string chat = RepoFile("src/MirbadLLM.Web/Components/Pages/Chat.razor");
        Assert.Contains("id=\"chat-conversation\"", chat, StringComparison.Ordinal);
        // The Playground of option C puts the question itself (its own ConfirmDialog), and says so to the key.
        Assert.Contains("data-shortcut=\"new-chat\" data-shortcut-asks=\"true\"", chat, StringComparison.Ordinal);
    }

    [Fact]
    public void TheScript_GivesTheContractHooksBehaviour_AndNoLongerDrivesTheRail()
    {
        string shell = Shell();

        foreach (string hook in new[] { "[data-activity-open]", "[data-find-open]", "[data-shortcuts-open]" })
        {
            Assert.Contains($"closest('{hook}')", shell, StringComparison.Ordinal);
        }

        Assert.Contains("closest('[data-tour-start]')", RepoFile("src/MirbadLLM.Web/wwwroot/js/tour.js"), StringComparison.Ordinal);

        // The side rail, its drawer and the phone bar are gone with the old shell; the old tab row's edge fades and the
        // old figures' count-up are gone with the old look of the parts (phase 8).
        foreach (string gone in new[] { "data-nav-toggle", "data-nav-close", "data-nav-backdrop", "sidenav", "bottomnav", ".jobs-workspace", ".tabs-list", "[data-count-up]", ".tile-number" })
        {
            Assert.DoesNotContain(gone, shell, StringComparison.Ordinal);
        }

        // What the pages still use stays.
        foreach (string kept in new[] { "[data-theme-toggle]", "[data-skip-link]", "time[data-fmt=\"hm\"]", "[data-roving-tabs]", "[data-row-menu-trigger]", "[data-live-at]" })
        {
            Assert.Contains(kept, shell, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ThePanelAndFind_MoveFocusInKeepItInAndGiveItBack()
    {
        string shell = Shell();

        // Activity: focus goes to the panel's Close button, Tab stays in the panel, Esc and the scrim close it.
        Assert.Contains("(panel.querySelector('[data-activity-close]') || panel).focus({ preventScroll: true });", shell, StringComparison.Ordinal);
        Assert.Contains("keepTabInside(activityPanel(), event);", shell, StringComparison.Ordinal);
        Assert.Contains("target.closest('[data-activity-close]') || target.closest('[data-activity-scrim]')", shell, StringComparison.Ordinal);
        // Find: the input keeps the focus and names the current line; Enter follows the line's own link.
        Assert.Contains("input.setAttribute('aria-activedescendant', option.id);", shell, StringComparison.Ordinal);
        Assert.Contains("active.click();", shell, StringComparison.Ordinal);
        // Both give the focus back to what opened them, and the focus never stays inside a layer that closed.
        Assert.Contains("leaveLayer(activityPanel(), restoreFocus ? opener : null, '[data-activity-open]');", shell, StringComparison.Ordinal);
        Assert.Contains("leaveLayer(root, restoreFocus ? opener : null, null);", shell, StringComparison.Ordinal);
    }

    // ---------- The dialog ----------

    [Fact]
    public void TheDialog_PrintsTheList_AndWritesEachKeysAddress()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<ShortcutsDialog>();

        var dialog = cut.Find("dialog#shortcuts-dialog");
        Assert.Equal("c-ui c-dlg c-dlg--wide", dialog.GetAttribute("class")); // option C's look, on a page that is not rebuilt too
        Assert.Equal("Keyboard shortcuts", cut.Find($"#{dialog.GetAttribute("aria-labelledby")}").TextContent);
        Assert.Equal("Off while you type in a field or a dialog is open. ? opens and closes this list.", cut.Find("[data-testid=shortcuts-note]").TextContent);
        Assert.Equal("Close keyboard shortcuts", cut.Find("[data-shortcuts-close]").GetAttribute("aria-label"));
        Assert.Equal(["Go to · g, then a letter", "Anywhere", "On this page", "On a model's pages"], cut.FindAll("#shortcuts-dialog h3").Select(h => h.TextContent).ToArray());

        var keys = Shortcuts.All(NavMap.Find("/")).ToList();
        var rows = cut.FindAll("#shortcuts-dialog dt[data-key]");
        Assert.Equal(18, rows.Count);
        Assert.Equal(keys.Select(k => k.Id).ToArray(), rows.Select(r => r.GetAttribute("data-key")!).ToArray());
        foreach (var (key, row) in keys.Zip(rows))
        {
            Assert.Equal(key.Href, row.GetAttribute("data-href"));
            Assert.Equal(key.Caps, row.QuerySelectorAll("kbd").Select(k => k.TextContent).ToArray());
            Assert.StartsWith(key.Label, row.NextElementSibling!.TextContent.Trim(), StringComparison.Ordinal);
        }

        var overview = cut.Find("dt[data-key='g o']");
        Assert.Equal("g d", overview.GetAttribute("data-alias"));
        Assert.True(overview.HasAttribute("data-href")); // Overview's address is the base itself: present and empty
        Assert.Contains("(g d still works)", overview.NextElementSibling!.TextContent, StringComparison.Ordinal);
        Assert.False(cut.Find("dt[data-key=b]").HasAttribute("data-href")); // not on a model's page
    }

    [Fact]
    public void OnAModelsPage_TheDialogWritesThatModelsBenchmarkAndTuneAddresses()
    {
        using var ctx = new BunitContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("models/example-8b/logs");

        var cut = ctx.Render<ShortcutsDialog>();

        Assert.Equal("models/example-8b/benchmark", cut.Find("dt[data-key=b]").GetAttribute("data-href"));
        Assert.Equal("models/example-8b/tune", cut.Find("dt[data-key=t]").GetAttribute("data-href"));
    }

    [Fact]
    public void TheNewChatQuestion_NamesTheConsequence_AndKeepingTheChatHasTheFocus()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<ShortcutsDialog>();

        var dialog = cut.Find("dialog#newchat-dialog");
        Assert.Equal("c-ui c-dlg", dialog.GetAttribute("class"));
        Assert.Equal("Start a new chat?", cut.Find($"#{dialog.GetAttribute("aria-labelledby")}").TextContent);
        Assert.Equal("The conversation on this page is cleared. It cannot be brought back.", cut.Find($"#{dialog.GetAttribute("aria-describedby")}").TextContent);
        Assert.Equal("dialog", dialog.QuerySelector("form")!.GetAttribute("method")); // the buttons close it natively
        var keep = cut.Find("[data-testid=newchat-cancel]");
        Assert.Equal("Keep this chat", keep.TextContent);
        Assert.True(keep.HasAttribute("autofocus"));
        Assert.Equal("cancel", keep.GetAttribute("value"));
        var confirm = cut.Find("[data-testid=newchat-confirm]");
        Assert.Equal("New chat", confirm.TextContent);
        Assert.Equal("confirm", confirm.GetAttribute("value"));
        Assert.Contains("c-btn--confirm-danger", confirm.ClassList);
    }

    [GeneratedRegex(@"var SHORTCUTS = \{(?<body>[^}]*)\};")]
    private static partial Regex HandlerTable();

    [GeneratedRegex(@"'(?<key>[^']+)':\s*(?<handler>[A-Za-z]+)")]
    private static partial Regex HandlerEntry();

    [GeneratedRegex(@"\bgo\(\s*['""]")]
    private static partial Regex GoWithALiteral();
}
