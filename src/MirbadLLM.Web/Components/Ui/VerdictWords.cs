using System.Globalization;
using MirbadLLM.Core;

namespace MirbadLLM.Web.Components.Ui;

/// <summary>The Overview verdict's level (phase 9 common change 2).</summary>
public enum VerdictLevel
{
    /// <summary>Green: nothing is failed, paused, blocked or waiting.</summary>
    Calm,

    /// <summary>Amber: the attention list holds something ("5 need you").</summary>
    NeedsYou,

    /// <summary>Red: a maintenance window is open, so clients of a paused model get 503 ("Serving interrupted").</summary>
    Interrupted,

    /// <summary>The model states were not read: the counts say nothing.</summary>
    Unknown,
}

/// <summary>One piece of the verdict's count sentence.</summary>
/// <param name="Key">"ready", "failed", "starting", "stopping", "unknown" or "stopped".</param>
/// <param name="Text">"4 Ready", "1 failed", "12 stopped (1 paused, 1 start blocked)".</param>
public sealed record VerdictPart(string Key, string Text);

/// <summary>
/// The words of the Overview verdict (phase 9 common changes 2, 3, 4 and r4 fix 1), as pure functions so the page and
/// the Nodes card use the same sentences. Every count is <see cref="FleetStatus"/>'s; the two subsets inside the
/// stopped count (paused, start blocked) are read with the product's own data (<see cref="MaintenanceState.PausedModelIds"/>,
/// <see cref="ModelStatus.ImageChanged"/>), because FleetStatus does not count them.
/// </summary>
public static class VerdictWords
{
    /// <summary>
    /// Red while a maintenance window is open (its clients get 503); else amber while the attention list holds anything
    /// (a failed model, a blocked start, a node that cannot serve or waits for approval, a job that needs recovery); else
    /// green. Unknown when the model states were not read and nothing else is wrong.
    /// </summary>
    public static VerdictLevel Level(FleetStatus fleet, IReadOnlyList<MaintenanceState> windows)
    {
        ArgumentNullException.ThrowIfNull(fleet);
        ArgumentNullException.ThrowIfNull(windows);
        return windows.Count > 0 ? VerdictLevel.Interrupted
            : fleet.AttentionCount > 0 ? VerdictLevel.NeedsYou
            : !fleet.ModelStatesKnown ? VerdictLevel.Unknown
            : VerdictLevel.Calm;
    }

    /// <summary>The level's words: "Serving interrupted", "5 need you", "All 4 models Ready".</summary>
    public static string Heading(VerdictLevel level, FleetStatus fleet)
    {
        ArgumentNullException.ThrowIfNull(fleet);
        int n = fleet.AttentionCount;
        return level switch
        {
            VerdictLevel.Interrupted => "Serving interrupted",
            VerdictLevel.NeedsYou => n == 1 ? "1 needs you" : Inv($"{n} need you"),
            VerdictLevel.Unknown => "Model states not read",
            _ => CalmHeading(fleet.Models),
        };
    }

    /// <summary>
    /// Green's words: "All 4 models Ready" when every model that is not Stopped is Ready; "3 of 4 models Ready" while one
    /// starts; "No model is running" when all are stopped; "No models yet" with none.
    /// </summary>
    public static string CalmHeading(ModelCounts counts)
    {
        int shouldRun = counts.Total - counts.Stopped;
        return counts.Total == 0 ? "No models yet"
            : shouldRun == 0 ? "No model is running"
            : counts.Ready == shouldRun ? (counts.Ready == 1 ? "1 model Ready" : Inv($"All {counts.Ready} models Ready"))
            : Inv($"{counts.Ready} of {shouldRun} {(shouldRun == 1 ? "model" : "models")} Ready");
    }

    /// <summary>
    /// The count sentence (r4 fix 1): "4 Ready · 1 failed · 1 starting · 12 stopped (1 paused, 1 start blocked)". Ready
    /// always shows; a state with no model is left out; paused and start-blocked models are named inside the stopped
    /// count. The parts add up to the top bar's "Ready 4 / 18".
    /// </summary>
    public static IReadOnlyList<VerdictPart> CountParts(ModelCounts counts, int paused, int blocked)
    {
        var parts = new List<VerdictPart>(6) { new("ready", Inv($"{counts.Ready} Ready")) };
        Add("failed", counts.Failed, "failed");
        Add("starting", counts.Starting, "starting");
        Add("stopping", counts.Stopping, "stopping");
        Add("unknown", counts.Unknown, "not reported");
        if (counts.Stopped > 0)
        {
            var held = new List<string>(2);
            if (paused > 0)
            {
                held.Add(Inv($"{paused} paused"));
            }

            if (blocked > 0)
            {
                held.Add(Inv($"{blocked} start blocked"));
            }

            parts.Add(new("stopped", Inv($"{counts.Stopped} stopped") + (held.Count > 0 ? $" ({string.Join(", ", held)})" : "")));
        }

        return parts;

        void Add(string key, int count, string word)
        {
            if (count > 0)
            {
                parts.Add(new(key, Inv($"{count} {word}")));
            }
        }
    }

