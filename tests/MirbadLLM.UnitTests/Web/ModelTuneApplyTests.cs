using System.Globalization;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.UnitTests.Benchmarking.Fakes;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;
using FakeModelRegistry = MirbadLLM.UnitTests.Orchestration.Fakes.FakeModelRegistry;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// bUnit tests for the per-candidate "Apply" action on the Tune page: shown only on accepted rows, a "Current"
/// badge driven by settings/config-hash equality (not the "Baseline" label), and that applying saves only the
/// tuned fields and opens the existing restart dialog with the changes.
/// </summary>
public sealed class ModelTuneApplyTests : IDisposable
{
    private readonly string _dataPath = Path.Combine(Path.GetTempPath(), "mirbadllm-tune-apply-" + Guid.NewGuid().ToString("N"));

    private static readonly ModelDefinition Baseline = new() { Id = "qwen", ServedName = "Qwen", ModelPath = "Qwen", MemoryBudgetGiB = 44 };

    private static readonly ModelDefinition Tuned = Baseline with { Speculative = new SpeculativeDecoding("mtp", 2) };

    public void Dispose()
    {
        if (Directory.Exists(_dataPath))
        {
            Directory.Delete(_dataPath, recursive: true);
        }
    }

    private static TuningCandidateResult MakeCandidate(int index, CandidateOutcome outcome, ModelDefinition settings) => new(
        Index: index,
        Step: "Speculative decoding",
        Label: index == 0 ? "Baseline" : $"MTP × {index}",
        Settings: settings,
        ConfigHash: FakeCluster.Hash(settings),
        Outcome: outcome,
        Reason: outcome == CandidateOutcome.Accepted ? null : "did not clear the guardrail",
        Result: null,
        Score: outcome == CandidateOutcome.Accepted ? 1.0 : null,
        StartupSeconds: null);

    private static TuningRun MakeRun(string id, params TuningCandidateResult[] candidates) => new(
        id, "qwen", TuningGoal.Balanced, DateTimeOffset.UtcNow.AddMinutes(-10), DateTimeOffset.UtcNow,
        TuningRunStatus.Completed, Baseline, candidates, WinnerIndex: candidates[^1].Index, WinnerGainPercent: 12.5, Error: null, Notes: []);

    private (Bunit.BunitContext Ctx, FakeModelRegistry Registry, FakeCluster Cluster, BenchmarkStore Store) MakeContext(ModelDefinition saved, TuningRun run)
    {
        var registry = new FakeModelRegistry().Add(saved);
        var cluster = new FakeCluster().Running(saved);
        var suite = new FakeSuite(cluster);
        var options = Options.Create(new MirbadLLMOptions { DataPath = _dataPath, VllmImage = "default-image" });
        var maintenance = new MaintenanceModeService(options);
        var store = new BenchmarkStore(options);
        store.SaveTuningAsync(run).GetAwaiter().GetResult();

        var jobs = new ModelJobService(registry, cluster, cluster, suite, store, maintenance, new FakeMetricsHistory(), new FakeGpu(0),
            new StartupTimeTracker(), options, new ModelJobOptions(), NullLogger<ModelJobService>.Instance, new ContainerNetworkTargets());

        var ctx = new Bunit.BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelRegistry>(registry);
        ctx.Services.AddSingleton<IModelRuntime>(cluster);
        ctx.Services.AddSingleton<IModelLauncher>(cluster);
        ctx.Services.AddSingleton(jobs);
        ctx.Services.AddSingleton(store);
        ctx.Services.AddSingleton<Toasts>();
        return (ctx, registry, cluster, store);
    }

    /// <summary>Renders the page and waits for the async-loaded results table (history, preview, config hash
    /// all come from real file/async I/O against the fakes, so the first synchronous render is a loading
    /// state) before the caller asserts on it.</summary>
    private static Bunit.IRenderedComponent<ModelTune> RenderReady(Bunit.BunitContext ctx, string id)
    {
        var cut = ctx.Render<ModelTune>(p => p.Add(x => x.Id, id));
        cut.WaitForState(() => cut.FindAll("[data-testid=tune-results]").Count > 0 && cut.FindAll("[data-testid=tune-runs][aria-busy]").Count == 0, TimeSpan.FromSeconds(10)); // MN-090: the 1 s default flakes under CI load
        return cut;
    }

    /// <summary>Opens a part of the Runs card (Result, Scores and notes, Plan, Past runs).</summary>
    private static void Part(Bunit.IRenderedComponent<ModelTune> cut, string part)
    {
        cut.ClickAt($"[data-testid=tune-parts-tab-{part}]");
        cut.WaitForState(() => cut.FindAll($"[data-testid=tune-part-{part}]").Count > 0, TimeSpan.FromSeconds(5));
    }

    private static int Candidates(Bunit.IRenderedComponent<ModelTune> cut) =>
        int.Parse(cut.Find("[data-testid=tune-candidates] .c-num").TextContent, CultureInfo.InvariantCulture);

    private static bool Pressed(Bunit.IRenderedComponent<ModelTune> cut, string key) =>
        cut.Find($"[data-testid=search-{key}]").GetAttribute("aria-pressed") == "true";

