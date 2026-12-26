using System.Globalization;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.Web.Components.Pages;

namespace MirbadLLM.Web.Components.Ui;

/// <summary>
/// How many models are in each state (redesign changes.md 0.6; review XC-10, D-05, D-16). A model's state is its
/// <see cref="ModelStatus.State"/>, never "has a KPI reading". Failed is its own count, never part of Stopped, and a
/// model with no status reading is <see cref="Unknown"/>, never part of Stopped either, so the six counts add up to
/// <see cref="Total"/>.
/// </summary>
public readonly record struct ModelCounts(int Ready, int Starting, int Stopping, int Failed, int Stopped, int Unknown)
{
    /// <summary>Every model counted.</summary>
    public int Total => Ready + Starting + Stopping + Failed + Stopped + Unknown;

    /// <summary>Starting, Ready and Stopping: the models that hold their memory (the Models list's "Running" group).</summary>
    public int Running => Ready + Starting + Stopping;

    /// <summary>Counts <paramref name="states"/>; null is a model with no status reading.</summary>
    public static ModelCounts Of(IEnumerable<ModelState?> states)
    {
        ArgumentNullException.ThrowIfNull(states);
        int ready = 0, starting = 0, stopping = 0, failed = 0, stopped = 0, unknown = 0;
        foreach (var state in states)
        {
            switch (state)
            {
                case ModelState.Ready: ready++; break;
                case ModelState.Starting: starting++; break;
                case ModelState.Stopping: stopping++; break;
                case ModelState.Failed: failed++; break;
                case ModelState.Stopped: stopped++; break;
                default: unknown++; break;
            }
        }

        return new ModelCounts(ready, starting, stopping, failed, stopped, unknown);
    }

    /// <summary>
    /// The models that are not Ready, each state named apart: "1 failed · 1 starting · 2 stopped models",
    /// "0 stopped models" when every model is Ready. States with no model are left out, except stopped.
    /// </summary>
    public string NotReadyText()
    {
        var parts = new List<string>(5);
        Add(Failed, "failed");
        Add(Starting, "starting");
        Add(Stopping, "stopping");
        Add(Unknown, "not reported");
        parts.Add(string.Create(CultureInfo.InvariantCulture, $"{Stopped} stopped {(Stopped == 1 ? "model" : "models")}"));
        return string.Join(" · ", parts);

        void Add(int count, string word)
        {
            if (count > 0)
            {
                parts.Add(string.Create(CultureInfo.InvariantCulture, $"{count} {word}"));
            }
        }
    }
}

/// <summary>What an attention item is about.</summary>
public enum AttentionKind
{
    /// <summary>A model.</summary>
    Model,

    /// <summary>A node.</summary>
    Node,

    /// <summary>A benchmark job.</summary>
    Job,

    /// <summary>
    /// A model whose image tag now names another image than its recipe refresh pinned (<see cref="ModelStatus.ImageChanged"/>):
    /// a start is refused until the recipe image is refreshed. Its own kind, so a failed model with a changed image is
    /// two items, each with its own way out.
    /// </summary>
    Image,
}

/// <summary>One thing that needs the operator, with what a screen needs to print it.</summary>
/// <param name="Kind">Model, node or job.</param>
/// <param name="Id">The object's id (a job's key on the Evidence Board).</param>
/// <param name="Name">The object's display name: a model's served name, a node's name, a job's title.</param>
/// <param name="Reason">Why, in a word or two: "Failed", "Stalled", "Slow", "Degraded", "Offline", "Draining",
/// "Pending approval", "Needs recovery".</param>
/// <param name="Href">The object's address (<see cref="ObjectLinks"/>).</param>
/// <param name="Detail">The cause in a sentence, when the product knows one: a model's error or progress text, a node's
/// reasons, a job's recovery note.</param>
/// <param name="NodeId">The node concerned: a model's placement, the node itself, a job's node; null when none.</param>
public sealed record AttentionItem(AttentionKind Kind, string Id, string Name, string Reason, string Href, string? Detail = null, string? NodeId = null)
{
    /// <summary>
    /// The sentence Needs you prints, when the builder knows it better than the first sentence of <see cref="Detail"/>:
    /// a node's is the first sentence of each of its reasons. Null: <see cref="AttentionWords.Cause"/> takes it from
    /// <see cref="Detail"/>.
    /// </summary>
    public string? Cause { get; init; }

    /// <summary>Since when the object is in this state (a failed model's state time); null when the product has none.</summary>
    public DateTimeOffset? Since { get; init; }
}

