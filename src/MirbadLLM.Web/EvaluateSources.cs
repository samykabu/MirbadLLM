using MirbadLLM.Orchestration.Benchmarking;

namespace MirbadLLM.Web;

/// <summary>
/// What the Evaluate Summary reads from the saved records (redesign changes.md 4.28): the job records, the executions of
/// the jobs that run now, and each model's benchmark and tuning runs. Every read goes to <see cref="BenchmarkStore"/>;
/// nothing new is stored. A test registers a subclass to make a read fail.
/// </summary>
public class EvaluateSources(BenchmarkStore store)
{
    /// <summary>Every saved job, newest first (the files under <c>scenario-jobs</c>; small, no trials).</summary>
    public virtual Task<IReadOnlyList<ScenarioJob>> JobsAsync(CancellationToken ct = default) => store.ScenarioJobsAsync(ct);

    /// <summary>Every saved execution with its trials. The Summary asks only while a job runs, for that job's progress.</summary>
    public virtual Task<IReadOnlyList<ScenarioExecution>> ExecutionsAsync(CancellationToken ct = default) => store.ScenarioExecutionsAsync(ct);

    /// <summary>A model's benchmark runs, newest first.</summary>
    public virtual Task<IReadOnlyList<BenchmarkRun>> BenchmarksAsync(string modelId, CancellationToken ct = default) => store.ListBenchmarksAsync(modelId, ct);

    /// <summary>A model's tuning runs, newest first.</summary>
    public virtual Task<IReadOnlyList<TuningRun>> TuningAsync(string modelId, CancellationToken ct = default) => store.ListTuningAsync(modelId, ct);
}
