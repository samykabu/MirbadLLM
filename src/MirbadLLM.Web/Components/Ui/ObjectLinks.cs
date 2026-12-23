using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;

namespace MirbadLLM.Web.Components.Ui;

/// <summary>
/// The address of each kind of object, in one place (redesign changes.md 0.2, review XC-02): a model name opens the
/// model's Overview, a node name opens the node, a job opens its Evidence Board, a run opens its saved runs. Every
/// component builds its links here, so a destination changes in one place.
/// <para>Addresses are relative (no leading slash): the pages are served under <c>&lt;base href="/"&gt;</c>. Ids are
/// escaped with <see cref="Uri.EscapeDataString(string)"/>.</para>
/// </summary>
public static class ObjectLinks
{
    /// <summary>The Restore page of Operate, where a running restore shows (<c>backup?tab=restore</c> still leads there).</summary>
    public const string Restore = "restore";

    /// <summary>The Restore page with a backup file of the controller's backup folder chosen in step 1 (changes.md 7.1, 7.12).</summary>
    public static string RestoreFile(string fileName) => $"{Restore}?file={Escape(fileName)}";

    /// <summary>
    /// The Add node page. Not under <c>nodes/</c>: any id matching the node id pattern ("add", "new") is a node's page.
    /// </summary>
    public const string AddNode = "add-node";

    /// <summary>A model: its Overview. This is where a model's name leads from every page.</summary>
    public static string Model(string id) => $"models/{Escape(id)}/overview";

    /// <summary>The Placement card of a model's Overview, where Move and Unplace are. Shown only on a fleet of several nodes.</summary>
    public static string ModelPlacement(string id) => Model(id) + "#placement";

    /// <summary>A model's Settings (the editor).</summary>
    public static string ModelSettings(string id) => $"models/{Escape(id)}";

    /// <summary>A model's Logs.</summary>
    public static string ModelLogs(string id) => $"models/{Escape(id)}/logs";

    /// <summary>A model's Benchmark page.</summary>
    public static string ModelBenchmark(string id) => $"models/{Escape(id)}/benchmark";

    /// <summary>A model's Tune page.</summary>
    public static string ModelTune(string id) => $"models/{Escape(id)}/tune";

    /// <summary>One tuning run of a model: its Tune page with that run in Result.</summary>
    public static string TuningRun(string modelId, string runId) => $"{ModelTune(modelId)}?run={Escape(runId)}";

    /// <summary>The page that shows a benchmark or tuning job running on a model: Tune for tuning, else Benchmark.</summary>
    public static string ModelJob(string id, bool tuning) => tuning ? ModelTune(id) : ModelBenchmark(id);

    /// <summary>A node.</summary>
    public static string Node(string id) => $"nodes/{Escape(id)}";

    /// <summary>A tab of a node's page (<c>?tab=</c>: overview, gpus, services, operations, settings).</summary>
    public static string NodeTab(string id, string tab) => $"{Node(id)}?tab={Escape(tab)}";

    /// <summary>Add model with the node already chosen (changes.md new 14, review MO-16): the wizard reads <c>?node=</c>.</summary>
    public static string AddModelOn(string nodeId) => $"models/new?node={Escape(nodeId)}";

    /// <summary>The Services page opened on a node (it reads <c>?node=</c>): where other GPU work on that node is stopped.</summary>
    public static string NodeServices(string nodeId) => $"services?node={Escape(nodeId)}";

    /// <summary>The Services page on a node's Discovered list, where a service is added to Managed (a node's tab links here).</summary>
    public static string NodeDiscovered(string nodeId) => $"{NodeServices(nodeId)}&tab=discovered";

    /// <summary>A job: its Evidence Board. <paramref name="key"/> is the job's key there (the job id in "N" format).</summary>
    public static string Job(string key) => $"jobs?job={Escape(key)}";

    /// <summary>A job: its Evidence Board.</summary>
    public static string Job(Guid id) => Job(id.ToString("N"));

    /// <summary>A job's recovery section on its Evidence Board (changes.md 4.15): the job's address with <c>#recover</c>.</summary>
    public static string JobRecover(Guid id) => Job(id) + "#recover";

    /// <summary>Every job, finished ones included: the "All jobs" tab of the Evidence Board (changes.md 4.16).</summary>
    public const string AllJobs = "jobs#all";

    /// <summary>All jobs with one model in them (owner decision of phase 4, NAV-01, NAV-04): the "All jobs" tab filtered by that model.</summary>
    public static string AllJobsOf(string modelId) => $"jobs?model={Escape(modelId)}#all";

    /// <summary>The Evaluate Summary (changes.md 4.28).</summary>
    public const string EvaluateSummary = "evaluate";

    /// <summary>The Results library: every saved run, or only those of one model (owner decision of phase 4, NAV-01).</summary>
    public static string ResultsLibrary(string? modelId = null) => modelId is null ? "benchmarks" : $"benchmarks?model={Escape(modelId)}";

    /// <summary>Reviews opened on one trial (changes.md 5.17): the run (a scenario execution), the window and the trial.</summary>
    public static string Review(Guid runId, int window, int repetition) =>
        FormattableString.Invariant($"scenario-reviews?run={runId}&window={window}&repetition={repetition}");

    /// <summary>The saved runs of one model.</summary>
    public static string SavedRuns(string modelId) => $"benchmark-history/{Escape(modelId)}";

    /// <summary>A saved benchmark or tuning run: the saved runs of its model with that run selected (changes.md 5.30, NAV-05).</summary>
    public static string Run(string modelId, string runId) => $"{SavedRuns(modelId)}?run={Escape(runId)}";

    /// <summary>
    /// Where the "paused" notice of a maintenance window leads: the Restore tab for a restore (it has no model), the
    /// job's Evidence Board for a scenario job waiting on its serving restoration, else the model's Tune or Benchmark
    /// page, which shows the running job.
    /// </summary>
    public static string Paused(MaintenanceState window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (string.Equals(window.JobKind, MaintenanceJobKinds.Restore, StringComparison.Ordinal))
        {
            return Restore;
        }

        if (window.JobId.StartsWith(ModelJobService.ScenarioRecoveryWindowPrefix, StringComparison.Ordinal))
        {
            return Job(window.JobId[ModelJobService.ScenarioRecoveryWindowPrefix.Length..]);
        }

        return ModelJob(window.ModelId, string.Equals(window.JobKind, MaintenanceJobKinds.Tuning, StringComparison.Ordinal));
    }

    private static string Escape(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return Uri.EscapeDataString(id);
    }
}
