using System.Globalization;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.Web.Components.Layout;

/// <summary>A count drawn on a goal of the top bar or on a page of the second bar. A count of zero is never built.</summary>
/// <param name="Value">The number, above zero.</param>
/// <param name="Tone">Failed (red), Busy (amber) or Idle (plain).</param>
/// <param name="Meaning">What the number counts, in words: "1 model failed", "2 nodes need you".</param>
public sealed record NavCount(int Value, Tone Tone, string Meaning)
{
    /// <summary>The classes of the count: <c>c-count</c> with <c>c-bad</c> or <c>c-warn</c>.</summary>
    public string Class => Tone switch
    {
        Tone.Failed => "c-count c-bad",
        Tone.Busy => "c-count c-warn",
        _ => "c-count",
    };

    /// <summary>The count, or null for zero and for a number that was not read.</summary>
    public static NavCount? Of(int? value, Tone tone, string one, string many) =>
        value is > 0 ? new NavCount(value.Value, tone, value == 1 ? $"1 {one}" : string.Create(CultureInfo.InvariantCulture, $"{value} {many}")) : null;
}

/// <summary>A status chip of the top bar: a link that says what it means (redesign changes.md shell item 5).</summary>
/// <param name="Key">"login", "v1" or "paused"; the chip's test id is built from it.</param>
/// <param name="Text">The words on the chip.</param>
/// <param name="Href">Where it leads.</param>
/// <param name="Tone">Failed or Busy.</param>
/// <param name="Icon">The icon's name.</param>
/// <param name="Title">What to do, as a sentence (the page it opens says the same).</param>
public sealed record ShellChip(string Key, string Text, string Href, Tone Tone, string Icon, string Title);

/// <summary>
/// What the shell prints from one reading (redesign changes.md 0.6 and shell items 4, 5 and 11): the counts on the
/// goals and on the pages of the second bar, the two readouts, the fleet's generation and the status chips. The model
/// and node counts are <see cref="FleetStatus"/>'s; nothing here counts a state itself.
/// <para>One reading serves every part of the shell in a browser tab: the top bar and the second bar ask with the same
/// <see cref="LiveSnapshot"/> and get the same result.</para>
/// </summary>
public sealed record ShellStatus
{
    /// <summary>Nothing read yet.</summary>
    public static readonly ShellStatus Empty = new();

    // One reading per snapshot: the snapshot is published to every subscriber of a tab, so the parts of the shell
    // share it. The entry goes when the snapshot does.
    private static readonly ConditionalWeakTable<LiveSnapshot, Task<ShellStatus>> Readings = new();

    /// <summary>The model counts, the node rows and the attention list.</summary>
    public FleetStatus Fleet { get; init; } = FleetStatus.Empty;

    /// <summary>The registered models, for the name of the model a page is about.</summary>
    public IReadOnlyList<ModelDefinition> Models { get; init; } = [];

    /// <summary>
    /// Jobs that run now, as the Evidence Board shows them: the scenario jobs with a live runner
    /// (<see cref="ModelJobService.ScenarioPlansRunning"/>), one however many nodes it works on. A benchmark or a tuning
    /// run started on a model's own page is not one of them: it is not on the board, and the paused chip leads to it.
    /// Held in memory by the master; no agent is asked. Null when the job service is not composed.
    /// </summary>
    public int? RunningJobs { get; init; }

    /// <summary>API keys that are not revoked; null when the key store was not read.</summary>
    public int? ActiveKeys { get; init; }

    /// <summary>
    /// True while <c>/v1</c> answers without a key: none is required, none is configured and no inference key ever
    /// existed. Read again on every refresh, so it turns false when the first key is created (review SH-10, D-15).
    /// </summary>
    public bool V1Open { get; init; }

    /// <summary>True when no admin password is set, so the console asks for no sign-in.</summary>
    public bool LoginOff { get; init; }