    /// <summary>A llama.cpp model whose tune page shows the small tune's four steps (MN-230).</summary>
    private static readonly ModelDefinition LlamaCppModel = new()
    {
        Id = "qwen3-8b-win",
        ServedName = "qwen3-8b",
        ModelPath = "qwen3-8b",
        MemoryBudgetGiB = 20,
        Runtime = RuntimeKind.LlamaCpp,
        Placement = new ModelPlacement("win-1", ["GPU-4090"]),
        LlamaCpp = new LlamaCppSettings
        {
            ModelFile = "qwen3-8b/Qwen3-8B-Q4_K_M.gguf",
            ContextSize = 8192,
            Parallel = 4,
            GpuLayers = 999,
            Delivery = LaunchDelivery.Process,
            ExecutableVersion = "b11476",
        },
    };

    [Fact]
    public void LlamaCppModel_StartsWithEveryStepTicked_AndUntickingOneNarrowsTheRest()
    {
        // MN-230 (D130): _steps started at SearchPlanner.Quick (two vLLM dimensions), which names no llama.cpp
        // dimension, so LlamaCppTuning.Included ran the whole small tune while all four checkboxes read unticked —
        // and ticking one narrowed the plan to just that one. The page now ticks the small tune's own steps.
        var (ctx, _, _, _) = MakeContext(LlamaCppModel, MakeRun("run-1", MakeCandidate(0, CandidateOutcome.Accepted, LlamaCppModel)));
        using var _ = ctx;
        // The history belongs to another model, so this page has no results table: wait for the plan itself.
        var cut = ctx.Render<ModelTune>(p => p.Add(x => x.Id, LlamaCppModel.Id));
        cut.WaitForElement("[data-testid=tune-runs]", TimeSpan.FromSeconds(10));
        Part(cut, "plan");
        cut.WaitForElement("[data-testid=tune-plan]", TimeSpan.FromSeconds(10));

        Assert.All(LlamaCppTuning.Dimensions, d => Assert.True(cut.Find($"[data-testid=step-{d}]").HasAttribute("checked"), d.ToString()));
        Assert.Empty(cut.FindAll("[data-testid=search-Quick]")); // no Quick preset for the small tune
        Assert.True(Pressed(cut, "Full"));
        Assert.Contains("whole small tune", cut.Find("[data-testid=search-description]").TextContent, StringComparison.Ordinal);
        Assert.Contains("No Quick search on llama.cpp, MLX or SGLang", cut.Find("[data-testid=search-no-quick]").TextContent, StringComparison.Ordinal); // missed.md 4.15
        int all = Candidates(cut);

        cut.ChangeAt($"[data-testid=step-{TuningDimension.Parallel}]", false);

        cut.WaitForAssertion(
            () => Assert.True(Candidates(cut) < all),
            TimeSpan.FromSeconds(5));
        Assert.False(cut.Find($"[data-testid=step-{TuningDimension.Parallel}]").HasAttribute("checked"));
        Assert.All(LlamaCppTuning.Dimensions.Where(d => d != TuningDimension.Parallel),
            d => Assert.True(cut.Find($"[data-testid=step-{d}]").HasAttribute("checked"), d.ToString()));
    }

    [Fact]
    public void CustomSearch_TicksEachValue_AndUntickingOneLeavesItOutOfItsStep()
    {
        var (ctx, _, _, _) = MakeContext(LlamaCppModel, MakeRun("run-1", MakeCandidate(0, CandidateOutcome.Accepted, LlamaCppModel)));
        using var _ = ctx;
        var cut = ctx.Render<ModelTune>(p => p.Add(x => x.Id, LlamaCppModel.Id));
        cut.WaitForElement("[data-testid=tune-runs]", TimeSpan.FromSeconds(10));
        Part(cut, "plan");
        cut.WaitForElement("[data-testid=tune-plan]", TimeSpan.FromSeconds(10));
        string values = $"[data-testid^=value-{TuningDimension.Parallel}-]";

        // A preset tries every value of its steps, so it offers none to untick.
        Assert.Empty(cut.FindAll("[data-testid^=value-]"));

        cut.ClickAt("[data-testid=search-Custom]");

        cut.WaitForAssertion(() => Assert.True(cut.FindAll(values).Count > 1), TimeSpan.FromSeconds(5));
        Assert.All(cut.FindAll(values), v => Assert.True(v.HasAttribute("checked")));
        Assert.Contains("steps and values ticked", cut.Find("[data-testid=search-description]").TextContent, StringComparison.Ordinal);
        int offered = cut.FindAll(values).Count;
        int all = Candidates(cut);
        string first = cut.FindAll(values)[0].GetAttribute("data-testid")!;

        cut.ChangeAt($"[data-testid='{first}']", false);

        cut.WaitForAssertion(
            () => Assert.Equal(all - 1, Candidates(cut)),
            TimeSpan.FromSeconds(5));
        // The unticked value stays on the page, so it can be ticked again.
        Assert.Equal(offered, cut.FindAll(values).Count);
        Assert.False(cut.Find($"[data-testid='{first}']").HasAttribute("checked"));
        Assert.Equal(offered - 1, cut.FindAll(values).Count(v => v.HasAttribute("checked")));
        Assert.True(cut.Find($"[data-testid=step-{TuningDimension.Parallel}]").HasAttribute("checked"));

        // Back on a preset every value runs again.
        cut.ClickAt("[data-testid=search-Full]");
        cut.WaitForAssertion(
            () => Assert.Equal(all, Candidates(cut)),
            TimeSpan.FromSeconds(5));
        Assert.Empty(cut.FindAll("[data-testid^=value-]"));
    }

