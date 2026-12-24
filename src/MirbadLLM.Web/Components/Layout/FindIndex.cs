using MirbadLLM.Core;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.Web.Components.Layout;

/// <summary>One line of Find.</summary>
/// <param name="Id">Stable id within the list ("go-serve-models", "model-example-8b"); the element id is "find-" plus this.</param>
/// <param name="Label">What is printed.</param>
/// <param name="Href">Where it leads, relative to the base (<see cref="NavMap"/>, <see cref="ObjectLinks"/>).</param>
/// <param name="Note">Printed at the right: a state and a node, or the key that does the same.</param>
/// <param name="Words">What typing is matched against, lower case.</param>
public sealed record FindItem(string Id, string Label, string Href, string? Note, string Words);

/// <summary>A group of Find.</summary>
/// <param name="Key">"go", "models", "nodes" or "actions".</param>
/// <param name="Title">The group's heading.</param>
/// <param name="Items">Its lines.</param>
public sealed record FindGroup(string Key, string Title, IReadOnlyList<FindItem> Items);

/// <summary>
/// What Find lists (redesign changes.md shell item 8): every page of the menu, every model, every node, and the
/// actions the product has a page for. Addresses come from <see cref="NavMap"/> and <see cref="ObjectLinks"/>.
/// </summary>
public static class FindIndex
{
    /// <summary>The groups, in the order printed. A group with nothing in it is left out.</summary>
    /// <param name="status">The nodes, pending ones included.</param>
    /// <param name="snapshot">The models and their states.</param>
    /// <param name="place">Where the page is: on a model's pages the actions for that model are added.</param>
    /// <param name="can">Whether the user has a role: pages and actions they cannot use are left out.</param>
    /// <param name="development">True in the Development environment, where the sample of the parts exists.</param>
    public static IReadOnlyList<FindGroup> Build(FleetStatus status, LiveSnapshot snapshot, NavPlace place, bool development, Func<UserRole, bool> can)
    {
        ArgumentNullException.ThrowIfNull(status);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(place);
        ArgumentNullException.ThrowIfNull(can);
        var keys = Shortcuts.All(place).Where(k => k.Href is not null).ToList();
        string? KeyOf(string href) => keys.FirstOrDefault(k => string.Equals(k.Href, href, StringComparison.Ordinal))?.Id.ToUpperInvariant();

        var go = new List<FindItem>();
        foreach (var goal in NavMap.Goals.Where(g => development || g != NavMap.Development))
        {
            foreach (var item in goal.Items.Where(i => can(i.Needs)))
            {
                string label = $"{goal.Label} › {item.Label}";
                go.Add(Item($"go-{goal.Key}-{item.Key}", label, item.Href, KeyOf(item.Href), "go to page"));
            }
        }

        var all = snapshot.Models ?? [];
        string NodeName(string id) =>
            status.Nodes.Concat(status.PendingNodes).FirstOrDefault(n => string.Equals(n.Id, id, StringComparison.Ordinal))?.Name ?? id;
        var models = new List<FindItem>();
        foreach (var model in all.OrderBy(m => m.Id, StringComparer.Ordinal))
        {
            var state = snapshot.Statuses?.GetValueOrDefault(model.Id)?.State;
            string word = state is { } known ? UiFormat.StateName(known) : "State not reported";
            string note = model.Placement?.NodeId is { Length: > 0 } node ? $"{word} · {NodeName(node)}" : word;
            string label = string.Equals(model.Id, model.ServedName, StringComparison.Ordinal) ? model.Id : $"{model.Id} · {model.ServedName}";
            models.Add(Item($"model-{model.Id}", label, ObjectLinks.Model(model.Id), note, "model"));
        }

        var nodes = new List<FindItem>();
        foreach (var node in status.Nodes.Concat(status.PendingNodes))
        {
            string label = string.Equals(node.Id, node.Name, StringComparison.Ordinal) ? node.Id : $"{node.Id} · {node.Name}";
            nodes.Add(Item($"node-{node.Id}", label, ObjectLinks.Node(node.Id), StateBadge.NodeLook(node.State, node.Draining).Label, "node"));
        }

        var actions = new List<FindItem>();
        if (can(UserRole.Operator))
        {
            actions.Add(Action("add-model", "Add a model", Page(NavMap.Serve, "new")));
            actions.Add(Action("install", "Install a model from a recipe", Page(NavMap.Serve, "install")));
            actions.Add(Action("run-suite", "Run a scenario suite", Page(NavMap.Evaluate, "run")));
        }

        if (can(UserRole.Admin))
        {
            actions.Add(Action("api-key", "Create an API key", Page(NavMap.Access, "keys")));
            actions.Add(Action("user", "Add a user", Page(NavMap.Access, "users")));
            actions.Add(Action("backup", "Back up now", Page(NavMap.Operate, "backup")));
            actions.Add(Action("restore", "Restore from a backup file", Page(NavMap.Operate, "restore")));
        }

        if (place.Subject == NavSubject.Model && place.SubjectId is { } id && all.FirstOrDefault(m => string.Equals(m.Id, id, StringComparison.Ordinal)) is { } current)
        {
            if (can(UserRole.Operator))
            {
                actions.Add(Item("benchmark", $"Benchmark {current.ServedName}", ObjectLinks.ModelBenchmark(id), "B", "action"));
                actions.Add(Item("tune", $"Tune {current.ServedName}", ObjectLinks.ModelTune(id), "T", "action"));
            }

            if (snapshot.Statuses?.GetValueOrDefault(id)?.State == ModelState.Ready)
            {
                // The Playground lists Ready models only, so the action is offered for a Ready model only.
                actions.Add(Item("chat", $"Chat with {current.ServedName}", $"{Page(NavMap.Serve, "chat")}?model={Uri.EscapeDataString(current.ServedName)}", null, "action playground"));
            }
        }

        FindGroup[] groups = [new("go", "Go to", go), new("models", "Models", models), new("nodes", "Nodes", nodes), new("actions", "Actions", actions)];
        return [.. groups.Where(g => g.Items.Count > 0)];

        FindItem Action(string key, string label, string href) => Item($"action-{key}", label, href, KeyOf(href) is { Length: 1 } letter ? letter : null, "action");
    }

    private static string Page(NavGoal goal, string key) => goal.Items.First(i => i.Key == key).Href;

    private static FindItem Item(string id, string label, string href, string? note, string kind) =>
        new(id, label, href, note, $"{label} {note} {kind}".ToLowerInvariant());
}