    /// <summary>Every open maintenance window, oldest first.</summary>
    public IReadOnlyList<MaintenanceState> Windows { get; init; } = [];

    /// <summary>The fleet's generation in tok/s: the latest reading of every Ready model that generates text; null with none.</summary>
    public double? Generation { get; init; }

    /// <summary>When the reading was taken.</summary>
    public DateTimeOffset At { get; init; }

    /// <summary>Nodes that serve (Online or Degraded) among <see cref="FleetStatus.Nodes"/>.</summary>
    public int NodesServing => Fleet.Nodes.Count(n => n.IsServing);

    /// <summary>"3 / 6", or a dash when the model states were not read.</summary>
    public string ReadyText => Fleet.ModelStatesKnown
        ? string.Create(CultureInfo.InvariantCulture, $"{Fleet.Models.Ready} / {Fleet.Models.Total}")
        : UiFormat.Missing;

    /// <summary>"3 / 4": the nodes that serve of the fleet's nodes, or a dash when the nodes were not read.</summary>
    public string NodesText => Fleet.NodesKnown
        ? string.Create(CultureInfo.InvariantCulture, $"{NodesServing} / {Fleet.Nodes.Count}")
        : UiFormat.Missing;

    /// <summary>The Nodes readout in words, with the nodes that wait for approval named apart (they are not in the total).</summary>
    public string NodesTitle
    {
        get
        {
            if (!Fleet.NodesKnown)
            {
                return "The node list was not read";
            }

            string text = string.Create(CultureInfo.InvariantCulture, $"{NodesServing} of {Fleet.Nodes.Count} {(Fleet.Nodes.Count == 1 ? "node" : "nodes")} online");
            int pending = Fleet.PendingNodes.Count;
            return pending == 0 ? text : string.Create(CultureInfo.InvariantCulture, $"{text} · {pending} {(pending == 1 ? "waits" : "wait")} for approval");
        }
    }

    /// <summary>The Ready readout in words.</summary>
    public string ReadyTitle => Fleet.ModelStatesKnown
        ? string.Create(CultureInfo.InvariantCulture, $"{Fleet.Models.Ready} of {Fleet.Models.Total} {(Fleet.Models.Total == 1 ? "model" : "models")} Ready")
        : "The model states were not read";

    /// <summary>
    /// The count on a goal of the top bar: Serve, the failed models; Evaluate, the jobs that run and the jobs that
    /// need recovery; Operate, the nodes on the attention list. Null for a goal without a count and for a count of zero.
    /// </summary>
    public NavCount? CountOf(NavGoal goal)
    {
        ArgumentNullException.ThrowIfNull(goal);
        return goal.Key switch
        {
            "serve" => NavCount.Of(Fleet.ModelStatesKnown ? Fleet.Models.Failed : null, Tone.Failed, "model failed", "models failed"),
            "evaluate" => EvaluateCount(),
            "operate" => NavCount.Of(Fleet.AttentionOf(AttentionKind.Node).Count(), Tone.Busy, "node needs you", "nodes need you"),
            _ => null,
        };
    }

    /// <summary>
    /// Evaluate's count (owner's decision, 12 Dec 2026): the jobs that run plus the jobs on the attention list, so the
    /// goals add up to what Activity says. A job that needs recovery has no live runner, so none is counted twice.
    /// </summary>
    private NavCount? EvaluateCount()
    {
        int recovery = Fleet.AttentionOf(AttentionKind.Job).Count();
        if (recovery == 0)
        {
            return NavCount.Of(RunningJobs, Tone.Busy, "job running", "jobs running");
        }

        if (RunningJobs is not > 0)
        {
            return NavCount.Of(recovery, Tone.Busy, "job needs recovery", "jobs need recovery");
        }

        string running = RunningJobs == 1 ? "1 job running" : string.Create(CultureInfo.InvariantCulture, $"{RunningJobs} jobs running");
        string needs = recovery == 1 ? "1 needs recovery" : string.Create(CultureInfo.InvariantCulture, $"{recovery} need recovery");
        return new NavCount(RunningJobs.Value + recovery, Tone.Busy, $"{running}, {needs}");
    }