    [Theory]
    [InlineData(RuntimeKind.Mlx)]
    [InlineData(RuntimeKind.Sglang)]
    [InlineData(RuntimeKind.Nim)]
    public async Task RuntimeTheSearchCannotChange_IsExplained_AndCanNeitherStartNorApply(RuntimeKind runtime)
    {
        var model = Baseline with { Runtime = runtime };
        var run = MakeRun("run-1", MakeCandidate(0, CandidateOutcome.Accepted, model), MakeCandidate(1, CandidateOutcome.Accepted, model with { MaxNumSeqs = 4 }));
        var (ctx, registry, _, _) = MakeContext(model, run);
        using var _ = ctx;

        var cut = ctx.Render<ModelTune>(p => p.Add(x => x.Id, model.Id));
        cut.WaitForElement("[data-testid=tune-unavailable]", TimeSpan.FromSeconds(10));
        Assert.Empty(cut.FindAll("[data-testid=start-tuning]"));
        Assert.Empty(cut.FindAll("[data-testid=tune-results]"));
        Assert.Empty(cut.FindAll("[data-testid=apply-best]"));
        Assert.Empty(cut.FindAll("[data-testid=tune-history]"));

        var jobs = ctx.Services.GetRequiredService<ModelJobService>();
        var ct = Xunit.TestContext.Current.CancellationToken;
        await Assert.ThrowsAsync<InvalidOperationException>(() => jobs.StartTuningAsync(model.Id, TuningGoal.InteractiveChat, ct: ct));
        await Assert.ThrowsAsync<InvalidOperationException>(() => jobs.ApplyTuningCandidateAsync(model.Id, run.Id, 1, ct));
        Assert.Equal(16, (await registry.GetAsync(model.Id, ct))!.MaxNumSeqs);
    }

    [Fact]
    public void ApplyButton_OnlyOnAcceptedRows()
    {
        var run = MakeRun("run-1",
            MakeCandidate(0, CandidateOutcome.Accepted, Baseline),
            MakeCandidate(1, CandidateOutcome.Rejected, Baseline with { MaxNumSeqs = 8 }),
            MakeCandidate(2, CandidateOutcome.Failed, Baseline with { MaxNumSeqs = 16 }),
            MakeCandidate(3, CandidateOutcome.Accepted, Tuned));
        var (ctx, _, _, _) = MakeContext(Baseline, run);
        using var _ = ctx;

        var cut = RenderReady(ctx, "qwen");

        // Candidate 0 (accepted, equals the saved definition) shows "Current", not Apply.
        Assert.NotNull(cut.Find("[data-testid=candidate-current-0]"));
        Assert.Empty(cut.FindAll("[data-testid=candidate-apply-0]"));

        // Candidate 3 (accepted, different from the saved definition) gets an Apply button.
        Assert.NotNull(cut.Find("[data-testid=candidate-apply-3]"));

        // Rejected and Failed rows get neither.
        Assert.Empty(cut.FindAll("[data-testid=candidate-apply-1]"));
        Assert.Empty(cut.FindAll("[data-testid=candidate-current-1]"));
        Assert.Empty(cut.FindAll("[data-testid=candidate-apply-2]"));
        Assert.Empty(cut.FindAll("[data-testid=candidate-current-2]"));
    }

    [Fact]
    public void CurrentBadge_IsDrivenBySettingsHash_NotByTheBaselineLabel()
    {
        // The saved definition already carries the tuned (non-baseline) settings, as if a previous run's
        // winner was applied earlier. The row labelled "Baseline" is therefore NOT current, and the
        // non-baseline row IS — proving the badge follows the settings/hash, not the "Baseline" label.
        var run = MakeRun("run-2",
            MakeCandidate(0, CandidateOutcome.Accepted, Baseline),
            MakeCandidate(1, CandidateOutcome.Accepted, Tuned));
        var (ctx, _, _, _) = MakeContext(Tuned, run);
        using var _ = ctx;

        var cut = RenderReady(ctx, "qwen");

        Assert.NotNull(cut.Find("[data-testid=candidate-apply-0]"));
        Assert.Empty(cut.FindAll("[data-testid=candidate-current-0]"));
        Assert.NotNull(cut.Find("[data-testid=candidate-current-1]"));
        Assert.Empty(cut.FindAll("[data-testid=candidate-apply-1]"));
    }

