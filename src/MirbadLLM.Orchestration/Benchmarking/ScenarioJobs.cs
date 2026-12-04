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
            if (!ScenarioInputs.Supports(model) || (scenario.Inputs?.Any(ScenarioInputs.RequiresVision) == true && !ModelCapabilities.Vision(model)))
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
            var inputs = new List<PreparedInput>();
            foreach (var input in scenario.Inputs ?? [])
            {
                var data = await store.ReadInputAsync(input, ct).ConfigureAwait(false);
                inputs.Add(new PreparedInput($"{input.Name} ({input.Mode} {input.Selection})\n{data.Prepared.Text}",data.Prepared.ImageUrl));
            }
            await QuietTheBoxAsync(job, ct).ConfigureAwait(false);
            foreach (int window in windows.Distinct())
            {
                var settings = model.Runtime == RuntimeKind.LlamaCpp
                    ? model with { LlamaCpp = model.LlamaCpp! with { ContextSize = window } }
                    : model with { MaxModelLen = window };
                var ready = initial;
                if (settings != model || touched)
                {
                    if (!touched)
                    {
                        run = run with { RestorePending = true };
                        await store.SaveExecutionAsync(run).ConfigureAwait(false);
                    }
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
                for (int i = 1; i <= repetitions; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    Update(job, j => j.Phase = $"{scenario.Title} · {window} tokens · {i}/{repetitions}");
                    try
                    {
                        var sample = inputs.Count == 0 ? await suite.MeasurePromptAsync(target, scenario.Prompt, ct).ConfigureAwait(false)
                            : await suite.MeasureInputsAsync(target, scenario.Prompt, inputs, ct).ConfigureAwait(false);
                        trials.Add(new(window, i, sample, null, target.MeasuredProvenance, ScenarioInputs.Check(scenario.Expected,sample.Output)));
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
                try
                {
                    var note = await RestoreAsync(model.Id, model, wasRunning: true).ConfigureAwait(false);
                    bool restored = await BaselineIsRunningAsync(model, CancellationToken.None).ConfigureAwait(false);
                    run = run with { Status = restored ? run.Status : "Restore required", RestorePending = !restored,
                        Note = string.Join(" ", new[] { run.Note, note }.Where(n => n is not null)) };
                }
                catch (Exception ex)
                {
                    run = run with { Status = "Restore required", Note = ex.Message, RestorePending = true };
                }
            }
            run = run with { FinishedAt = _time.GetUtcNow() };
            try { await store.SaveExecutionAsync(run).ConfigureAwait(false); }
            finally { await FinishAsync(job, new JobOutcome(job.JobId, job.Kind, model.Id, run.Id.ToString("N"), run.Status, run.FinishedAt.Value, run.Note)).ConfigureAwait(false); }
        }
        ct.ThrowIfCancellationRequested();
        if (run.RestorePending) throw new InvalidOperationException("Restore the model before continuing the scenario sweep.");
    }

    private async Task RecoverScenarioSweepsAsync(string? node, CancellationToken ct)
    {
        foreach (var run in await store.ScenarioExecutionsAsync(ct).ConfigureAwait(false))
        {
            if (!run.RestorePending || (node is not null && node != NodeOf(run.Model)) || IsUnderTest(run.Model.Id)) continue;
            try { await RecoverScenarioAsync(run, ct).ConfigureAwait(false); }
            catch (Exception ex) when (!ct.IsCancellationRequested) { JobLog.RecoveryFailed(logger, ex); }
        }
    }

    private async Task RecoverScenarioAsync(ScenarioExecution run, CancellationToken ct)
    {
        var saved = await registry.GetAsync(run.Model.Id, ct).ConfigureAwait(false);
        if (saved is null || NodeOf(saved) != NodeOf(run.Model) ||
            await launcher.ComputeConfigHashAsync(saved, ct).ConfigureAwait(false) != await launcher.ComputeConfigHashAsync(run.Model, ct).ConfigureAwait(false))
        {
            await store.SaveExecutionAsync(run with { Status = "Interrupted", FinishedAt = _time.GetUtcNow(), RestorePending = false,
                Note = "Deployment changed since the interrupted sweep. Review its current configuration." }).ConfigureAwait(false);
            return;
        }
        if (!await BaselineIsRunningAsync(saved, ct).ConfigureAwait(false))
        {
            var start = _time.GetUtcNow();
            await launcher.LaunchAsync(saved, new LaunchOptions(Force: true), ct).ConfigureAwait(false);
            await WaitForReadyAsync(saved.Id, start, ct).ConfigureAwait(false);
        }
        bool restored = await BaselineIsRunningAsync(saved, ct).ConfigureAwait(false);
        await store.SaveExecutionAsync(run with { Status = restored ? "Interrupted" : "Restore required", FinishedAt = _time.GetUtcNow(),
            RestorePending = !restored, Note = restored ? "Original settings restored after interruption." : "Check the deployment on the Dashboard." }).ConfigureAwait(false);
    }
}
