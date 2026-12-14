using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.UnitTests.Benchmarking.Fakes;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;
using FakeModelRegistry = MirbadLLM.UnitTests.Orchestration.Fakes.FakeModelRegistry;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The Tune page in option C (changes.md 4.1, 4.2, 4.4, 4.7, 4.9; missed.md 4.3, 4.5, 4.15): the start form or the running
/// card, one Cancel for its own tuning run that asks first, a benchmark that holds the node named and linked, a refused
/// start kept in its dialog, the Runs card's parts with state words, and the refused and not-found states. Nothing starts,
/// cancels or applies on load. The Apply flow is in <see cref="ModelTuneApplyTests"/>.
/// </summary>
public sealed class ModelTunePageTests : IDisposable
{
    private readonly string _dataPath = Path.Combine(Path.GetTempPath(), "mirbadllm-tune-page-" + Guid.NewGuid().ToString("N"));

    private static readonly ModelDefinition Qwen = new() { Id = "qwen", ServedName = "Qwen", ModelPath = "Qwen", MemoryBudgetGiB = 44 };
    private static readonly ModelDefinition Coder = new() { Id = "coder", ServedName = "Coder 30B", ModelPath = "Coder", MemoryBudgetGiB = 20 };

    private sealed record Harness(BunitContext Ctx, ModelJobService Jobs, FakeSuite Suite) : IDisposable
    {
        public void Dispose()
        {
            Suite.Gate?.TrySetResult();
            Jobs.WhenIdleAsync().Wait(TimeSpan.FromSeconds(10)); // a released job saves its run; let it finish before the folder goes
            Ctx.Dispose();
        }
    }

    public void Dispose()
    {
        for (int attempt = 0; attempt < 20 && Directory.Exists(_dataPath); attempt++)
        {
            try
            {
                Directory.Delete(_dataPath, recursive: true);
            }
            catch (IOException) when (attempt < 19)
            {
                Thread.Sleep(50);
            }
        }
    }

    private static TuningCandidateResult Candidate(int index, CandidateOutcome outcome, ModelDefinition settings, string? reason = null) => new(
        index, "Max num seqs", index == 0 ? "Baseline" : $"Max num seqs {8 * index}", settings, FakeCluster.Hash(settings), outcome, reason,
        Results.Make(10 + index, 100 + index), outcome == CandidateOutcome.Accepted ? 1.0 + (index / 100.0) : 0.9, null);

    private static TuningRun Run(string id, DateTimeOffset at, TuningRunStatus status, int? winner, string? error = null, params TuningCandidateResult[] candidates) => new(
        id, "qwen", TuningGoal.InteractiveChat, at, at.AddMinutes(30), status, Qwen, candidates, winner, winner is > 0 ? 7.4 : null, error, ["Restored the saved settings."]);

    private Harness Create(bool running = true, params TuningRun[] runs)
    {
        var registry = new FakeModelRegistry().Add(Qwen).Add(Coder);
        var cluster = new FakeCluster().Running(Coder);
        if (running)
        {
            cluster.Running(Qwen);
        }

        var suite = new FakeSuite(cluster) { Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously) };
        var options = Options.Create(new MirbadLLMOptions { DataPath = _dataPath, VllmImage = "default-image" });
        var maintenance = new MaintenanceModeService(options);
        var store = new BenchmarkStore(options);
        foreach (var run in runs)
        {
            store.SaveTuningAsync(run).GetAwaiter().GetResult();
        }