    [Fact]
    public async Task ClickingApply_AsksFirst_SavesNothing_UntilSaveIsChosen_ThenOnlyTheTunedFields()
    {
        var run = MakeRun("run-3",
            MakeCandidate(0, CandidateOutcome.Accepted, Baseline),
            MakeCandidate(1, CandidateOutcome.Accepted, Tuned));
        var (ctx, registry, cluster, _) = MakeContext(Baseline, run);
        using var _ = ctx;
        var cut = RenderReady(ctx, "qwen");
        var ct = Xunit.TestContext.Current.CancellationToken;

        cut.ClickAt("[data-testid=candidate-apply-1]");

        // changes.md 4.8, missed.md 4.11: the question comes first, with what changes; nothing is saved yet.
        cut.WaitForAssertion(() => Assert.Equal("true", cut.Find("[data-testid=apply-dialog]").GetAttribute("data-open")), TimeSpan.FromSeconds(5));
        Assert.Equal("Apply MTP × 1 to Qwen?", cut.Find("[data-testid=apply-dialog] h2").TextContent);
        var items = cut.FindAll("[data-testid=apply-changes] tbody tr").Select(tr => tr.TextContent).ToList();
        Assert.Contains(items, i => i.Contains("Speculative", StringComparison.Ordinal));
        Assert.Null((await registry.GetAsync("qwen", ct))!.Speculative);

        cut.ClickAt("[data-testid=apply-dialog-save-only]");

        cut.WaitForAssertion(() => Assert.Equal("false", cut.Find("[data-testid=apply-dialog]").GetAttribute("data-open")), TimeSpan.FromSeconds(5));
        var saved = await registry.GetAsync("qwen", ct);
        Assert.Equal(new SpeculativeDecoding("mtp", 2), saved!.Speculative);
        Assert.Equal(Baseline.MaxModelLen, saved.MaxModelLen);
        Assert.Equal(Baseline.MemoryBudgetGiB, saved.MemoryBudgetGiB);
        Assert.Empty(cluster.Restarts);
        Assert.Contains(ctx.Services.GetRequiredService<Toasts>().Entries,
            t => t.Outcome.Text == "Saved MTP × 1. Qwen keeps its current settings until it restarts.");
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=candidate-current-1]")), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task ClickingApply_ThenCancel_SavesNothing_AndRestartsNothing()
    {
        var run = MakeRun("run-3", MakeCandidate(0, CandidateOutcome.Accepted, Baseline), MakeCandidate(1, CandidateOutcome.Accepted, Tuned));
        var (ctx, registry, cluster, _) = MakeContext(Baseline, run);
        using var _ = ctx;
        var cut = RenderReady(ctx, "qwen");

        cut.ClickAt("[data-testid=candidate-apply-1]");
        cut.WaitForAssertion(() => Assert.Equal("true", cut.Find("[data-testid=apply-dialog]").GetAttribute("data-open")), TimeSpan.FromSeconds(5));
        cut.ClickAt("[data-testid=apply-dialog-cancel]");

        cut.WaitForAssertion(() => Assert.Equal("false", cut.Find("[data-testid=apply-dialog]").GetAttribute("data-open")), TimeSpan.FromSeconds(5));
        Assert.Null((await registry.GetAsync("qwen", Xunit.TestContext.Current.CancellationToken))!.Speculative);
        Assert.Empty(cluster.Restarts);
        Assert.Empty(ctx.Services.GetRequiredService<Toasts>().Entries);
    }

    [Fact]
    public async Task ApplyOnAStoppedModel_AsksOnce_WithOneSave_AndSaysItAppliesAtTheNextStart()
    {
        var run = MakeRun("run-3", MakeCandidate(0, CandidateOutcome.Accepted, Baseline), MakeCandidate(1, CandidateOutcome.Accepted, Tuned));
        var (ctx, registry, cluster, _) = MakeContext(Baseline, run);
        using var _ = ctx;
        await cluster.StopAsync("qwen", Xunit.TestContext.Current.CancellationToken);
        var cut = RenderReady(ctx, "qwen");

        cut.ClickAt("[data-testid=candidate-apply-1]");
        cut.WaitForAssertion(() => Assert.Equal("Save settings", cut.Find("[data-testid=apply-dialog-confirm]").TextContent.Trim()), TimeSpan.FromSeconds(5));
        Assert.Empty(cut.FindAll("[data-testid=apply-dialog-save-only]"));
        cut.ClickAt("[data-testid=apply-dialog-confirm]");

        cut.WaitForAssertion(() => Assert.Equal("false", cut.Find("[data-testid=apply-dialog]").GetAttribute("data-open")), TimeSpan.FromSeconds(5));
        Assert.Equal(new SpeculativeDecoding("mtp", 2), (await registry.GetAsync("qwen", Xunit.TestContext.Current.CancellationToken))!.Speculative);
        Assert.Empty(cluster.Restarts);
        Assert.Contains(ctx.Services.GetRequiredService<Toasts>().Entries, t => t.Outcome.Text == "Saved MTP × 1. It applies the next time Qwen starts.");
    }

