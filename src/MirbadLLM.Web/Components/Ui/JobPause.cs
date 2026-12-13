using MirbadLLM.Core;
using MirbadLLM.Orchestration.Multinode;

namespace MirbadLLM.Web.Components.Ui;

/// <summary>
/// What a benchmark or tuning job pauses (changes.md 4.2, review MB-03): the whole API, or one node, the models there
/// that answer 503 and the ones that keep serving, and the other nodes that keep serving. Read by the start dialog
/// (as the job will be decided) and by the running panel (from the job's open window). Names are served names (BT-05).
/// </summary>
public sealed record JobPause(bool Global, string? NodeId, IReadOnlyList<string> Paused, IReadOnlyList<string> KeepServing, IReadOnlyList<string> OtherNodes)
{
    /// <summary>The whole API pauses: the global window of a single-node fleet, or node-scoped pauses are off.</summary>
    public static JobPause Everything { get; } = new(true, null, [], [], []);

    /// <summary>"node-a is paused; node-b and node-c keep serving", or "The API is paused for every model".</summary>
    public string Headline => Global || NodeId is null
        ? "The API is paused for every model"
        : OtherNodes.Count == 0 ? $"{NodeId} is paused" : $"{NodeId} is paused; {And(OtherNodes)} {Verb(OtherNodes)} serving";

    /// <summary>Who gets 503 and who does not, in one or two sentences.</summary>
    public string Clients => Global || NodeId is null
        ? "Clients of every model get 503 with a Retry-After until it ends; the admin UI keeps working."
        : $"Clients of {And(Paused)} get 503 with a Retry-After until it ends. " + (KeepServing.Count == 0
            ? $"No model on {NodeId} is set to keep serving during jobs."
            : $"{And(KeepServing)} {Verb(KeepServing)} serving: set to keep serving during jobs.");

    /// <summary>What else keeps working, for the start dialog: "node-b and node-c keep serving; the admin UI keeps working."</summary>
    public string Rest => Global || NodeId is null
        ? ""
        : OtherNodes.Count == 0 ? "The admin UI keeps working." : $"{And(OtherNodes)} {Verb(OtherNodes)} serving; the admin UI keeps working.";

    /// <summary>The short form under a start form: "Pauses node-a while it runs (503)."</summary>
    public string Footnote => Global || NodeId is null ? "Pauses the API for every model while it runs (503)." : $"Pauses {NodeId} while it runs (503).";

    /// <summary>"A", "A and B", "A, B and C".</summary>
    public static string And(IReadOnlyList<string> names) => UiFormat.JoinNames(names, "and");

    private static string Verb(IReadOnlyList<string> names) => names.Count == 1 ? "keeps" : "keep";

    /// <summary>
    /// The pause of the job <paramref name="jobId"/> on <paramref name="modelId"/>: its open window when there is one, else
    /// the window a job starting now would open (node-scoped when <see cref="NodeScopedMaintenancePolicy"/> is on and the
    /// model is placed, as <c>StartJobDialog</c> decided before). Missing services read as the whole API.
    /// </summary>
    public static async Task<JobPause> ReadAsync(IServiceProvider services, string modelId, string? jobId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(modelId);
        if (services.GetService<IModelRegistry>() is not { } registry)
        {
            return Everything;
        }

        var models = await registry.ListAsync(ct).ConfigureAwait(false);
        var window = jobId is null ? null : services.GetService<IMaintenanceMode>()?.Active.FirstOrDefault(w => string.Equals(w.JobId, jobId, StringComparison.Ordinal));
        if (window is null)
        {
            string? node = models.FirstOrDefault(m => string.Equals(m.Id, modelId, StringComparison.Ordinal))?.Placement?.NodeId;
            bool scoped = node is not null && services.GetService<NodeScopedMaintenancePolicy>() is { } policy && await policy.IsOnAsync(ct).ConfigureAwait(false);
            window = new MaintenanceState(jobId ?? "", MaintenanceJobKinds.Benchmark, modelId, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, scoped ? node : null);
        }

        return Of(window, models);
    }

    /// <summary>The pause of <paramref name="window"/> over <paramref name="models"/>.</summary>
    public static JobPause Of(MaintenanceState window, IReadOnlyList<ModelDefinition> models)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(models);
        if (window.IsGlobal)
        {
            return Everything;
        }

        var here = models.Where(m => string.Equals(m.Placement?.NodeId, window.NodeId, StringComparison.Ordinal)).ToList();
        var paused = here.Where(m => MaintenanceScope.Pauses(window, m.Id, m.Placement?.NodeId, m.KeepServingDuringJobs)).Select(m => m.ServedName).ToList();
        if (paused.Count == 0 && models.FirstOrDefault(m => string.Equals(m.Id, window.ModelId, StringComparison.Ordinal)) is { } measured)
        {
            paused.Add(measured.ServedName);
        }

        return new(false, window.NodeId,
            [.. paused.Order(StringComparer.Ordinal)],
            [.. here.Where(m => !MaintenanceScope.Pauses(window, m.Id, m.Placement?.NodeId, m.KeepServingDuringJobs)).Select(m => m.ServedName).Order(StringComparer.Ordinal)],
            [.. models.Select(m => m.Placement?.NodeId).OfType<string>().Where(n => !string.Equals(n, window.NodeId, StringComparison.Ordinal)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)]);
    }
}
