using MirbadLLM.Core;

namespace MirbadLLM.Orchestration.Benchmarking;

/// <summary>A context window a job skips for one deployment.</summary>
/// <param name="Window">The window, in tokens.</param>
/// <param name="Scenario">The scenario's title; null for the technical baseline.</param>
/// <param name="OverContext">True when the window is over the deployment's advertised context; false when the scenario leaves no room for its output.</param>
public sealed record ScenarioWindowSkip(int Window, string? Scenario, bool OverContext);

/// <summary>What a job plans for one deployment (<see cref="ModelJobService.PlanScenarioTarget"/>).</summary>
/// <param name="Runs">The windows it runs, ascending.</param>
/// <param name="Skips">The windows it skips, with the scenario and the reason.</param>
/// <param name="KeepsSettings">Every window it runs leaves the deployment's settings as saved.</param>
/// <param name="Trials">Scenario trials planned.</param>
/// <param name="Baselines">Technical baselines planned.</param>
public sealed record ScenarioTargetPlan(IReadOnlyList<int> Runs, IReadOnlyList<ScenarioWindowSkip> Skips, bool KeepsSettings, int Trials, int Baselines);

public sealed partial class ModelJobService
{
    internal static ModelDefinition ScenarioSettings(ModelDefinition model, int window)
    {
        if (model.Runtime != RuntimeKind.Sglang && ModelCapabilities.MaxModelLen(model) == window) return model;
        if (model.Runtime == RuntimeKind.LlamaCpp)
            return model with { LlamaCpp = model.LlamaCpp! with { ContextSize = window } };
        if (model.Runtime != RuntimeKind.Sglang)
            return model with { MaxModelLen = window };

        var container = model.Container ?? throw new InvalidOperationException("Configure an SGLang container before running a context sweep.");
        var args = new List<string>();
        int occurrences = 0;
        bool hasLegacyLine = false;
        for (int i = 0; i < container.ExtraArgs.Count; i++)
        {
            var arg = container.ExtraArgs[i];
            var parts = arg.AsSpan().Trim();
            if (parts.SequenceEqual("--context-length"))
            {
                occurrences++;
                hasLegacyLine |= arg != "--context-length";
                if (i + 1 < container.ExtraArgs.Count && !container.ExtraArgs[i + 1].TrimStart().StartsWith('-')) i++;
            }
            else if (parts.StartsWith("--context-length=", StringComparison.Ordinal))
            {
                occurrences++;
                hasLegacyLine |= arg != arg.TrimStart();
            }
            else if (parts.StartsWith("--context-length", StringComparison.Ordinal) && parts.Length > 16 && char.IsWhiteSpace(parts[16]))
            {
                occurrences++;
                hasLegacyLine = true;
            }
            else args.Add(arg);
        }
        if (occurrences == 1 && !hasLegacyLine && ModelCapabilities.SglangContextLength(model) == window) return model;
        args.Add("--context-length");
        args.Add(window.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return model with { MaxModelLen = window, Container = container with { ExtraArgs = args } };
    }

    public Task ExecuteScenariosAsync(ScenarioRevision scenario, IReadOnlyList<string> models, IReadOnlyList<int> windows,
        int repetitions, CancellationToken ct = default) =>
        ExecuteScenarioPlanAsync([scenario], models, windows, repetitions, unload: false, ct);

    public Task ExecuteScenarioPlanAsync(IReadOnlyList<ScenarioRevision> scenarios, IReadOnlyList<string> models,
        IReadOnlyList<int> windows, int repetitions, bool unload, CancellationToken ct = default) =>
        ExecuteScenarioPlanAsync(scenarios, models, windows, repetitions, unload, false, ct);

    public async Task ExecuteScenarioPlanAsync(IReadOnlyList<ScenarioRevision> scenarios, IReadOnlyList<string> models,
        IReadOnlyList<int> windows, int repetitions, bool unload, bool usePresetProtocol, CancellationToken ct = default)
    {
        RoleGate.Demand(UserRole.Operator);
        if (scenarios.Count is < 1 or > 32 || models.Count is < 1 or > 8 || windows.Count is < 1 or > 8 ||
            windows.Any(n => n is < 256 or > 2097152) || repetitions is < 1 or > 10)
            throw new ArgumentException("Choose 1–32 scenarios, 1–8 models, 1–8 windows between 256 and 2097152 tokens, and 1–10 repetitions.");
        store.RequireRunnable(scenarios, [.. scenarios.Select(s => s.Revision)]);
        var targets = new List<ModelDefinition>();
        foreach (string id in models.Distinct(StringComparer.Ordinal))
        {
            var model = await registry.GetAsync(id, ct).ConfigureAwait(false) ?? throw new InvalidOperationException("Model no longer registered.");
            if ((unload && model.Placement is null) || !ScenarioInputs.Supports(model))
                throw new InvalidOperationException($"{model.ServedName} requires a compatible placement for the selected scenarios.");
            targets.Add(model);
        }
        foreach (var model in targets.OrderBy(NodeOf, StringComparer.Ordinal).ThenBy(m => m.Id, StringComparer.Ordinal))
        {
            ct.ThrowIfCancellationRequested();
            var node = NodeOf(model);
            ThrowIfBusy(node, JobKind.Benchmark, model.Id);
            var qualifiedEvidence = await ThrowIfProbeFailedAsync(model, ct).ConfigureAwait(false);
            var job = await BeginAsync(JobKind.Benchmark, model, node, jobOptions.DefaultBenchmarkDuration, null, ct).ConfigureAwait(false);
            var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            async Task RunModelAsync()
            {
                var pending = new List<ScenarioExecution>();
                bool wasReady = false;
                try
                {
                    using var cancel = ct.Register(() => CancelJob(job.JobId));
                    wasReady = (await runtime.GetStatusAsync(model.Id, job.Cts.Token).ConfigureAwait(false)).State == ModelState.Ready;
                    foreach (var scenario in scenarios)
                    {
                        var preset = usePresetProtocol ? ScenarioCatalog.Find(scenario.Id) : null;
                        var run = await RunScenarioWindowsAsync(job, model, scenario, preset?.RecommendedWindows ?? windows,
                            preset is null ? repetitions : 3, unload && !wasReady, qualifiedEvidence: qualifiedEvidence).ConfigureAwait(false);
                        pending.Add(run);
                        job.Cts.Token.ThrowIfCancellationRequested();
                        if (run.Status is "Restore required" or "Failed") throw new InvalidOperationException(run.Note ?? run.Status);
                    }
                }
                finally
                {
                    if (unload && !wasReady && pending.Any(r => r.RestorePending))
                    {
                        await runtime.StopAsync(model.Id, CancellationToken.None).ConfigureAwait(false);
                        foreach (var run in pending.Where(r => r.RestorePending))
                            await store.SaveExecutionAsync(run with { RestorePending = false }).ConfigureAwait(false);
                    }
                    var last = pending.LastOrDefault();
                    await FinishAsync(job, new JobOutcome(job.JobId, job.Kind, model.Id, last?.Id.ToString("N") ?? "",
                        last?.Status ?? "Failed", _time.GetUtcNow(), last?.Note)).ConfigureAwait(false);
                }
            }
            StartRunner(job, async () =>
            {
                try { await RunModelAsync().ConfigureAwait(false); done.TrySetResult(); }
                catch (Exception ex) { done.TrySetException(ex); throw; }
            });
            await done.Task.ConfigureAwait(false);
        }
    }

    private static bool ScenarioWindowSupported(ModelDefinition model, ScenarioCatalog? preset, int window) =>
        (preset is null || window > preset.OutputLimit) && (model.AdvertisedContext is not > 0 || window <= model.AdvertisedContext);

    /// <summary>
    /// What a job will do with one deployment, told before it runs by the rules the job runs with
    /// (<see cref="ScenarioWindowSupported"/>, <see cref="ScenarioWindows"/>, <see cref="ScenarioSettings"/>): the windows it
    /// skips and why, the trials and baselines it plans, and whether every window it runs keeps the deployment's settings
    /// (a ready deployment is then tested as it runs). A scenario's vision requirement is decided by the deployment's probe
    /// evidence when the job runs and is not part of this answer.
    /// </summary>
    public static ScenarioTargetPlan PlanScenarioTarget(ModelDefinition model, ScenarioPlan plan, IReadOnlyList<ScenarioRevision> scenarios)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(scenarios);
        var runs = new List<int>();
        var skips = new List<ScenarioWindowSkip>();
        int trials = 0, baselines = 0;
        bool Over(int window) => model.AdvertisedContext is > 0 && window > model.AdvertisedContext;
        foreach (var scenario in scenarios)
        {
            var preset = ScenarioCatalog.Find(scenario.Id);
            int repetitions = plan.PresetProtocol && preset is not null ? 3 : plan.Repetitions;
            foreach (int window in ScenarioWindows(plan, scenario).Distinct())
            {
                if (!ScenarioWindowSupported(model, preset, window)) skips.Add(new(window, scenario.Title, Over(window)));
                else { runs.Add(window); trials += repetitions; }
            }
        }
        if (plan.IncludeBaseline)
        {
            foreach (int window in plan.Windows.Distinct())
            {
                if (!ScenarioWindowSupported(model, null, window)) skips.Add(new(window, null, true));
                else { runs.Add(window); baselines++; }
            }
        }
        bool keeps;
        try { keeps = runs.Distinct().All(w => ReferenceEquals(ScenarioSettings(model, w), model)); }
        catch (InvalidOperationException) { keeps = false; } // an SGLang deployment without a container cannot be swept
        return new([.. runs.Distinct().Order()], skips, keeps, trials, baselines);
    }