    [Fact]
    public void GoalSelector_IsASelect_DescribedByTheGoalText_AndThePlanShowsItsScoring()
    {
        var run = MakeRun("run-1", MakeCandidate(0, CandidateOutcome.Accepted, Baseline));
        var (ctx, _, _, _) = MakeContext(Baseline, run);
        using var _ = ctx;
        var cut = RenderReady(ctx, "qwen");

        var select = cut.Find("[data-testid=goal-selector]");
        Assert.Equal("SELECT", select.TagName);
        Assert.Equal("goal-description", select.GetAttribute("aria-describedby"));
        Assert.Equal("tune", select.GetAttribute("data-tip")); // the one-time tip's host (tour.js)
        // The goals are the four generation workload presets (R2-5) for a chat model.
        Assert.Equal(4, select.QuerySelectorAll("option").Length);
        Assert.True(cut.Find("[data-testid=goal-InteractiveChat]").HasAttribute("selected"));
        Assert.Contains("One person chatting", cut.Find("[data-testid=goal-description]").TextContent, StringComparison.Ordinal);

        cut.ChangeAt("[data-testid=goal-selector]", "AgentsTools");
        Part(cut, "plan");

        cut.WaitForAssertion(() =>
        {
            Assert.True(cut.Find("[data-testid=goal-AgentsTools]").HasAttribute("selected"));
            Assert.Contains("tool calls", cut.Find("[data-testid=goal-description]").TextContent, StringComparison.Ordinal);
            Assert.Contains("shared-prefix TTFT", cut.Find("[data-testid=goal-scoring]").TextContent, StringComparison.Ordinal);
            Assert.Contains("tool calls 100 % valid", cut.Find("[data-testid=goal-scoring]").TextContent, StringComparison.Ordinal);
        }, TimeSpan.FromSeconds(5));
        Assert.Equal("tune", cut.Find("[data-testid=start-tuning]").GetAttribute("data-shortcut"));
    }