/// <summary>
/// The one reading of the fleet's state counts and of what needs the operator, shared by the status bar, the rail and
/// the pages (redesign changes.md 0.6 and shell items 2 to 4). Built from one <see cref="LiveSnapshot"/>, the node
/// rows and the jobs that need recovery; <see cref="ReadAsync"/> gathers those from the services.
/// <para>The attention list (owner's rule, 11 Dec 2026): a Failed model; a Ready model that is stalled or slow
/// (<see cref="ModelProgress.Assess"/>); a node that is not Online or is draining (revoked nodes are left out); a node
/// waiting for approval; a job that needs recovery; a model whose image changed (phase 8). A model that is only Starting
/// or Stopping is not on it. The list is in harm order (<see cref="AttentionWords.Harm"/>, phase 9).</para>
/// </summary>
public sealed record FleetStatus
{
    /// <summary>Nothing read yet.</summary>
    public static readonly FleetStatus Empty = new();

    /// <summary>The fleet's model counts. All zero when the model list was not read.</summary>
    public ModelCounts Models { get; init; }

    /// <summary>
    /// False when the model list or the model states were not read: the counts then say nothing about Ready, and a
    /// reader prints them as missing.
    /// </summary>
    public bool ModelStatesKnown { get; init; }

    /// <summary>
    /// What needs the operator, most harmful first (<see cref="AttentionWords.Harm"/>): jobs that need recovery, failed
    /// models, stalled or slow models, nodes that cannot serve, models whose image changed, nodes waiting for approval;
    /// within a rank in the order the models and nodes are listed.
    /// </summary>
    public IReadOnlyList<AttentionItem> Attention { get; init; } = [];

    /// <summary>The attention count.</summary>
    public int AttentionCount => Attention.Count;

    /// <summary>The nodes that hold (or can hold) models: every row given except revoked and pending ones.</summary>
    public IReadOnlyList<Nodes.NodeRow> Nodes { get; init; } = [];

    /// <summary>The nodes waiting for approval.</summary>
    public IReadOnlyList<Nodes.NodeRow> PendingNodes { get; init; } = [];

    /// <summary>
    /// False when the node list could not be read (no node services, or the read failed): <see cref="Nodes"/> is then
    /// empty or partial, and a reader prints node counts as missing.
    /// </summary>
    public bool NodesKnown { get; init; }

    /// <summary>The attention items of one kind, in order.</summary>
    public IEnumerable<AttentionItem> AttentionOf(AttentionKind kind) => Attention.Where(a => a.Kind == kind);

    /// <summary>
    /// True when <paramref name="snapshot"/> holds both the model list and the model states; when false its counts say
    /// nothing about Ready and a reader prints them as missing.
    /// </summary>
    public static bool StatesKnown(LiveSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return snapshot.Models is not null && snapshot.Statuses is not null;
    }

    /// <summary>The counts of every model in <paramref name="snapshot"/>.</summary>
    public static ModelCounts CountModels(LiveSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return CountWithSpeech(snapshot, null);
    }