    /// <summary>
    /// The count on a page of the second bar: Models, Evidence Board and Nodes carry their goal's count, and API keys
    /// the number of active keys.
    /// </summary>
    public NavCount? CountOf(NavGoal goal, NavItem item)
    {
        ArgumentNullException.ThrowIfNull(goal);
        ArgumentNullException.ThrowIfNull(item);
        return (goal.Key, item.Key) switch
        {
            ("serve", "models") or ("evaluate", "evidence") or ("operate", "nodes") => CountOf(goal),
            ("access", "keys") => NavCount.Of(ActiveKeys, Tone.Idle, "active API key", "active API keys"),
            _ => null,
        };
    }

    /// <summary>The name of a link: its label, then what its count means ("Serve, 1 model failed").</summary>
    public static string LinkName(string label, NavCount? count) => count is null ? label : $"{label}, {count.Meaning}";

    /// <summary>
    /// The status chips, in the order they are drawn: admin login off, /v1 open, paused. A node that is offline or
    /// degraded has no chip: it is in the Operate count and in Activity.
    /// </summary>
    public IReadOnlyList<ShellChip> Chips(DateTimeOffset now)
    {
        var chips = new List<ShellChip>(3);
        if (LoginOff)
        {
            chips.Add(new("login", "Admin login is off", NavMap.Account.Href, Tone.Failed, "lock",
                "No admin password is set, so anyone who reaches this console can use it. Admin profile says what to set."));
        }

        if (V1Open)
        {
            chips.Add(new("v1", "/v1 open: no API key", "access/keys", Tone.Busy, "key",
                "No inference API key exists and none is required, so anyone who reaches this host can call /v1. Create a key to require one."));
        }

        if (Paused(Windows, now) is { } paused)
        {
            chips.Add(paused);
        }

        return chips;
    }

    /// <summary>
    /// The paused chip (review SH-06, SH-11, D-14): "API paused · 18 min" while a window pauses every model (a restore
    /// included, without the time), "node-a paused · 18 min" for one node, "2 nodes paused" for several. It leads where
    /// <see cref="ObjectLinks.Paused"/> says for the window it names (with several nodes, the oldest window); its title
    /// lists every open window. Null when nothing is paused.
    /// </summary>
    public static ShellChip? Paused(IReadOnlyList<MaintenanceState> windows, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(windows);
        if (windows.Count == 0)
        {
            return null;
        }

        string title = string.Join("; ", windows.Select(w => w.Describe(now)));
        var global = windows.FirstOrDefault(w => w.IsGlobal);
        if (global is not null)
        {
            return new("paused", Timed("API paused", global, now), ObjectLinks.Paused(global), Tone.Busy, "pause", title);
        }

        var nodes = windows.Select(w => w.NodeId!).Distinct(StringComparer.Ordinal).ToList();
        var first = windows[0];
        string text = nodes.Count == 1
            ? Timed($"{nodes[0]} paused", windows.MaxBy(w => w.EstimatedEnd)!, now)
            : string.Create(CultureInfo.InvariantCulture, $"{nodes.Count} nodes paused");
        return new("paused", text, ObjectLinks.Paused(first), Tone.Busy, "pause", title);
    }

    /// <summary>
    /// The chip's words with the time left. A restore and a job's serving restoration end when their work is done:
    /// their end is a rolling estimate, so no time is printed for them (the banner prints none either).
    /// </summary>
    private static string Timed(string words, MaintenanceState window, DateTimeOffset now) =>
        window.JobKind == MaintenanceJobKinds.Restore || window.JobId.StartsWith(ModelJobService.ScenarioRecoveryWindowPrefix, StringComparison.Ordinal)
            ? words
            : $"{words} · {Left(window, now)}";

