using MirbadLLM.Core;

namespace MirbadLLM.Orchestration.Benchmarking;

public sealed partial class ModelJobService
{
    public async Task ExecuteScenariosAsync(ScenarioRevision scenario, IReadOnlyList<string> models, IReadOnlyList<int> windows,
        int repetitions, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(models);
        ArgumentNullException.ThrowIfNull(windows);
        if (models.Count is < 1 or > 8 || windows.Count is < 1 or > 8 || windows.Any(n => n is < 256 or > 2097152) || repetitions is < 1 or > 10)
            throw new ArgumentException("Choose 1–8 models, 1–8 windows between 256 and 2097152 tokens, and 1–10 repetitions.");
        foreach (var id in models.Distinct(StringComparer.Ordinal))
        {
            ct.ThrowIfCancellationRequested();
            var model = await registry.GetAsync(id, ct).ConfigureAwait(false) ?? throw new InvalidOperationException("Model no longer registered.");
            if (model.Runtime is not (RuntimeKind.Vllm or RuntimeKind.LlamaCpp) || PoolingDetection.Detect(model) != PoolingMode.None)
                throw new InvalidOperationException($"{model.ServedName} does not support chat context sweeps.");
            var node = NodeOf(model);
            ThrowIfBusy(node, JobKind.Benchmark, id);
            var job = await BeginAsync(JobKind.Benchmark, model, node, jobOptions.DefaultBenchmarkDuration, null, ct).ConfigureAwait(false);
            var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var cancel = ct.Register(() => CancelJob(job.JobId));
            StartRunner(job, async () =>
            {
                try
                {
                    await RunScenarioWindowsAsync(job, model, scenario, windows, repetitions).ConfigureAwait(false);
                    done.TrySetResult();
                }
                catch (Exception ex)
                {
                    done.TrySetException(ex);
                    throw;
                }
            });
            await done.Task.ConfigureAwait(false);
        }
    }

    private async Task RunScenarioWindowsAsync(JobState job, ModelDefinition model, ScenarioRevision scenario, IReadOnlyList<int> windows, int repetitions)
    {
        var ct = job.Cts.Token;
        var trials = new List<ScenarioTrial>();
        var run = new ScenarioExecution(Guid.NewGuid(), scenario, model, job.StartedAt, trials, "Running");
        bool touched = false;
        try
        {
            await store.SaveExecutionAsync(run).ConfigureAwait(false);
            var initial = await runtime.GetStatusAsync(model.Id, ct).ConfigureAwait(false);
            if (initial.State != ModelState.Ready) throw new InvalidOperationException("Start the model before running a scenario.");
            var runningHash = await launcher.GetLaunchedConfigHashAsync(model.Id, ct).ConfigureAwait(false);
            if (!string.Equals(runningHash, await launcher.ComputeConfigHashAsync(model, ct).ConfigureAwait(false), StringComparison.Ordinal))
                throw new InvalidOperationException("The running configuration differs from the saved model. Reconcile it before a context sweep.");
            await QuietTheBoxAsync(job, ct).ConfigureAwait(false);
            foreach (int window in windows.Distinct())
            {
                var settings = model.Runtime == RuntimeKind.LlamaCpp
                    ? model with { LlamaCpp = model.LlamaCpp! with { ContextSize = window } }
                    : model with { MaxModelLen = window };
                var ready = initial;
                if (settings != model || touched)
                {
                    touched = true;
                    Update(job, j => j.Phase = $"Starting context {window}");
                    var launchedAt = _time.GetUtcNow();
                    var (failure, cleanup) = await LaunchCandidateAsync(job, settings, ct).ConfigureAwait(false);
                    if (failure is null) (ready, failure) = await WaitForReadyAsync(model.Id, launchedAt, ct).ConfigureAwait(false);
                    if (ready is null || failure is not null)
                    {
                        trials.Add(new ScenarioTrial(window, 0, null, failure ?? "Context unavailable"));
                        await store.SaveExecutionAsync(run).ConfigureAwait(false);
                        if (cleanup || ready is null) await CleanupCandidateAsync(job, ct).ConfigureAwait(false);
                        continue;
                    }
                }
                var target = await TargetAsync(job, settings, ready, ct).ConfigureAwait(false);
                run = run with { Provenance = ProvenanceOf(job) };
                for (int i = 1; i <= repetitions; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    Update(job, j => j.Phase = $"{scenario.Title} · {window} tokens · {i}/{repetitions}");
                    try
                    {
                        var sample = await suite.MeasurePromptAsync(target, scenario.Prompt, ct).ConfigureAwait(false);
                        trials.Add(new(window, i, sample, null));
                    }
                    catch (Exception ex) when (!ct.IsCancellationRequested)
                    {
                        trials.Add(new(window, i, null, ex.Message));
                    }
                    await store.SaveExecutionAsync(run).ConfigureAwait(false);
                }
            }
            run = run with { Status = trials.All(t => t.Error is null) ? "Completed" : "Partial" };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { run = run with { Status = "Cancelled" }; }
        catch (Exception ex) { run = run with { Status = "Failed", Note = ex.Message }; }
        finally
        {
            if (touched)
            {
                var note = await RestoreAsync(model.Id, model, wasRunning: true).ConfigureAwait(false);
                if (note is not null) run = run with { Note = string.Join(" ", new[] { run.Note, note }.Where(n => n is not null)) };
            }
            run = run with { FinishedAt = _time.GetUtcNow() };
            await store.SaveExecutionAsync(run).ConfigureAwait(false);
            await FinishAsync(job, new JobOutcome(job.JobId, job.Kind, model.Id, run.Id.ToString("N"), run.Status, run.FinishedAt.Value, run.Note)).ConfigureAwait(false);
        }
        ct.ThrowIfCancellationRequested();
    }
}