    private async Task<ScenarioExecution> RunScenarioWindowsAsync(JobState job, ModelDefinition model, ScenarioRevision scenario,
        IReadOnlyList<int> windows, int repetitions, bool unload, Func<Task>? beforeLaunch = null, Guid? batchId = null,
        IReadOnlyList<DeploymentProbeEvidence>? qualifiedEvidence = null)
    {
        var ct = job.Cts.Token;
        var trials = new List<ScenarioTrial>();
        var preset = ScenarioCatalog.Find(scenario.Id);
        var run = new ScenarioExecution(Guid.NewGuid(), scenario, model, _time.GetUtcNow(), trials, "Running", UnloadAfterJob: unload && batchId is null, JobId: batchId)
        {
            Protocol = new ScenarioProtocol([.. windows.Distinct()], repetitions, preset?.OutputLimit,
                preset is not null && windows.SequenceEqual(preset.RecommendedWindows) && repetitions == 3),
        };
        bool touched = false;
        try
        {
            await store.SaveExecutionAsync(run).ConfigureAwait(false);
            if (scenario.Inputs is { } scenarioInputs && !ScenarioInputs.SupportsVisionInputs(
                scenarioInputs, qualifiedEvidence ?? [], ModelCapabilities.Vision(model)))
            {
                var vision = DeploymentProbeEvidence.FailedVision(qualifiedEvidence ?? []);
                var note = vision?.State == DeploymentProbeState.Failed
                    ? $"The latest vision probe failed. {vision.Reason}" : "This scenario requires a vision model.";
                run = run with { Status = "Skipped", Note = note };
                return run with { FinishedAt = _time.GetUtcNow() };
            }
            var initial = await runtime.GetStatusAsync(model.Id, ct).ConfigureAwait(false);
            // In a job, an earlier scenario's failed start may still be there; the launch below replaces it.
            if (initial.State != ModelState.Ready && !(unload && (initial.State == ModelState.Stopped ||
                (batchId is not null && initial.State == ModelState.Failed)))) throw new InvalidOperationException("Start the model before running a scenario.");
            var runningHash = await launcher.GetLaunchedConfigHashAsync(model.Id, ct).ConfigureAwait(false);
            if (!unload && !string.Equals(runningHash, await launcher.ComputeConfigHashAsync(model, ct).ConfigureAwait(false), StringComparison.Ordinal))
                throw new InvalidOperationException("The running configuration differs from the saved model. Reconcile it before a context sweep.");
            var inputs = new List<PreparedInput>();
            foreach (var input in scenario.Inputs ?? [])
            {
                var data = await store.ReadInputAsync(input, ct).ConfigureAwait(false);
                inputs.Add(new PreparedInput($"{input.Name} ({input.Mode} {input.Selection})\n{data.Prepared.Text}",data.Prepared.ImageUrl));
            }
            if (unload && batchId is null)
            {
                run = run with { RestorePending = true };
                await store.SaveExecutionAsync(run).ConfigureAwait(false);
            }
            if (batchId is null) await QuietTheBoxAsync(job, ct).ConfigureAwait(false);
            foreach (int window in windows.Distinct())
            {
                if (!ScenarioWindowSupported(model, preset, window))
                {
                    trials.Add(new(window, 0, null, "Skipped: unsupported context or insufficient room for output."));
                    continue;
                }
                var settings = ScenarioSettings(model, window);
                var ready = initial;
                bool launch = settings != model || touched || initial.State != ModelState.Ready ||
                    (unload && runningHash != await launcher.ComputeConfigHashAsync(settings, ct).ConfigureAwait(false));
                if (batchId is not null)
                {
                    ready = await runtime.GetStatusAsync(model.Id, ct).ConfigureAwait(false);
                    launch = ready.State != ModelState.Ready || await launcher.GetLaunchedConfigHashAsync(model.Id, ct).ConfigureAwait(false)
                        != await launcher.ComputeConfigHashAsync(settings, ct).ConfigureAwait(false);
                }
                if (launch)
                {
                    if (beforeLaunch is not null) await beforeLaunch().ConfigureAwait(false);
                    else if (!touched)
                    {
                        run = run with { RestorePending = true };
                        await store.SaveExecutionAsync(run).ConfigureAwait(false);
                    }
                    touched = true;
                    Update(job, j => j.Phase = $"Starting context {window}");
                    var launchedAt = _time.GetUtcNow();
                    var (failure, cleanup) = await LaunchCandidateAsync(job, settings, ct).ConfigureAwait(false);
                    if (failure is null) (ready, failure) = await WaitForReadyAsync(model.Id, launchedAt, ct,
                        batchId is null ? null : _scenarioStartupTimeout).ConfigureAwait(false);
                    if (ready is null || failure is not null)
                    {
                        trials.Add(new ScenarioTrial(window, 0, null, failure ?? "Context unavailable"));
                        await store.SaveExecutionAsync(run).ConfigureAwait(false);
                        if (batchId is null && (cleanup || ready is null)) await CleanupCandidateAsync(job, ct).ConfigureAwait(false);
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
                        var prompt = scenario.TrialPrompt(window, i);
                        var sample = preset is not null ? await suite.MeasureInputsAsync(target, prompt, inputs, ct, preset.OutputLimit).ConfigureAwait(false)
                            : inputs.Count == 0 ? await suite.MeasurePromptAsync(target, scenario.Prompt, ct).ConfigureAwait(false)
                            : await suite.MeasureInputsAsync(target, scenario.Prompt, inputs, ct).ConfigureAwait(false);
                        trials.Add(new(window, i, sample, null, target.MeasuredProvenance, ScenarioInputs.Check(scenario.Expected,sample.Output),
                            preset?.Grade(sample.Output)));
                    }
                    catch (Exception ex) when (!ct.IsCancellationRequested)
                    {
                        JobLog.StepFailed(logger, ex, model.Id, "trial");
                        trials.Add(new(window, i, null, BenchmarkJobResults.PlainCause(ex)));
                    }
                    await store.SaveExecutionAsync(run).ConfigureAwait(false);
                }
            }
            run = run with { Status = trials.All(t => t.Error is null) ? "Completed" : "Partial" };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { run = run with { Status = "Cancelled" }; }
        catch (Exception ex) { JobLog.StepFailed(logger, ex, model.Id, "run"); run = run with { Status = "Failed", Note = BenchmarkJobResults.PlainCause(ex) }; }
        finally
        {
            if (touched && !unload)
            {
                try
                {
                    var note = await RestoreAsync(model.Id, model, wasRunning: true, force: false).ConfigureAwait(false);
                    bool restored = await BaselineIsRunningAsync(model, CancellationToken.None).ConfigureAwait(false);
                    run = run with { Status = restored ? run.Status : "Restore required", RestorePending = !restored,
                        Note = string.Join(" ", new[] { run.Note, note }.Where(n => n is not null)) };
                }
                catch (Exception ex)
                {
                    JobLog.StepFailed(logger, ex, model.Id, "serving restoration");
                    run = run with { Status = "Restore required", Note = BenchmarkJobResults.PlainCause(ex), RestorePending = true };
                }
            }
            run = run with { FinishedAt = _time.GetUtcNow() };
            await store.SaveExecutionAsync(run).ConfigureAwait(false);
        }
        return run;
    }

    private async Task RecoverScenarioSweepsAsync(string? node, CancellationToken ct)
    {
        foreach (var run in await store.ScenarioExecutionsAsync(ct).ConfigureAwait(false))
        {
            if (run.JobId is not null || !run.RestorePending || (node is not null && node != NodeOf(run.Model)) || IsUnderTest(run.Model.Id, NodeOf(run.Model))) continue;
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
            await store.SaveExecutionAsync(run with { Status = "Restore required", FinishedAt = _time.GetUtcNow(), RestorePending = false,
                Note = "Deployment changed since the interrupted sweep. Review its current configuration." }).ConfigureAwait(false);
            return;
        }
        if (run.UnloadAfterJob)
        {
            if ((await launcher.ListTuningContainersAsync(ct).ConfigureAwait(false)).Contains(saved.Id, StringComparer.Ordinal))
            {
                await runtime.StopAsync(saved.Id, ct).ConfigureAwait(false);
                if ((await runtime.GetStatusAsync(saved.Id, ct).ConfigureAwait(false)).State != ModelState.Stopped)
                    throw new InvalidOperationException("The interrupted scenario candidate is still loaded.");
            }
            await store.SaveExecutionAsync(run with { RestorePending = false, FinishedAt = run.FinishedAt ?? _time.GetUtcNow(),
                Status = run.FinishedAt.HasValue && run.Status != "Restore required" ? run.Status : "Interrupted" }).ConfigureAwait(false);
            return;
        }
        if (!await BaselineIsRunningAsync(saved, ct).ConfigureAwait(false))
        {
            var start = _time.GetUtcNow();
            await launcher.LaunchAsync(saved, new LaunchOptions(), ct).ConfigureAwait(false);
            await WaitForReadyAsync(saved.Id, start, ct).ConfigureAwait(false);
        }
        bool restored = await BaselineIsRunningAsync(saved, ct).ConfigureAwait(false);
        await store.SaveExecutionAsync(run with { Status = restored ? "Interrupted" : "Restore required", FinishedAt = _time.GetUtcNow(),
            RestorePending = !restored, Note = restored ? "Original settings restored after interruption." : "Check the deployment on the Dashboard." }).ConfigureAwait(false);
    }
}