    /// <summary>The counts of the models placed on <paramref name="nodeId"/>.</summary>
    public static ModelCounts CountModelsOn(LiveSnapshot snapshot, string nodeId)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(nodeId);
        return CountWithSpeech(snapshot, nodeId);
    }

    private static ModelCounts CountWithSpeech(LiveSnapshot snapshot, string? nodeId)
    {
        bool Includes(ModelDefinition d) => nodeId is null || d.Placement?.NodeId == nodeId;
        return ModelCounts.Of((snapshot.Models ?? []).Where(Includes)
            .Select(d => snapshot.Statuses?.GetValueOrDefault(d.Id)?.State)
            .Concat(snapshot.Speech.Where(s => Includes(s.Definition)).Select(s => s.State)));
    }

    /// <summary>The counts of any set of models; one without an entry in <paramref name="statuses"/> is Unknown.</summary>
    public static ModelCounts CountModels(IEnumerable<ModelDefinition> models, IReadOnlyDictionary<string, ModelStatus>? statuses)
    {
        ArgumentNullException.ThrowIfNull(models);
        return ModelCounts.Of(models.Select(m => statuses?.GetValueOrDefault(m.Id)?.State));
    }

    /// <summary>The counts and the attention list from what was already read. Never calls a service.</summary>
    /// <param name="snapshot">Models and their states.</param>
    /// <param name="nodes">Every node row, pending ones included (revoked rows are ignored).</param>
    /// <param name="jobs">The jobs that need recovery (<see cref="JobRecoveryWatch"/>).</param>
    /// <param name="history">Recent samples, for the stalled and slow rule; null skips that rule.</param>
    public static FleetStatus Build(LiveSnapshot snapshot, IEnumerable<Nodes.NodeRow> nodes, IEnumerable<JobRecovery> jobs, IMetricsHistory? history)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(nodes);
        ArgumentNullException.ThrowIfNull(jobs);
        var attention = new List<AttentionItem>();
        foreach (var definition in snapshot.Models ?? [])
        {
            if (snapshot.Statuses?.GetValueOrDefault(definition.Id) is not { } status)
            {
                continue;
            }

            var progress = status.State == ModelState.Ready && history is not null
                ? ModelProgress.Assess(history.GetModel(definition.Id, ModelProgress.Window), snapshot.At)
                : null;
            if (status.State == ModelState.Failed || progress is not null)
            {
                attention.Add(new AttentionItem(AttentionKind.Model, definition.Id, definition.ServedName,
                    progress is null ? "Failed" : progress.Stalled ? "Stalled" : "Slow",
                    ObjectLinks.Model(definition.Id), progress?.Text ?? status.Error, definition.Placement?.NodeId)
                {
                    Since = progress is null ? status.Since : null,
                });
            }

            if (status.ImageChanged is { } changed)
            {
                attention.Add(new AttentionItem(AttentionKind.Image, definition.Id, definition.ServedName, changed.Message,
                    ObjectLinks.Model(definition.Id), ImageChangeWords.Detail(changed), definition.Placement?.NodeId)
                {
                    Cause = ImageChangeWords.Refusal,
                });
            }
        }

        var rows = nodes.Where(n => n.State != NodeState.Revoked).ToList();
        foreach (var node in rows.Where(n => n.State != NodeState.Online || n.Draining))
        {
            attention.Add(new AttentionItem(AttentionKind.Node, node.Id, node.Name, NodeReason(node), ObjectLinks.Node(node.Id),
                node.Reasons.Count > 0 ? ReasonsText(node.Reasons) : null, node.Id)
            {
                Cause = node.Reasons.Count > 0 ? string.Join(" ", node.Reasons.Select(r => AttentionWords.FirstSentence(ReasonsText([r])))) : null,
            });
        }

        foreach (var job in jobs)
        {
            attention.Add(new AttentionItem(AttentionKind.Job, job.Key, job.Name, "Needs recovery", ObjectLinks.Job(job.Key),
                BenchmarkJobResults.PlainReason(job.Note), job.NodeId));
        }

        return new FleetStatus
        {
            Models = CountModels(snapshot),
            ModelStatesKnown = StatesKnown(snapshot),
            Attention = [.. attention.OrderBy(AttentionWords.Harm)], // stable: within a rank, the order they were listed in
            Nodes = [.. rows.Where(n => n.State != NodeState.PendingApproval)],
            PendingNodes = [.. rows.Where(n => n.State == NodeState.PendingApproval)],
            NodesKnown = true,
        };
    }

    /// <summary>
    /// A node's reasons as one line of sentences ("No contact for more than 30 s (…). Last error: …."): each without the
    /// master's code word (XC-05) and ending in a full stop, so a reason that has one is not followed by "; ".
    /// </summary>
    public static string ReasonsText(IEnumerable<string> reasons)
    {
        ArgumentNullException.ThrowIfNull(reasons);
        return string.Join(" ", reasons.Select(reason =>
        {
            string text = NodeDetail.ReasonText(reason);
            return text.EndsWith('.') || text.EndsWith('!') || text.EndsWith('?') ? text : text + ".";
        }));
    }

    /// <summary>
    /// Reads the node rows (the registry and the status cache, which never call an agent) and the jobs that need
    /// recovery (<see cref="JobRecoveryWatch"/>, cached), then builds the status. Safe to call on every refresh. Never
    /// throws over a failed read: without the nodes the node part is empty and <see cref="NodesKnown"/> is false;
    /// without the jobs the job part is empty.
    /// </summary>
    public static async Task<FleetStatus> ReadAsync(IServiceProvider services, LiveSnapshot snapshot, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(snapshot);
        IReadOnlyList<Nodes.NodeRow> rows = [];
        bool nodesKnown = false;
        try
        {
            var cache = services.GetService<INodeStatusCache>();
            var registry = services.GetService<INodeRegistry>();
            var reading = await FleetNodes.ReadWithPendingAsync(cache, registry, snapshot.Models ?? [], ct);
            rows = reading.Rows;
            nodesKnown = (cache is not null || registry is not null) && reading.Error is null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            // The shell never fails over the node view; the Nodes page reports it.
        }

        IReadOnlyList<JobRecovery> jobs = [];
        try
        {
            if (services.GetService<JobRecoveryWatch>() is { } watch)
            {
                jobs = await watch.GetAsync(snapshot.Models);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            // The watch already answers empty on a failed read; this covers a composition that cannot build it.
        }

        return Build(snapshot, rows, jobs, services.GetService<IMetricsHistory>()) with { NodesKnown = nodesKnown };
    }

    /// <summary>
    /// A node's reason in plain words (<see cref="StateBadge.NodeLook"/>'s labels): "Degraded", "Offline",
    /// "Pending approval"; "Draining" for an Online node that is draining, "Degraded · Draining" for any other.
    /// </summary>
    private static string NodeReason(Nodes.NodeRow node)
    {
        string word = StateBadge.NodeLook(node.State).Label;
        return !node.Draining ? word : node.State == NodeState.Online ? "Draining" : $"{word} · Draining";
    }
}