    [Fact]
    public void CandidateTable_PutsTheUnitUnderEachColumnName_EveryFigureHasAColumn_AndALegendFollows()
    {
        var run = MakeRun("run-1", MakeCandidate(0, CandidateOutcome.Accepted, Baseline));
        var (ctx, _, _, _) = MakeContext(Baseline, run);
        using var _ = ctx;
        var cut = RenderReady(ctx, "qwen");

        // MB-02, changes.md 4.5: first token p95 and Answers are columns at every width; units sit under the names.
        Assert.Equal(["Candidatewhat it varies", "1 clienttok/s", "16 clientstotal tok/s", "First tokenp95 s, N = 16", "Answerscorrect", "Score× baseline", "Outcome", "Apply"],
            cut.FindAll("[data-testid=tune-results] thead th").Select(th => th.TextContent).ToArray());
        Assert.Contains("N = concurrent streaming requests", cut.Find("[data-testid=tune-legend]").TextContent, StringComparison.Ordinal);
        Assert.Contains("× baseline on the goal's weights", cut.Find("[data-testid=tune-legend]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void FailureReasons_AreAFewWordsInResult_TheCauseInScoresAndNotes_AndTheFullOutputBehindDetails()
    {
        const string raw = "Traceback (most recent call last):\n  File \"vllm/engine.py\", line 12\nRuntimeError: CUDA error: out of memory";
        var failed = MakeCandidate(1, CandidateOutcome.Failed, Baseline with { MaxNumSeqs = 8 }) with { Reason = raw };
        var rejected = MakeCandidate(2, CandidateOutcome.Rejected, Baseline with { MaxNumSeqs = 16 }) with { Reason = "Answered 6/8, below the baseline's 8/8." };
        var run = MakeRun("run-1", MakeCandidate(0, CandidateOutcome.Accepted, Baseline), failed, rejected);
        var (ctx, _, _, _) = MakeContext(Baseline, run);
        using var _ = ctx;
        var cut = RenderReady(ctx, "qwen");

        Assert.Equal("RuntimeError: CUDA error: out of memory", cut.Find("[data-testid=candidate-brief-1]").TextContent);
        Assert.Contains("c-bad", cut.Find("[data-testid=candidate-1]").ClassName, StringComparison.Ordinal);

        Part(cut, "notes");
        var reason = cut.Find("[data-testid=candidate-reason-1]");
        Assert.Equal("RuntimeError: CUDA error: out of memory", cut.Find("[data-testid=candidate-reason-summary-1]").TextContent);
        Assert.Equal("Full output", reason.QuerySelector("details summary")!.TextContent);
        Assert.Contains("Traceback", reason.QuerySelector("details pre")!.TextContent, StringComparison.Ordinal);

        // A short reason stays inline with no disclosure.
        var shortReason = cut.Find("[data-testid=candidate-reason-2]");
        Assert.Null(shortReason.QuerySelector("details"));
        Assert.Contains("below the baseline", shortReason.TextContent, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("did not clear the guardrail", "did not clear the guardrail")]
    [InlineData("Tool-call check failed: No tool call; replied: this is a fake answer from the runtime", "Tool-call check failed: No tool call")]
    [InlineData("A reason that runs on for longer than sixty characters without any break at all here", "A reason that runs on for longer than sixty characters with…")]
    public void Brief_KeepsTheFirstClause_AtMostSixtyCharacters(string reason, string expected) =>
        Assert.Equal(expected, ModelTune.Brief(reason));

    [Theory]
    [InlineData("Decode up to 8 requests together. Tradeoff: a middle ground.", "Decode up to 8 requests together.")]
    [InlineData("Measure the saved settings as the reference.", "Measure the saved settings as the reference.")]
    public void WithoutTradeoff_LeavesTheTradeoffToTheStepsRow(string description, string expected) =>
        Assert.Equal(expected, ModelTune.WithoutTradeoff(description));

    [Theory]
    [InlineData("did not clear the guardrail", "did not clear the guardrail")]
    [InlineData("line one\nValueError: bad value", "ValueError: bad value")]
    public void ShortReason_PicksTheCause(string reason, string expected) =>
        Assert.Equal(expected, ModelTune.ShortReason(reason));

    [Fact]
    public async Task CandidatesAndPastRuns_ArePaged_WithSeparateUrlKeys()
    {
        var candidates = Enumerable.Range(0, 30)
            .Select(i => MakeCandidate(i, CandidateOutcome.Accepted, Baseline with { MaxNumSeqs = 4 + i }))
            .ToArray();
        var (ctx, _, _, store) = MakeContext(Baseline, MakeRun("run-00", candidates));
        using var _ = ctx;
        for (int i = 1; i < 30; i++)
        {
            await store.SaveTuningAsync(MakeRun($"run-{i:00}", MakeCandidate(0, CandidateOutcome.Accepted, Baseline)), Xunit.TestContext.Current.CancellationToken);
        }

        var nav = ctx.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();
        var cut = RenderReady(ctx, "qwen");
        Part(cut, "history");

        Assert.Equal(6, cut.FindAll("[data-testid=tune-history] tbody tr").Count);
        Assert.Equal("1–6 of 30 runs", cut.Find("[data-testid=tune-history-pager-range]").TextContent);

        cut.ClickAt("[data-testid=tune-history-pager-next]");
        cut.WaitForAssertion(() => Assert.Contains("runs-page=2", nav.Uri, StringComparison.Ordinal), TimeSpan.FromSeconds(5));
        Assert.DoesNotContain("cand-page", nav.Uri, StringComparison.Ordinal);
    }

    [Fact]
    public void Candidates_ArePaged_InTheSelectedRun()
    {
        var candidates = Enumerable.Range(0, 30)
            .Select(i => MakeCandidate(i, CandidateOutcome.Accepted, Baseline with { MaxNumSeqs = 4 + i }))
            .ToArray();
        var (ctx, _, _, _) = MakeContext(Baseline, MakeRun("run-1", candidates));
        using var _ = ctx;

        var cut = RenderReady(ctx, "qwen");

        Assert.Equal(6, cut.FindAll("[data-testid=tune-results] tbody tr").Count);
        Assert.Equal("1–6 of 30 candidates", cut.Find("[data-testid=tune-results-pager-range]").TextContent);
        cut.ClickAt("[data-testid=tune-results-pager-next]");
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=candidate-6]")), TimeSpan.FromSeconds(5));
        Assert.Equal(6, cut.FindAll("[data-testid=tune-results] tbody tr").Count);
    }

    // ------------------------------------------------------------ search presets and descriptions (D1/D2)

    [Fact]
    public void SearchSelector_DefaultsToQuick_ListsPhasesWithDescriptions_AndFullTicksEveryStep()
    {
        var run = MakeRun("run-1", MakeCandidate(0, CandidateOutcome.Accepted, Baseline));
        var (ctx, _, _, _) = MakeContext(Baseline, run);
        using var _ = ctx;
        var cut = RenderReady(ctx, "qwen");
        Part(cut, "plan");

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=tune-plan]")), TimeSpan.FromSeconds(5));
        Assert.True(Pressed(cut, "Quick"));
        Assert.True(cut.Find("[data-testid=step-MaxNumSeqs]").HasAttribute("checked"));
        Assert.True(cut.Find("[data-testid=step-SpeculativeDecoding]").HasAttribute("checked"));
        Assert.False(cut.Find("[data-testid=step-KvCacheDtype]").HasAttribute("checked"));
        Assert.Contains("Quick", cut.Find("[data-testid=search-description]").TextContent, StringComparison.Ordinal);
        Assert.Contains(cut.FindAll("[data-testid^=plan-phase-]"), p => p.TextContent.Contains("Phase 2 · Concurrency", StringComparison.Ordinal));
        Assert.Contains(cut.FindAll("[data-testid^=step-desc-]"), d => d.TextContent.Contains("Tradeoff:", StringComparison.Ordinal));
        Assert.Contains("reference", cut.Find("[data-testid=preview-candidate-0]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Decode up to", cut.Find("[data-testid=tune-candidate-list]").TextContent, StringComparison.Ordinal);

        cut.ClickAt("[data-testid=search-Full]");

        cut.WaitForAssertion(() =>
        {
            Assert.True(Pressed(cut, "Full"));
            Assert.All(SearchPlanner.Full, d => Assert.True(cut.Find($"[data-testid=step-{d}]").HasAttribute("checked"), d.ToString()));
            Assert.Contains("every phase", cut.Find("[data-testid=search-description]").TextContent, StringComparison.Ordinal);
        }, TimeSpan.FromSeconds(5));

        cut.ChangeAt("[data-testid=step-AsyncScheduling]", false);
        cut.WaitForAssertion(() => Assert.True(Pressed(cut, "Custom")), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void SearchCustom_IsARealChoice_KeepsTheTicks_AndSurvivesAReload()
    {
        var run = MakeRun("run-1", MakeCandidate(0, CandidateOutcome.Accepted, Baseline));
        var (ctx, _, _, _) = MakeContext(Baseline, run);
        using var _ = ctx;
        var cut = RenderReady(ctx, "qwen");
        Part(cut, "plan");
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=tune-plan]")), TimeSpan.FromSeconds(5));
        string quickCount = cut.Find("[data-testid=tune-candidates] .c-num").TextContent;
        var quickTicks = SearchPlanner.Full.Where(d => cut.Find($"[data-testid=step-{d}]").HasAttribute("checked")).ToList();

        Assert.False(cut.Find("[data-testid=search-Custom]").HasAttribute("disabled"));
        cut.ClickAt("[data-testid=search-Custom]");

        cut.WaitForAssertion(() =>
        {
            Assert.True(Pressed(cut, "Custom"));
            Assert.False(Pressed(cut, "Quick"));
            Assert.StartsWith("Custom:", cut.Find("[data-testid=search-description]").TextContent, StringComparison.Ordinal);
        }, TimeSpan.FromSeconds(5));
        // The ticks are kept, and stay editable.
        Assert.Equal(quickTicks, SearchPlanner.Full.Where(d => cut.Find($"[data-testid=step-{d}]").HasAttribute("checked")).ToList());
        Assert.All(SearchPlanner.Full, d => Assert.False(cut.Find($"[data-testid=step-{d}]").HasAttribute("disabled")));
        Assert.Equal(quickCount, cut.Find("[data-testid=tune-candidates] .c-num").TextContent);

        // Adding a step updates the candidate count, and the plan stays Custom.
        cut.ChangeAt("[data-testid=step-MaxNumBatchedTokens]", true);
        cut.WaitForAssertion(() =>
        {
            Assert.True(cut.Find("[data-testid=step-MaxNumBatchedTokens]").HasAttribute("checked"));
            Assert.NotEqual(quickCount, cut.Find("[data-testid=tune-candidates] .c-num").TextContent);
            Assert.True(Pressed(cut, "Custom"));
        }, TimeSpan.FromSeconds(5));

        // Unticking it again matches Quick's steps, but a hand-made plan stays Custom.
        cut.ChangeAt("[data-testid=step-MaxNumBatchedTokens]", false);
        cut.WaitForAssertion(() =>
        {
            Assert.Equal(quickCount, cut.Find("[data-testid=tune-candidates] .c-num").TextContent);
            Assert.True(Pressed(cut, "Custom"));
        }, TimeSpan.FromSeconds(5));

        // Choosing Quick again resets to its preset.
        cut.ClickAt("[data-testid=search-Quick]");
        cut.WaitForAssertion(() => Assert.True(Pressed(cut, "Quick")), TimeSpan.FromSeconds(5));
        Assert.False(Pressed(cut, "Custom"));
    }

    [Fact]
    public void TickingAStep_UnderQuick_SwitchesToCustom()
    {
        var run = MakeRun("run-1", MakeCandidate(0, CandidateOutcome.Accepted, Baseline));
        var (ctx, _, _, _) = MakeContext(Baseline, run);
        using var _ = ctx;
        var cut = RenderReady(ctx, "qwen");
        Part(cut, "plan");
        cut.WaitForAssertion(() => Assert.True(Pressed(cut, "Quick")), TimeSpan.FromSeconds(5));

        cut.ChangeAt("[data-testid=step-KvCacheDtype]", true);

        cut.WaitForAssertion(() =>
        {
            Assert.True(Pressed(cut, "Custom"));
            Assert.True(cut.Find("[data-testid=step-KvCacheDtype]").HasAttribute("checked"));
            Assert.True(cut.Find("[data-testid=step-MaxNumSeqs]").HasAttribute("checked"));
        }, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void ResultRows_ShowTheDescription_EffectiveConfig_AndRuntimeNotes()
    {
        var described = MakeCandidate(1, CandidateOutcome.Accepted, Tuned) with
        {
            Description = "Let the model's MTP layers draft 2 tokens per step. Tradeoff: shallow drafts gain less.",
            EffectiveConfig = "MTP × 2 · graphs FULL_AND_PIECEWISE · seqs 16",
            RuntimeNotes = ["CUDA graph mode: requested FULL_AND_PIECEWISE → ran PIECEWISE"],
            KvPool = "KV pool 507k tokens = 7.7 concurrent requests at 65,536 max model len",
        };
        var run = MakeRun("run-1", MakeCandidate(0, CandidateOutcome.Accepted, Baseline), described);
        var (ctx, _, _, _) = MakeContext(Baseline, run);
        using var _ = ctx;
        var cut = RenderReady(ctx, "qwen");
        Part(cut, "notes");

        Assert.Contains("draft 2 tokens", cut.Find("[data-testid=candidate-desc-1]").TextContent, StringComparison.Ordinal);
        Assert.Equal("MTP × 2 · graphs FULL_AND_PIECEWISE · seqs 16", cut.Find("[data-testid=candidate-effective-1]").TextContent);
        Assert.Contains("ran PIECEWISE", cut.Find("[data-testid=candidate-runtime-1]").TextContent, StringComparison.Ordinal);
        Assert.Equal("KV pool 507k tokens = 7.7 concurrent requests at 65,536 max model len", cut.Find("[data-testid=candidate-kv-1]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=candidate-runtime-0]"));
        Assert.Empty(cut.FindAll("[data-testid=candidate-kv-0]"));
    }

    [Fact]
    public void ProgressPanel_ShowsWhatTheCurrentCandidateTriesToAchieve()
    {
        using var ctx = new Bunit.BunitContext();
        var job = new JobSnapshot("j", JobKind.Tuning, "qwen", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(30), "Starting MTP × 3",
            0, 0, "MTP × 3 · FULL_AND_PIECEWISE", 4, 10, [], TuningGoal.InteractiveChat, false, "Let the model's MTP layers draft 3 tokens per step.");

        var cut = ctx.Render<MirbadLLM.Web.Components.Ui.JobProgressPanel>(p => p.Add(x => x.Job, job));

        Assert.Contains("draft 3 tokens", cut.Find("[data-testid=job-candidate-description]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePlanIsOnThePage_BeforeAnythingStarts_AndNothingIsCollapsed()
    {
        var run = MakeRun("run-1", MakeCandidate(0, CandidateOutcome.Accepted, Baseline));
        var (ctx, _, _, _) = MakeContext(Baseline, run);
        using var _ = ctx;
        var cut = RenderReady(ctx, "qwen");

        // BT-03, changes.md 4.7: the form states the plan, the candidates and the time, in view.
        var form = cut.Find("[data-testid=tune-start]");
        Assert.Empty(form.QuerySelectorAll("details"));
        Assert.StartsWith("baseline, then 2 of", cut.Find("[data-testid=tune-plan-summary]").TextContent.Trim(), StringComparison.Ordinal);
        Assert.Contains("if the baseline stays best", cut.Find("[data-testid=tune-candidates]").TextContent, StringComparison.Ordinal);
        Assert.StartsWith("about", cut.Find("[data-testid=tune-cost-value]").TextContent, StringComparison.Ordinal);
        Assert.Equal("measured on the running model, no restart", cut.Find("[data-testid=tune-baseline]").TextContent.Trim());
        Assert.Equal("dialog", cut.Find("[data-testid=start-tuning]").GetAttribute("aria-haspopup"));

        // The Plan part lists every step and the candidates in order, with no disclosure; its count is the candidates.
        Part(cut, "plan");
        Assert.Empty(cut.Find("[data-testid=tune-part-plan]").QuerySelectorAll("details"));
        Assert.NotNull(cut.Find("[data-testid=plan-baseline]"));
        Assert.Equal(cut.FindAll("[data-testid^=preview-candidate-]").Count.ToString(CultureInfo.InvariantCulture),
            cut.Find("[data-testid=tune-parts-tab-plan-count]").TextContent);
    }

    [Fact]
    public void Plan_CombinedStepTitleLeadsItsRow_AndNoStepRepeatsItsPhaseLine()
    {
        var run = MakeRun("run-1", MakeCandidate(0, CandidateOutcome.Accepted, Baseline));
        var (ctx, _, _, _) = MakeContext(Baseline, run);
        using var _ = ctx;
        var cut = RenderReady(ctx, "qwen");
        Part(cut, "plan");
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=tune-plan]")), TimeSpan.FromSeconds(5));

        // "KV cache × prefix caching" heads its own row, ahead of the two dimensions it ticks, not under one of them.
        var combined = cut.FindAll("[data-testid=tune-plan] tr.c-tu-multi");
        Assert.NotEmpty(combined);
        foreach (var row in combined)
        {
            var title = row.QuerySelector(".c-tu-title")!;
            Assert.Contains("×", title.TextContent, StringComparison.Ordinal);
            Assert.Null(title.Closest("label"));
            Assert.Equal(2, row.QuerySelectorAll("label input[type=checkbox]").Length);
        }

        // A phase's line is printed once, on the phase row: no step under it repeats it.
        foreach (string phase in TuningDescriptions.Phases)
        {
            string text = TuningDescriptions.Phase(phase).Text;
            Assert.DoesNotContain(cut.FindAll("[data-testid^=step-desc-]"), d => d.TextContent == text);
        }

        Assert.Single(cut.FindAll("[data-testid^=plan-phase-]"), p => p.TextContent.Contains(TuningDescriptions.PhaseRefinement, StringComparison.Ordinal));
    }
}