    /// <summary>"18 min", "1 h 05 min", "under a minute": the time a window has left.</summary>
    private static string Left(MaintenanceState window, DateTimeOffset now)
    {
        var left = window.EstimatedEnd - now;
        if (left < TimeSpan.FromMinutes(1))
        {
            return "under a minute";
        }

        int minutes = (int)Math.Ceiling(left.TotalMinutes);
        return minutes < 60
            ? string.Create(CultureInfo.InvariantCulture, $"{minutes} min")
            : string.Create(CultureInfo.InvariantCulture, $"{minutes / 60} h {minutes % 60:00} min");
    }

    /// <summary>The served name of a model, or the id when the model is not registered.</summary>
    public string ModelName(string id) => Models.FirstOrDefault(m => string.Equals(m.Id, id, StringComparison.Ordinal))?.ServedName ?? id;

    /// <summary>The name of a node (a node waiting for approval included), or the id when the node is not known.</summary>
    public string NodeName(string id) =>
        Fleet.Nodes.Concat(Fleet.PendingNodes).FirstOrDefault(n => string.Equals(n.Id, id, StringComparison.Ordinal))?.Name ?? id;

    /// <summary>
    /// The shell's reading of <paramref name="snapshot"/>. The top bar and the second bar of one tab ask with the same
    /// snapshot and share one reading. Never throws over a failed read: the part that could not be read is missing.
    /// </summary>
    public static Task<ShellStatus> ReadAsync(IServiceProvider services, LiveSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(snapshot);
        return Readings.GetValue(snapshot, s => BuildAsync(services, s));
    }

    private static async Task<ShellStatus> BuildAsync(IServiceProvider services, LiveSnapshot snapshot)
    {
        var fleet = await FleetStatus.ReadAsync(services, snapshot).ConfigureAwait(false);

        int? running = null;
        if (services.GetService<ModelJobService>() is { } jobs)
        {
            running = jobs.ScenarioPlansRunning;
        }

        var auth = services.GetService<IOptions<AuthOptions>>()?.Value;
        int? activeKeys = null;
        bool v1Open = false;
        if (services.GetService<IApiKeyStore>() is { } keys)
        {
            try
            {
                activeKeys = (await keys.ListAsync().ConfigureAwait(false)).Count(k => k.IsActive);
                bool legacyKey = !string.IsNullOrEmpty(services.GetService<IOptions<MirbadLLMOptions>>()?.Value.ApiKey);
                v1Open = auth is { RequireApiKey: false } && !legacyKey && !await keys.HasAnyKeyAsync(ApiKeyScope.Inference).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
            {
                // The shell never fails over the key file; the API keys page reports it. No count, and no claim about /v1.
                activeKeys = null;
                v1Open = false;
            }
        }

        return new ShellStatus
        {
            Fleet = fleet,
            Models = snapshot.Models ?? [],
            RunningJobs = running,
            ActiveKeys = activeKeys,
            V1Open = v1Open,
            LoginOff = auth is not null && string.IsNullOrEmpty(auth.AdminPassword),
            Windows = snapshot.Windows,
            Generation = GenerationOf(snapshot),
            At = snapshot.At,
        };
    }

    private static double? GenerationOf(LiveSnapshot snapshot)
    {
        var rates = (snapshot.Models ?? [])
            .Where(m => PoolingDetection.Detect(m) == PoolingMode.None && snapshot.Statuses?.GetValueOrDefault(m.Id)?.State == ModelState.Ready)
            .Select(m => snapshot.LatestKpis.GetValueOrDefault(m.Id)?.Load.GenerationTokensPerSecond)
            .Where(v => v is { } value && double.IsFinite(value))
            .ToList();
        return rates.Count > 0 ? rates.Sum() : null;
    }
}
