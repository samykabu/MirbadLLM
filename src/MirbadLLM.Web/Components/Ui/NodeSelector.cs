using Microsoft.AspNetCore.Components;
using MirbadLLM.Core;

namespace MirbadLLM.Web.Components.Ui;

/// <summary>
/// The node choice of the per-node pages (design §8.3, §9.1; MN-120): the selectable nodes, the <c>?node=</c> query key
/// that keeps the choice, and the node to show. The Overview's Scope control and Services' node select draw it; the
/// component that drew it before option C is gone (phase 8).
/// </summary>
public static class NodeSelector
{
    /// <summary>The query parameter that keeps the selection.</summary>
    public const string DefaultQueryKey = "node";

    /// <summary>One selectable node.</summary>
    /// <param name="Id">Node id.</param>
    /// <param name="Name">Display name (the id when it has none).</param>
    /// <param name="State">Current state; anything but Online is named next to the node.</param>
    /// <param name="Draining">Draining flag (named next to the node).</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Justification = "The name the pages and tests use since MN-120; it was a Razor component's type, which the analyzer does not read.")]
    public sealed record Option(string Id, string Name, NodeState State, bool Draining = false);

    /// <summary>
    /// The selectable nodes from the Nodes page's rows (registry merged with live status, ordered by name): every node
    /// except one still pending approval, which the master sends nothing to (design §3.2). Revoked nodes are never rows.
    /// </summary>
    public static List<Option> From(IEnumerable<MirbadLLM.Web.Components.Pages.Nodes.NodeRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return [.. rows.Where(r => r.State != NodeState.PendingApproval).Select(r => new Option(r.Id, r.Name, r.State, r.Draining))];
    }

    /// <summary>The value of <c>?{queryKey}=</c> in the current URL, or null.</summary>
    public static string? FromQuery(NavigationManager nav, string queryKey = DefaultQueryKey)
    {
        ArgumentNullException.ThrowIfNull(nav);
        string? value = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(new Uri(nav.Uri).Query)
            .GetValueOrDefault(queryKey)
            .FirstOrDefault();
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    /// <summary>
    /// The node to show: <paramref name="requested"/> when it is one of <paramref name="nodes"/>, else
    /// <paramref name="defaultId"/> when it is, else the first node; <paramref name="defaultId"/> with no nodes at all.
    /// </summary>
    public static string Resolve(IReadOnlyList<Option> nodes, string? requested, string defaultId)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        if (requested is not null && nodes.Any(n => n.Id == requested))
        {
            return requested;
        }

        return nodes.Count == 0 || nodes.Any(n => n.Id == defaultId) ? defaultId : nodes[0].Id;
    }

    /// <summary>"Offline", "Draining", "Degraded"…; null for an Online node that is not draining.</summary>
    public static string? StateSuffix(Option node)
    {
        ArgumentNullException.ThrowIfNull(node);
        string? state = node.State switch
        {
            NodeState.Online => null,
            NodeState.PendingApproval => "Pending approval",
            NodeState.PendingTakeover => "Pending takeover",
            _ => node.State.ToString(),
        };
        return node.Draining ? state is null ? "Draining" : $"{state}, draining" : state;
    }
}
