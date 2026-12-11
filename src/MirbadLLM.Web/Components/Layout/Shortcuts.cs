using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.Web.Components.Layout;

/// <summary>One keyboard shortcut as the shortcuts list prints it and as <c>wwwroot/js/shell.js</c> reads it.</summary>
/// <param name="Id">The key's id, written to the page as <c>data-key</c>: "g o", "ctrl+k", "a", "esc", "arrows".</param>
/// <param name="Caps">The key caps, in the order they are pressed.</param>
/// <param name="Label">What the key does.</param>
/// <param name="Href">Where the key leads, relative to the base; null when the key does not navigate (or, for
/// <c>b</c> and <c>t</c>, when the page is not about a model). Written to the page as <c>data-href</c>.</param>
/// <param name="Alias">An older key that still does the same ("g d"), written as <c>data-alias</c>.</param>
/// <param name="Note">A short remark printed after the label.</param>
public sealed record ShortcutKey(string Id, IReadOnlyList<string> Caps, string Label, string? Href = null, string? Alias = null, string? Note = null);

/// <summary>A group of the shortcuts list.</summary>
/// <param name="Key">Stable key: "go", "anywhere", "page", "model".</param>
/// <param name="Title">The group's heading.</param>
/// <param name="Keys">Its shortcuts, in the order printed.</param>
public sealed record ShortcutGroup(string Key, string Title, IReadOnlyList<ShortcutKey> Keys);

/// <summary>
/// The keyboard shortcuts (redesign changes.md shell item 9; review SH-15): 18 keys in four groups. This list is the one
/// source: <see cref="ShortcutsDialog"/> prints it, and with each key it writes the address the key leads to, taken from
/// <see cref="NavMap"/> and <see cref="ObjectLinks"/>, so <c>js/shell.js</c> builds no address itself.
/// <c>ShortcutsTests</c> fails the build when a key is listed here and not handled in the script, or handled and not
/// listed.
/// </summary>
public static class Shortcuts
{
    /// <summary>The note of the list: when the keys are off.</summary>
    public const string Note = "Off while you type in a field or a dialog is open.";

    /// <summary>The four groups for a page at <paramref name="place"/>: on a model's pages <c>b</c> and <c>t</c> carry that model's addresses.</summary>
    public static IReadOnlyList<ShortcutGroup> For(NavPlace place)
    {
        ArgumentNullException.ThrowIfNull(place);
        string? model = place.Subject == NavSubject.Model ? place.SubjectId : null;
        return
        [
            new("go", "Go to · g, then a letter",
            [
                new("g o", ["g", "o"], NavMap.Overview.Label, NavMap.Overview.Href, Alias: "g d", Note: "g d still works"),
                Go("m", NavMap.Serve, "models"),
                Go("c", NavMap.Serve, "chat"),
                new("g e", ["g", "e"], NavMap.Evaluate.Label, NavMap.Evaluate.Href),
                Go("n", NavMap.Operate, "nodes"),
                Go("s", NavMap.Operate, "services"),
                Go("b", NavMap.Operate, "backup"),
                Go("k", NavMap.Access, "connect", "Connect and API keys"),
            ]),
            new("anywhere", "Anywhere",
            [
                new("ctrl+k", ["Ctrl", "K"], "Find a model, node, page or action"),
                new("a", ["a"], "Add a model", Item(NavMap.Serve, "new").Href),
                new("n", ["n"], "New chat in the Playground; asks first when a chat is open", Item(NavMap.Serve, "chat").Href),
                new(".", ["."], "Open Activity"),
                new("?", ["?"], "This list"),
                new("esc", ["Esc"], "Close a dialog, a panel, the tour or this list"),
            ]),
            new("page", "On this page",
            [
                new("/", ["/"], "Focus the filter where the page has one; on other pages it opens Find"),
                new("arrows", ["←", "→"], "Move between tabs or options once one has focus"),
            ]),
            new("model", "On a model's pages",
            [
                new("b", ["b"], "Run a benchmark; opens its confirmation first", model is null ? null : ObjectLinks.ModelBenchmark(model)),
                new("t", ["t"], "Tune it; opens its confirmation first", model is null ? null : ObjectLinks.ModelTune(model)),
            ]),
        ];
    }

    /// <summary>Every key of <see cref="For"/>, in order.</summary>
    public static IEnumerable<ShortcutKey> All(NavPlace place) => For(place).SelectMany(g => g.Keys);

    private static ShortcutKey Go(string letter, NavGoal goal, string itemKey, string? pageName = null) =>
        new($"g {letter}", ["g", letter], $"{goal.Label} › {pageName ?? Item(goal, itemKey).Label}", Item(goal, itemKey).Href);

    private static NavItem Item(NavGoal goal, string key) => goal.Items.First(i => i.Key == key);
}