    /// <summary>The count parts joined: "4 Ready · 1 failed · 12 stopped (1 paused)".</summary>
    public static string CountSentence(ModelCounts counts, int paused, int blocked) =>
        string.Join(" · ", CountParts(counts, paused, blocked).Select(p => p.Text));

    /// <summary>
    /// The stopped models that an open maintenance window paused (<see cref="PausedBy"/>)
    /// and the stopped models whose start is refused until the recipe image is refreshed (<see cref="ModelStatus.ImageChanged"/>).
    /// A model can be both. Zero when the snapshot holds no states.
    /// </summary>
    public static (int Paused, int Blocked) StoppedHeld(LiveSnapshot? snapshot)
    {
        if (snapshot?.Models is not { } models || snapshot.Statuses is not { } statuses)
        {
            return (0, 0);
        }

        var windows = snapshot.Windows;
        int paused = 0, blocked = 0;
        foreach (var model in models)
        {
            if (statuses.GetValueOrDefault(model.Id) is not { State: ModelState.Stopped } status)
            {
                continue;
            }

            if (PausedBy(windows, model) is not null)
            {
                paused++;
            }

            if (status.ImageChanged is not null)
            {
                blocked++;
            }
        }

        return (paused, blocked);
    }

    /// <summary>
    /// The one "paused" rule of the Overview (the verdict's count and the Models card's "paused, clients get 503" flag):
    /// the open window whose job paused <paramref name="model"/>, the one that lists it in
    /// <see cref="MaintenanceState.PausedModelIds"/> (a restoration holds the models it has not put back). A window that
    /// lists nothing (a benchmark, a tuning run, recovery mode) pauses the API for every model it covers, and the
    /// verdict's first line says so once; it does not make every stopped model a paused one. Null when no window lists it.
    /// </summary>
    public static MaintenanceState? PausedBy(IReadOnlyList<MaintenanceState> windows, ModelDefinition model)
    {
        ArgumentNullException.ThrowIfNull(windows);
        ArgumentNullException.ThrowIfNull(model);
        return windows.FirstOrDefault(w => w.PausedModelIds?.Contains(model.Id, StringComparer.Ordinal) == true);
    }

    /// <summary>
    /// The one node sentence (common change 4): "4 online · 1 offline · 1 awaiting approval", each state named apart,
    /// draining nodes as "draining"; "Nodes not read" when the node list failed; "no node yet" with none.
    /// </summary>
    public static string NodeSentence(FleetStatus fleet)
    {
        ArgumentNullException.ThrowIfNull(fleet);
        if (!fleet.NodesKnown)
        {
            return "Nodes not read";
        }

        var words = fleet.Nodes.Concat(fleet.PendingNodes).Select(n => NodeWord(n.State, n.Draining)).ToList();
        if (words.Count == 0)
        {
            return "no node yet";
        }

        return string.Join(" · ", words
            .GroupBy(w => w)
            .OrderBy(g => Array.IndexOf(NodeOrder, g.Key) is var i and >= 0 ? i : NodeOrder.Length)
            .Select(g => Inv($"{g.Count()} {g.Key}")));
    }

    /// <summary>
    /// The node part of the verdict: "2 nodes online" when every node is online and none waits; otherwise
    /// "Nodes: 4 online · 1 offline · 1 awaiting approval".
    /// </summary>
    public static string NodeLine(FleetStatus fleet)
    {
        ArgumentNullException.ThrowIfNull(fleet);
        bool allOnline = fleet.NodesKnown && fleet.PendingNodes.Count == 0 && fleet.Nodes.Count > 0
            && fleet.Nodes.All(n => n.State == NodeState.Online && !n.Draining);
        return allOnline
            ? Inv($"{fleet.Nodes.Count} {(fleet.Nodes.Count == 1 ? "node" : "nodes")} online")
            : $"Nodes: {NodeSentence(fleet)}";
    }

    /// <summary>
    /// Telemetry coverage, a label of its own (common change 4): "4 of 5 nodes report memory", "1 of 1 node reports
    /// memory", "no node reports memory".
    /// </summary>
    public static string MemoryCoverage(int reporting, int enrolled)
    {
        if (reporting <= 0)
        {
            return "no node reports memory";
        }

        return Inv($"{reporting} of {enrolled} {(enrolled == 1 ? "node" : "nodes")} {(reporting == 1 ? "reports" : "report")} memory");
    }

    /// <summary>The line under a scope (common change 8): "Showing demo-dgx".</summary>
    public static string Showing(string nodeName) => $"Showing {nodeName}";

    /// <summary>The order node states are named in: serving first, then the ones that cannot serve.</summary>
    private static readonly string[] NodeOrder = ["online", "degraded", "draining", "incompatible", "offline", "pending takeover", "awaiting approval"];

    private static string NodeWord(NodeState state, bool draining) => state switch
    {
        NodeState.PendingApproval => "awaiting approval",
        _ => StateBadge.NodeLook(state, draining).Label.ToLowerInvariant(),
    };

    private static string Inv(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