        var jobs = new ModelJobService(registry, cluster, cluster, suite, store, maintenance, new FakeMetricsHistory(), new FakeGpu(0),
            new StartupTimeTracker(), options,
            new ModelJobOptions
            {
                PollInterval = TimeSpan.FromMilliseconds(1),
                DrainTimeout = TimeSpan.FromMilliseconds(30),
                GpuIdleSampleDuration = TimeSpan.FromMilliseconds(3),
                GpuIdleSampleInterval = TimeSpan.FromMilliseconds(1),
            },
            NullLogger<ModelJobService>.Instance, new ContainerNetworkTargets());

        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelRegistry>(registry);
        ctx.Services.AddSingleton<IModelRuntime>(cluster);
        ctx.Services.AddSingleton<IModelLauncher>(cluster);
        ctx.Services.AddSingleton(jobs);
        ctx.Services.AddSingleton(store);
        ctx.Services.AddSingleton<IMaintenanceMode>(maintenance);
        ctx.Services.AddSingleton<Toasts>();
        return new Harness(ctx, jobs, suite);
    }

    private static IRenderedComponent<ModelTune> Render(Harness h, string id = "qwen", string? runId = null)
    {
        if (runId is not null)
        {
            var nav = h.Ctx.Services.GetRequiredService<NavigationManager>();
            nav.NavigateTo(nav.GetUriWithQueryParameter("run", runId));
        }

        var cut = h.Ctx.Render<ModelTune>(p => p.Add(x => x.Id, id));
        cut.WaitForState(() => cut.FindAll("[data-testid=tune-runs]:not([aria-busy]), [data-testid=tune-not-found], [data-testid=tune-unavailable]").Count > 0, TimeSpan.FromSeconds(10));
        return cut;
    }

    [Fact]
    public void IsARebuiltPage_WithTheStartFormBesideTheRunsCard_AndNothingStartsOnLoad()
    {
        using var h = Create();
        var cut = Render(h);

        Assert.True(typeof(ModelTune).IsDefined(typeof(RebuiltPageAttribute), inherit: false));
        Assert.Contains("c-ui", cut.Find("[data-testid=model-tune]").ClassName, StringComparison.Ordinal);
        Assert.NotNull(cut.Find("[data-testid=tune-start]"));
        Assert.Contains("you apply the winner", cut.Find("[data-testid=tune-start]").TextContent, StringComparison.Ordinal);
        cut.WaitForAssertion(() => Assert.Equal("dialog", cut.Find("[data-testid=start-tuning]").GetAttribute("aria-haspopup")), TimeSpan.FromSeconds(5));
        Assert.Contains("Pauses the API for every model (503); Qwen restarts once per candidate.", cut.Find("[data-testid=tune-pause-short]").TextContent, StringComparison.Ordinal);
        Assert.Empty(h.Jobs.Running);
        Assert.Equal("false", cut.Find("[data-testid=tune-dialog]").GetAttribute("data-open"));
        Assert.Equal("false", cut.Find("[data-testid=apply-dialog]").GetAttribute("data-open"));
    }

    [Fact]
    public async Task ARecoveryJobHoldingTheNode_SwitchesStartTuningOff_WithTheReasonAndALinkToTheJob()
    {
        // Owner decision 2 on phase 3: off up front with the reason in words and the job one click away; the service still refuses.
        var ct = Xunit.TestContext.Current.CancellationToken;
        using var h = Create();
        var store = h.Ctx.Services.GetRequiredService<BenchmarkStore>();
        string node = h.Jobs.NodeOf(Qwen);
        var stuck = new ScenarioJob(Guid.NewGuid(), new ScenarioPlan([Guid.NewGuid()], ["coder"], [4096], 1, false), [], DateTimeOffset.UtcNow.AddHours(-1),
            "Interrupted", JobRecovery.RecoveryRequired, node, SuiteName: "Ledger suite", Roster: new ScenarioRoster([Coder], [Coder], ["coder"]));
        await store.SaveScenarioJobAsync(stuck);

        var cut = Render(h);

        cut.WaitForAssertion(() => Assert.Equal($"{node} needs recovery after a job. Recover it on the job's page.", cut.Find("[data-testid=start-tuning-why]").TextContent), TimeSpan.FromSeconds(5));
        Assert.True(cut.Find("[data-testid=start-tuning]").HasAttribute("disabled"));
        var link = cut.Find("[data-testid=tune-recovery] a");
        Assert.Equal(ObjectLinks.JobRecover(stuck.Id), link.GetAttribute("href"));
        Assert.Equal(JobRecovery.Title(stuck), link.TextContent);

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => h.Jobs.StartTuningAsync("qwen", TuningGoal.Balanced, ct: ct));
        Assert.Equal($"A benchmark on {node} is awaiting serving-set recovery.", refused.Message);
        Assert.Empty(h.Jobs.Running);
    }

    [Fact]
    public void UnknownModel_SaysSo_WithGoToModels()
    {
        using var h = Create();
        var cut = Render(h, "gone");

        var empty = cut.Find("[data-testid=tune-not-found]");
        Assert.Contains("No model called \"gone\"", empty.TextContent, StringComparison.Ordinal);
        Assert.Equal("models", empty.QuerySelector("a")!.GetAttribute("href"));
    }

    [Fact]
    public void NoRunsYet_ShowsTheEmptyStateWithItsNextSteps()
    {
        using var h = Create();
        var cut = Render(h);

        var empty = cut.Find("[data-testid=tune-history-empty]");
        Assert.Contains("No tuning runs yet", empty.TextContent, StringComparison.Ordinal);
        Assert.NotNull(empty.QuerySelector("[data-testid=tune-empty-start]"));
        cut.ClickAt("[data-testid=tune-empty-plan]");
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=tune-plan]")), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void AStoppedModel_CanStillBeTuned_AndItsBaselineIsStartedWithTheSavedSettings()
    {
        using var h = Create(running: false);
        var cut = Render(h);

        // missed.md 4.15: tuning may start from a stopped model.
        cut.WaitForAssertion(() => Assert.False(cut.Find("[data-testid=start-tuning]").HasAttribute("disabled")), TimeSpan.FromSeconds(5));
        Assert.Equal("started with the saved settings", cut.Find("[data-testid=tune-baseline]").TextContent.Trim());
    }

    [Fact]
    public void StartTuning_IsOffWithItsReason_WhileTheModelStarts_AndWhenNoStepIsTicked()
    {
        using var h = Create(running: false);
        ((FakeCluster)h.Ctx.Services.GetRequiredService<IModelRuntime>()).StartingForever(Qwen);
        var cut = Render(h);
        cut.WaitForAssertion(() => Assert.Equal("Wait until the model is Ready.", cut.Find("[data-testid=start-tuning-why]").TextContent), TimeSpan.FromSeconds(5));

        cut.ClickAt("[data-testid=tune-parts-tab-plan]");
        foreach (var box in cut.FindAll("input[data-testid^=step-]").Where(b => b.HasAttribute("checked")).Select(b => b.GetAttribute("data-testid")).ToList())
        {
            cut.Find($"input[data-testid={box}]").Change(false);
        }

        cut.WaitForAssertion(() => Assert.Equal("Choose at least one step.", cut.Find("[data-testid=start-tuning-why]").TextContent), TimeSpan.FromSeconds(5));
        Assert.Empty(h.Jobs.Running);
    }

    [Fact]
    public void ARunUnderAnEarlierGoalName_SaysSo_AndACandidateShowsItsScoreRange_AndNoise()
    {
        var measured = Candidate(1, CandidateOutcome.Accepted, Qwen with { MaxNumSeqs = 8 });
        var noisy = measured with
        {
            ScoreMin = 1.002,
            ScoreMax = 1.031,
            Result = measured.Result! with { Noise = new NoiseReport(true, ["GPU 22 % busy outside MirbadLLM"], null, new Dictionary<string, int>()) },
        };
        using var h = Create(true, Run("run-1", DateTimeOffset.UtcNow.AddHours(-1), TuningRunStatus.Completed, 1, null, Candidate(0, CandidateOutcome.Accepted, Qwen), noisy)
            with { Goal = TuningGoal.Balanced });
        var cut = Render(h);

        Assert.Contains("Balanced (an earlier goal name)", cut.Find("[data-testid=tune-run-note]").TextContent, StringComparison.Ordinal);
        Assert.Equal("1.002–1.031", cut.Find("[data-testid=candidate-range-1]").TextContent);
        Assert.Contains("Noisy", cut.Find("[data-testid=candidate-1]").TextContent, StringComparison.Ordinal);

        cut.ClickAt("[data-testid=tune-parts-tab-notes]");
        cut.WaitForAssertion(() => Assert.Contains("GPU 22 % busy outside MirbadLLM", cut.Find("[data-testid=notes-1]").TextContent, StringComparison.Ordinal), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task StartTuning_AsksFirst_TheDialogRepeatsThePlan_ThenTheRunningCardTakesTheFormsPlace()
    {
        using var h = Create();
        var cut = Render(h);

        cut.WaitForAssertion(() => Assert.False(cut.Find("[data-testid=start-tuning]").HasAttribute("disabled")), TimeSpan.FromSeconds(5));
        cut.ClickAt("[data-testid=start-tuning]");
        cut.WaitForAssertion(() => Assert.Equal("true", cut.Find("[data-testid=tune-dialog]").GetAttribute("data-open")), TimeSpan.FromSeconds(5));
        Assert.Empty(h.Jobs.Running);
        Assert.Equal("Tune Qwen?", cut.Find("[data-testid=tune-dialog] h2").TextContent);
        string plan = cut.Find("[data-testid=tune-dialog-plan]").TextContent;
        Assert.Contains("Goal: Interactive chat. Quick search: the baseline, then", plan, StringComparison.Ordinal);
        Assert.Contains("candidates or more", plan, StringComparison.Ordinal);
        Assert.Contains("Apply best", cut.Find("[data-testid=tune-dialog]").TextContent, StringComparison.Ordinal);
        cut.WaitForAssertion(() => Assert.False(cut.Find("[data-testid=tune-dialog-confirm]").HasAttribute("disabled")), TimeSpan.FromSeconds(5));

        await cut.InvokeAsync(() => cut.Find("[data-testid=tune-dialog-confirm]").Click());

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=job-progress]")), TimeSpan.FromSeconds(10));
        Assert.Equal(JobKind.Tuning, Assert.Single(h.Jobs.Running).Kind);
        Assert.Empty(cut.FindAll("[data-testid=tune-start]"));
        Assert.Contains("Tuning Qwen", cut.Find("[data-testid=job-live]").TextContent, StringComparison.Ordinal);
        Assert.Contains(h.Ctx.Services.GetRequiredService<Toasts>().Entries, t => t.Outcome.Text.StartsWith("Tuning of Qwen started.", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ARefusedStart_IsReportedInTheDialog_WhichStaysOpen()
    {
        using var h = Create();
        var cut = Render(h);
        cut.WaitForAssertion(() => Assert.False(cut.Find("[data-testid=start-tuning]").HasAttribute("disabled")), TimeSpan.FromSeconds(5));
        cut.ClickAt("[data-testid=start-tuning]");
        cut.WaitForAssertion(() => Assert.False(cut.Find("[data-testid=tune-dialog-confirm]").HasAttribute("disabled")), TimeSpan.FromSeconds(5));

        // A benchmark takes the node while the dialog is open.
        await h.Jobs.StartBenchmarkAsync("coder", Xunit.TestContext.Current.CancellationToken);
        await cut.InvokeAsync(() => cut.Find("[data-testid=tune-dialog-confirm]").Click());

        cut.WaitForAssertion(() => Assert.Contains("is in progress", cut.Find("[data-testid=tune-dialog-refusal]").TextContent, StringComparison.Ordinal), TimeSpan.FromSeconds(5));
        Assert.Equal("true", cut.Find("[data-testid=tune-dialog]").GetAttribute("data-open"));
        Assert.Equal("coder", Assert.Single(h.Jobs.Running).ModelId);
    }

    [Fact]
    public async Task OwnTuningRun_ShowsWhatIsMeasuredSoFar_ApplyIsOffWithItsReason_AndCancelAsksFirst()
    {
        var at = DateTimeOffset.UtcNow.AddDays(-1);
        using var h = Create(true, Run("run-1", at, TuningRunStatus.Completed, 1, null,
            Candidate(0, CandidateOutcome.Accepted, Qwen), Candidate(1, CandidateOutcome.Accepted, Qwen with { MaxNumSeqs = 8 })));
        await h.Jobs.StartTuningAsync("qwen", TuningGoal.InteractiveChat, ct: Xunit.TestContext.Current.CancellationToken);
        var cut = Render(h);

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=job-cancel]")), TimeSpan.FromSeconds(5));
        Assert.Contains("Cancel tuning", cut.Find("[data-testid=job-cancel]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=tune-start]"));
        // Result is the live table (missed.md 4.5) with the latest finished run under it; its Apply best is off and says why.
        Assert.Contains("Measured so far", cut.Find("[data-testid=tune-part-result]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Latest finished run", cut.Find("[data-testid=tune-latest]").TextContent, StringComparison.Ordinal);
        Assert.True(cut.Find("[data-testid=apply-best]").HasAttribute("disabled"));
        Assert.Equal("Off while a tuning run is active on this model.", cut.Find("[data-testid=apply-best-why]").TextContent);

        cut.ClickAt("[data-testid=job-cancel]");
        cut.WaitForAssertion(() => Assert.Equal("true", cut.Find("[data-testid=job-cancel-dialog]").GetAttribute("data-open")), TimeSpan.FromSeconds(5));
        Assert.False(Assert.Single(h.Jobs.Running).Cancelling);
        Assert.Contains("Cancel the tuning run of Qwen?", cut.Find("[data-testid=job-cancel-dialog] h2").TextContent, StringComparison.Ordinal);

        await cut.InvokeAsync(() => cut.Find("[data-testid=job-cancel-dialog-confirm]").Click());

        h.Suite.Gate?.TrySetResult();
        await h.Jobs.WhenIdleAsync();
        Assert.Empty(h.Jobs.Running);
        Assert.Equal("Cancelled", h.Jobs.LastOutcome?.Status);
    }

    [Fact]
    public async Task ABenchmarkOnTheNode_IsNamedAndLinked_AndThisPageOffersNoCancelForIt()
    {
        using var h = Create();
        await h.Jobs.StartBenchmarkAsync("coder", Xunit.TestContext.Current.CancellationToken);
        var cut = Render(h);

        var held = cut.Find("[data-testid=tune-held]");
        Assert.StartsWith("A benchmark on Coder 30B holds", held.TextContent, StringComparison.Ordinal);
        Assert.Equal(ObjectLinks.ModelBenchmark("coder"), held.QuerySelector("a")!.GetAttribute("href"));
        Assert.Empty(cut.FindAll("[data-testid=job-cancel]"));
        Assert.Empty(cut.FindAll("[data-testid=job-progress]"));
        Assert.True(cut.Find("[data-testid=start-tuning]").HasAttribute("disabled"));
        Assert.Equal("Wait for it, or cancel it on its page.", cut.Find("[data-testid=start-tuning-why]").TextContent);
    }

    [Fact]
    public void PastRuns_IsATableWithStateWords_AndADateOpensThatRunInResult()
    {
        var now = DateTimeOffset.UtcNow;
        using var h = Create(true,
            Run("run-new", now.AddHours(-1), TuningRunStatus.Completed, 1, null, Candidate(0, CandidateOutcome.Accepted, Qwen), Candidate(1, CandidateOutcome.Accepted, Qwen with { MaxNumSeqs = 8 })),
            Run("run-cancel", now.AddDays(-1), TuningRunStatus.Cancelled, null, null, Candidate(0, CandidateOutcome.Accepted, Qwen)),
            Run("run-fail", now.AddDays(-2), TuningRunStatus.Failed, null, "Cause: node-a stopped answering while the candidate loaded\nstack", Candidate(0, CandidateOutcome.Accepted, Qwen)));
        var cut = Render(h);
        Assert.Contains(UiFormat.RunTime(now.AddHours(-1)), cut.Find("[data-testid=tune-run-note]").TextContent, StringComparison.Ordinal);

        cut.ClickAt("[data-testid=tune-parts-tab-history]");
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=tune-history]")), TimeSpan.FromSeconds(5));
        Assert.Equal("3", cut.Find("[data-testid=tune-parts-tab-history-count]").TextContent);
        Assert.Contains("Completed", cut.Find("[data-testid=history-row-run-new]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Cancelled", cut.Find("[data-testid=history-row-run-cancel]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Failed", cut.Find("[data-testid=history-row-run-fail]").TextContent, StringComparison.Ordinal);
        Assert.Contains("+7.4", cut.Find("[data-testid=history-row-run-new]").TextContent, StringComparison.Ordinal);
        Assert.Equal(ObjectLinks.ModelTune("qwen") + "#result", cut.Find("[data-testid=view-run-fail]").GetAttribute("href"));

        cut.ClickAt("[data-testid=view-run-fail]");

        // A failed run says what failed, in its cause (no stack), with its log and Tune again.
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=tune-run-error]")), TimeSpan.FromSeconds(5));
        Assert.Equal("true", cut.Find("[data-testid=tune-parts-tab-result]").GetAttribute("aria-selected"));
        var callout = cut.Find("[data-testid=tune-run-error]");
        Assert.Contains("failed on Qwen", callout.TextContent, StringComparison.Ordinal);
        Assert.Contains("node-a stopped answering", callout.TextContent, StringComparison.Ordinal);
        Assert.Contains("Restored the saved settings.", callout.TextContent, StringComparison.Ordinal); // the run's restore note
        Assert.DoesNotContain("stack", callout.TextContent, StringComparison.Ordinal);
        Assert.Equal(ObjectLinks.ModelLogs("qwen"), callout.QuerySelector("a")!.GetAttribute("href"));
        Assert.NotNull(callout.QuerySelector("[data-testid=tune-again]"));
    }

    [Fact]
    public void ARunAddress_OpensThatRunInResult()
    {
        var now = DateTimeOffset.UtcNow;
        using var h = Create(true,
            Run("run-new", now.AddHours(-1), TuningRunStatus.Completed, 0, null, Candidate(0, CandidateOutcome.Accepted, Qwen)),
            Run("run-old", now.AddDays(-3), TuningRunStatus.Completed, 0, null, Candidate(0, CandidateOutcome.Accepted, Qwen)));

        var cut = Render(h, runId: "run-old");

        Assert.Equal("models/qwen/tune?run=run-old", ObjectLinks.TuningRun("qwen", "run-old"));
        Assert.Contains(UiFormat.RunTime(now.AddDays(-3)), cut.Find("[data-testid=tune-run-note]").TextContent, StringComparison.Ordinal);
        // The baseline stayed best: nothing to apply.
        Assert.Contains("already the best of what was tried. Nothing to apply.", cut.Find("[data-testid=tune-winner]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=apply-best]"));
    }

    [Fact]
    public void ACompletedRunWithoutAWinner_SaysSo_AndOffersNothingToApply()
    {
        using var h = Create(true, Run("run-1", DateTimeOffset.UtcNow.AddHours(-1), TuningRunStatus.Completed, null, null,
            Candidate(0, CandidateOutcome.Rejected, Qwen, "Tool-call check failed: No tool call; replied: a fake answer"),
            Candidate(1, CandidateOutcome.Rejected, Qwen with { MaxNumSeqs = 8 }, "Tool-call check failed: No tool call; replied: a fake answer")));
        var cut = Render(h);

        Assert.Contains("No winner", cut.Find("[data-testid=tune-no-winner]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=apply-best]"));
        Assert.Empty(cut.FindAll("[data-testid^=candidate-apply-]"));
        Assert.Equal("Tool-call check failed: No tool call", cut.Find("[data-testid=candidate-brief-1]").TextContent);
        Assert.Contains("Rejected", cut.Find("[data-testid=candidate-1]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void AWinner_IsNamedWithItsGain_AndApplyBestOpensTheQuestion()
    {
        using var h = Create(true, Run("run-1", DateTimeOffset.UtcNow.AddHours(-1), TuningRunStatus.Completed, 1, null,
            Candidate(0, CandidateOutcome.Accepted, Qwen), Candidate(1, CandidateOutcome.Accepted, Qwen with { MaxNumSeqs = 8 })));
        var cut = Render(h);

        var winner = cut.Find("[data-testid=tune-winner]");
        Assert.Contains("Best for Interactive chat: Max num seqs 8, +7.4", winner.TextContent, StringComparison.Ordinal);
        Assert.Contains("Best", cut.Find("[data-testid=candidate-1]").TextContent, StringComparison.Ordinal);
        Assert.Contains("c-sel", cut.Find("[data-testid=candidate-1]").ClassName, StringComparison.Ordinal);
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=candidate-current-0]")), TimeSpan.FromSeconds(5));

        cut.ClickAt("[data-testid=apply-best]");

        cut.WaitForAssertion(() => Assert.Equal("true", cut.Find("[data-testid=apply-dialog]").GetAttribute("data-open")), TimeSpan.FromSeconds(5));
        Assert.Equal("Apply Max num seqs 8 to Qwen?", cut.Find("[data-testid=apply-dialog] h2").TextContent);
    }

    [Fact]
    public void AModelOnAnOfflineNode_StillOpens_WithItsRuns()
    {
        // keys.py (phase 2, attention) found no Tune page for fake-archive: the config hash asks the offline node's agent,
        // and AgentUnreachableException ended the page with an error.
        using var h = Create(true, Run("run-1", DateTimeOffset.UtcNow.AddHours(-1), TuningRunStatus.Completed, 1, null,
            Candidate(0, CandidateOutcome.Accepted, Qwen), Candidate(1, CandidateOutcome.Accepted, Qwen with { MaxNumSeqs = 8 })));
        ((FakeCluster)h.Ctx.Services.GetRequiredService<IModelLauncher>()).ConfigHashThrows =
            new MirbadLLM.Agent.Contracts.AgentUnreachableException("The agent of node demo-old is unreachable");

        var cut = Render(h);

        Assert.NotNull(cut.Find("[data-testid=tune-winner]"));
        Assert.NotNull(cut.Find("[data-testid=start-tuning]"));
        Assert.Equal("tune", cut.Find("[data-testid=goal-selector]").GetAttribute("data-tip"));
    }

    [Fact]
    public async Task ASlowNode_DoesNotHoldThePage_TheRunsShowWithStartOffUntilThePlanIsRead()
    {
        // An offline node's agent took 10 s to fail: the page shows its runs at once, Start tuning… off with "Reading the
        // plan…", and reads the plan, the deployment check and the config hash after it is on screen.
        using var h = Create(true, Run("run-1", DateTimeOffset.UtcNow.AddHours(-1), TuningRunStatus.Completed, 1, null,
            Candidate(0, CandidateOutcome.Accepted, Qwen), Candidate(1, CandidateOutcome.Accepted, Qwen with { MaxNumSeqs = 8 })));
        var node = new GatedQualification();
        h.Ctx.Services.AddSingleton<IDeploymentQualification>(node);

        var cut = h.Ctx.Render<ModelTune>(p => p.Add(x => x.Id, "qwen"));
        cut.WaitForState(() => cut.FindAll("[data-testid=tune-winner]").Count > 0, TimeSpan.FromSeconds(10));

        await node.Asked.Task.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken); // the node is asked once the runs are on screen
        Assert.Equal("true", cut.Find("[data-testid=tune-runs]").GetAttribute("aria-busy"));
        Assert.Equal("Reading the plan…", cut.Find("[data-testid=start-tuning-why]").TextContent);
        Assert.Empty(h.Jobs.Running);

        node.Answer.SetResult();

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=start-tuning-why]")), TimeSpan.FromSeconds(10));
        Assert.Null(cut.Find("[data-testid=tune-runs]").GetAttribute("aria-busy"));
        Assert.Equal(1, node.Reads);
        Assert.Empty(h.Jobs.Running);
    }

    /// <summary>A node whose deployment check answers only when the test says so.</summary>
    private sealed class GatedQualification : IDeploymentQualification
    {
        public TaskCompletionSource Asked { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Answer { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int Reads { get; private set; }

        public Task<IReadOnlyList<DeploymentProbeEvidence>> ReadAsync(string modelId, CancellationToken ct = default) =>
            throw new NotSupportedException("The page reads for the configuration.");

        public async Task<IReadOnlyList<DeploymentProbeEvidence>> ReadForConfigurationAsync(ModelDefinition model, CancellationToken ct = default)
        {
            Reads++;
            Asked.TrySetResult();
            await Answer.Task;
            return [];
        }
    }

    [Theory]
    [InlineData(RuntimeKind.Nim, "Tuning isn't available for NIM")]
    [InlineData(RuntimeKind.TensorFold, "Configure a TensorFold container before tuning.")]
    public void AModelThatCannotBeTuned_KeepsTheProductsSentence_AndShowsNothingElse(RuntimeKind runtime, string sentence)
    {
        using var h = Create(true, Run("run-1", DateTimeOffset.UtcNow.AddHours(-1), TuningRunStatus.Completed, 1, null,
            Candidate(0, CandidateOutcome.Accepted, Qwen), Candidate(1, CandidateOutcome.Accepted, Qwen with { MaxNumSeqs = 8 })));
        var registry = (FakeModelRegistry)h.Ctx.Services.GetRequiredService<IModelRegistry>();
        registry.Add(Qwen with { Id = "odd", ServedName = "Odd", Runtime = runtime });
        var cut = Render(h, "odd");

        var callout = cut.Find("[data-testid=tune-unavailable]");
        Assert.Contains(sentence, callout.TextContent, StringComparison.Ordinal);
        Assert.Contains("Results from any earlier run aren't shown, because they can't be trusted.", callout.TextContent, StringComparison.Ordinal);
        Assert.Equal(ObjectLinks.ModelBenchmark("odd"), callout.QuerySelector("a")!.GetAttribute("href"));
        Assert.Equal(runtime == RuntimeKind.TensorFold, callout.QuerySelectorAll("a").Any(a => a.GetAttribute("href") == ObjectLinks.ModelSettings("odd")));
        Assert.Empty(cut.FindAll("[data-testid=start-tuning]"));
        Assert.Empty(cut.FindAll("[data-testid=tune-runs]"));
    }
}
