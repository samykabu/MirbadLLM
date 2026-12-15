using System.Runtime.CompilerServices;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.UnitTests.Benchmarking.Fakes;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;
using MirbadLLM.Web.Components.Widgets;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The Overview of a model in option C (screens "model" and "model-failed"): every state of the Live card, the
/// Configuration rows, Last benchmark and Tuning, the failed form, the capability table and the charts. Move and
/// Unplace on the Overview are in <see cref="PlacementEditorTests"/>, where the cluster of several nodes is.
/// </summary>
public sealed partial class ModelWorkspaceTests
{
    private static ModelKpis Kpis(ModelMetrics load, LatencyStats? firstToken = null, double? prefixHit = null) =>
        new(load, 12, firstToken, null, null, null, prefixHit, null, 0, new Dictionary<string, double>(), 0);

    private static IRenderedComponent<ModelOverview> Overview(BunitContext ctx, string id = "alpha") =>
        ctx.Render<ModelOverview>(p => p.Add(x => x.Id, id));

    // ------------------------------------------------------------------ the Live card, state by state

    [Fact]
    public void Overview_Starting_SaysWhatTheRuntimeUsuallyTakes_TheLastMeasuredStart_AndLinksTheLog()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Starting, Since: DateTimeOffset.UtcNow.AddSeconds(-20)));
        using var ctx = MakeContext(runtime, Alpha);
        var starts = new StartupTimeTracker();
        starts.Record("alpha", TimeSpan.FromSeconds(95));
        ctx.Services.AddSingleton(starts);

        var cut = Overview(ctx);

        string text = cut.Find("[data-testid=overview-starting]").TextContent;
        Assert.Contains("Loading weights and compiling kernels", text, StringComparison.Ordinal);
        Assert.Contains("vLLM usually takes 2–5 min.", text, StringComparison.Ordinal);
        Assert.Contains("The last start of this model took 1:35.", text, StringComparison.Ordinal);
        Assert.Equal("models/alpha/logs", cut.Find("[data-testid=overview-follow-log]").GetAttribute("href"));
        Assert.Empty(cut.FindAll("[data-testid=overview-kpis]")); // no figure of a model that does not serve yet
        Assert.Empty(cut.FindAll("[data-testid=overview-window]"));
    }

    [Fact]
    public void Overview_Starting_WithoutAMeasuredStart_SaysSo_AndInventsNoTime()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Starting));
        using var ctx = MakeContext(runtime, Alpha with { Runtime = RuntimeKind.LlamaCpp });

        var cut = Overview(ctx);

        string text = cut.Find("[data-testid=overview-starting]").TextContent;
        Assert.Contains("Loading the model", text, StringComparison.Ordinal);
        Assert.Contains("llama.cpp models usually start in seconds.", text, StringComparison.Ordinal);
        Assert.Contains("No start of this model has been measured yet.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Overview_Stopping_SaysWhatReturns_AndStopped_SaysWhereToStart()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Stopping, Since: DateTimeOffset.UtcNow));
        using var ctx = MakeContext(runtime, Alpha);

        var cut = Overview(ctx);

        Assert.Contains("24.0 GiB of budget returns when it reads Stopped.", cut.Find("[data-testid=overview-stopping]").TextContent, StringComparison.Ordinal);

        runtime.SetStatus(new ModelStatus("alpha", ModelState.Stopped));
        using var stopped = MakeContext(runtime, Alpha);
        var second = Overview(stopped);

        Assert.Contains("Start it from the header.", second.Find("[data-testid=overview-stopped]").TextContent, StringComparison.Ordinal);
        Assert.Equal("Router, since the controller started: no request for this model.", second.Find("[data-testid=overview-router]").TextContent);
    }

    [Fact]
    public void Overview_StateNotRead_SaysSo_AndReadsAgainOnTheButton()
    {
        var runtime = new UnreadableRuntime();
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelRegistry>(new FakeModelRegistry([Alpha]));
        ctx.Services.AddSingleton<IModelRuntime>(runtime);

        var cut = Overview(ctx);

        Assert.Contains("The runtime did not answer", cut.Find("[data-testid=overview-not-read]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=overview-stopped]")); // an unread state is never shown as Stopped

        runtime.Answer = [new ModelStatus("alpha", ModelState.Stopped)];
        cut.Find("[data-testid=overview-read-again]").Click();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=overview-stopped]")), Wait);
        Assert.Empty(cut.FindAll("[data-testid=overview-not-read]"));
    }

    [Fact]
    public void Overview_QueuedStart_NamesTheModelItWaitsFor_AndIsCancelledOnThePage()
    {
        var alpha = new ModelDefinition { Id = "alpha", ServedName = "Alpha-9B", ModelPath = "a", MemoryBudgetGiB = 24, Placement = new ModelPlacement("node-a") };
        var beta = new ModelDefinition { Id = "beta", ServedName = "Beta-4B", ModelPath = "b", MemoryBudgetGiB = 8, Placement = new ModelPlacement("node-a") };
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("beta", ModelState.Starting, Since: DateTimeOffset.UtcNow));
        using var ctx = MakeContext(runtime, alpha, beta);
        using var host = new HostBuilder().Build();
        ctx.Services.AddSingleton(sp => new ModelStartService(sp.GetRequiredService<IModelRegistry>(), runtime,
            host.Services.GetRequiredService<IHostApplicationLifetime>()));
        var cut = Overview(ctx);
        foreach (var lifecycle in cut.FindComponents<ModelLifecycle>())
        {
            lifecycle.Instance.AnswerWait = TimeSpan.FromMilliseconds(50);
        }

        cut.Find("[data-testid=header-start]").Click();
        cut.WaitForAssertion(() => Assert.Equal("Queue start", cut.Find("[data-testid=ask-start-dialog-confirm]").TextContent.Trim()), Wait);
        cut.Find("[data-testid=ask-start-dialog-confirm]").Click();

        cut.WaitForAssertion(() => Assert.Contains("Start queued behind Beta-4B", cut.Find("[data-testid=overview-queued]").TextContent, StringComparison.Ordinal), Wait);

        cut.Find("[data-testid=overview-cancel-start]").Click();

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=overview-queued]")), Wait);
        Assert.NotNull(cut.Find("[data-testid=overview-stopped]"));
        Assert.Empty(runtime.StartCalls);
    }

    [Fact]
    public void Overview_ModelOnNoNode_SaysSo_AndWithoutMoves_SendsToSettings()
    {
        using var ctx = MakeContext(new FakeModelRuntime(), Alpha); // Alpha has no placement
        ctx.Services.AddSingleton<INodeRegistry>(new ListOnlyNodeRegistry(
            ListOnlyNodeRegistry.Node("node-a") with { DisplayName = "node-a", Approved = true },
            ListOnlyNodeRegistry.Node("node-b") with { DisplayName = "node-b", Approved = true }));

        var cut = Overview(ctx);

        var unplaced = cut.Find("[data-testid=overview-unplaced]");
        Assert.Contains("On no node, so it can't start or serve", unplaced.TextContent, StringComparison.Ordinal);
        Assert.Equal(ObjectLinks.ModelSettings("alpha"), unplaced.QuerySelector("a")!.GetAttribute("href"));
        Assert.Empty(cut.FindAll("[data-testid=overview-place]")); // no MoveService on this master
        Assert.Equal("Not placed", cut.Find("[data-testid=overview-node]").TextContent.Trim());
        Assert.Contains("none: not placed", cut.Find("[data-testid=overview-gpus]").TextContent, StringComparison.Ordinal);
        Assert.NotNull(cut.Find("[data-testid=overview-placement-none]"));
        Assert.Contains("Moves are not available on this master", cut.Find("[data-testid=overview-no-moves]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=overview-move]"));
    }

    // ------------------------------------------------------------------ live figures

    [Fact]
    public void Overview_Ready_ShowsFirstTokenAndFailedShare_AndTheFooterRepeatsNoFigure()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Ready));
        using var ctx = MakeContext(runtime, Alpha);
        ctx.Services.AddSingleton<IMetricsHistory>(new FakeMetricsHistory
        {
            LatestKpis = new Dictionary<string, ModelKpis>
            {
                ["alpha"] = Kpis(new ModelMetrics(3, 1, 0.5, 42.5, 900), new LatencyStats(0.2, 0.4), prefixHit: 0.75),
            },
        });
        ctx.Services.AddSingleton<IRouterStats>(new FakeRouterStats([new RouterModelStats("Alpha-9B", 50, 2, 3)]));

        var cut = Overview(ctx);

        var first = UiFormat.Latency(0.4);
        Assert.Equal(first.Value, cut.Find("[data-testid=overview-ttft-value]").TextContent);
        Assert.Contains($"p50 {UiFormat.LatencyText(0.2)}", cut.Find("[data-testid=overview-ttft]").TextContent, StringComparison.Ordinal);
        Assert.Equal("4", cut.Find("[data-testid=overview-failed-value]").TextContent);
        Assert.Contains("2 of 50", cut.Find("[data-testid=overview-failed]").TextContent, StringComparison.Ordinal);
        Assert.Contains("run / wait · of 8", cut.Find("[data-testid=overview-running-waiting]").TextContent, StringComparison.Ordinal);
        Assert.Contains("prefix hit", cut.Find("[data-testid=overview-kv]").TextContent, StringComparison.Ordinal);
        // The footer says where the Failed count comes from and what the router has in flight; it repeats neither figure of the tile.
        string footer = cut.Find("[data-testid=overview-router]").TextContent;
        Assert.Contains("3 in flight at the router", footer, StringComparison.Ordinal);
        Assert.DoesNotContain("50", footer, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=overview-progress]"));
    }

    [Fact]
    public void Overview_Ready_WithoutARequestOrAFinishedOne_ShowsDashes_NotZeros()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Ready));
        using var ctx = MakeContext(runtime, Alpha);
        ctx.Services.AddSingleton<IMetricsHistory>(new FakeMetricsHistory
        {
            LatestKpis = new Dictionary<string, ModelKpis> { ["alpha"] = Kpis(new ModelMetrics(0, 0, 0, 0, 0)) },
        });

        var cut = Overview(ctx);

        Assert.Equal("—", cut.Find("[data-testid=overview-ttft-value]").TextContent);
        Assert.Contains("none finished", cut.Find("[data-testid=overview-ttft]").TextContent, StringComparison.Ordinal);
        Assert.Equal("—", cut.Find("[data-testid=overview-failed-value]").TextContent);
        Assert.Contains("no request yet", cut.Find("[data-testid=overview-failed]").TextContent, StringComparison.Ordinal);
        Assert.Equal("nothing finished", cut.Find("[data-testid=overview-chart-ttft-empty]").TextContent);
    }

    [Fact]
    public void Overview_Mlx_SaysWhyTheFiguresAreEmpty()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Ready));
        using var ctx = MakeContext(runtime, Alpha with { Runtime = RuntimeKind.Mlx });

        var cut = Overview(ctx);

        Assert.Contains("mlx_lm.server has no metrics endpoint", cut.Find("[data-testid=overview-no-metrics]").TextContent, StringComparison.Ordinal);
        Assert.Equal("—", cut.Find("[data-testid=overview-tok-s-value]").TextContent);
        Assert.Equal("not reported", cut.Find("[data-testid=overview-chart-kv-empty]").TextContent);
    }

    [Fact]
    public void Overview_ChartWindow_IsChosenOnTheCard_AndTheChartsFollowIt()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Ready));
        using var ctx = MakeContext(runtime, Alpha);
        var now = DateTimeOffset.UtcNow;
        var history = new FakeMetricsHistory();
        history.ModelSamplesById["alpha"] =
        [
            new ModelSample(now.AddMinutes(-2), Kpis(new ModelMetrics(1, 0, 0.2, 30, 100))),
            new ModelSample(now.AddMinutes(-1), Kpis(new ModelMetrics(1, 0, 0.3, 180, 100))),
        ];
        ctx.Services.AddSingleton<IMetricsHistory>(history);

        var cut = Overview(ctx);

        Assert.Equal("true", cut.Find("[data-testid=overview-window-15]").GetAttribute("aria-pressed"));
        var speed = cut.Find("[data-testid=overview-chart-speed]");
        Assert.Contains("−15 min", speed.TextContent, StringComparison.Ordinal);
        Assert.Equal("200", speed.QuerySelector(".c-ax span")!.TextContent); // a round number above the highest sample
        Assert.Contains("between 30 and 180 tokens per second over 15 minutes", speed.QuerySelector("svg")!.GetAttribute("aria-label"), StringComparison.Ordinal);
        Assert.Equal("100", cut.Find("[data-testid=overview-chart-kv]").QuerySelector(".c-ax span")!.TextContent); // a percentage ends at 100

        cut.Find("[data-testid=overview-window-60]").Click();

        Assert.Equal("true", cut.Find("[data-testid=overview-window-60]").GetAttribute("aria-pressed"));
        Assert.Equal("false", cut.Find("[data-testid=overview-window-15]").GetAttribute("aria-pressed"));
        Assert.Contains("−60 min", cut.Find("[data-testid=overview-chart-speed]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Overview_StalledModel_SaysSoOnThePage_WithRestartAndTheLog()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Ready));
        using var ctx = MakeContext(runtime, Alpha);
        var now = DateTimeOffset.UtcNow;
        var history = new FakeMetricsHistory { LatestKpis = new Dictionary<string, ModelKpis> { ["alpha"] = Kpis(new ModelMetrics(5, 0, 0.4, 0, 0)) } };
        history.ModelSamplesById["alpha"] = [.. Enumerable.Range(0, 6).Select(i => new ModelSample(now.AddMinutes(-5).AddSeconds(5 + (i * 58)), Kpis(new ModelMetrics(5, 0, 0.4, 0, 0))))];
        ctx.Services.AddSingleton<IMetricsHistory>(history);

        var cut = Overview(ctx);

        var notice = cut.Find("[data-testid=overview-progress]");
        Assert.Contains("Stalled: 5 requests running and no tokens for 5 min", notice.TextContent, StringComparison.Ordinal);
        Assert.Contains("Only a restart helps.", notice.TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("Stop and start it.", notice.TextContent, StringComparison.Ordinal); // the button beside it says what to do
        Assert.Equal("dialog", cut.Find("[data-testid=overview-progress-restart]").GetAttribute("aria-haspopup"));
        Assert.Equal("models/alpha/logs", cut.Find("[data-testid=overview-progress-log]").GetAttribute("href"));

        cut.Find("[data-testid=overview-progress-restart]").Click();

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("dialog[open], dialog[data-open=true]")), Wait);
    }

    // ------------------------------------------------------------------ Configuration

    [Fact]
    public void Overview_Configuration_ShowsSourceOnDemandTagsAndTheRuntimesOwnRows()
    {
        var model = Alpha with
        {
            Sources = [new ModelSource("org/alpha-9b", "Alpha-9B", "main")],
            Quantization = "AWQ",
            StartOnRequest = true,
            IdleStopMinutes = 30,
            Tags = ["coding", "team-a"],
            Image = "registry.local/vllm:1.2",
            ToolCallParser = "hermes",
        };
        using var ctx = MakeContext(new FakeModelRuntime(), model);

        var cut = Overview(ctx);

        Assert.Equal("org/alpha-9b @ main · AWQ", cut.Find("[data-testid=overview-source]").TextContent);
        Assert.Equal("Starts on request · stops after 30 min idle", cut.Find("[data-testid=overview-on-demand]").TextContent);
        Assert.Equal(["coding", "team-a"], cut.Find("[data-testid=overview-tags]").QuerySelectorAll(".c-tag").Select(t => t.TextContent));
        Assert.Contains("vLLM · image registry.local/vllm:1.2", cut.Find("[data-testid=overview-runtime]").TextContent, StringComparison.Ordinal);
        Assert.Contains("8 requests", cut.Find("[data-testid=overview-at-once]").TextContent, StringComparison.Ordinal);
        Assert.Contains("hermes", cut.Find("[data-testid=overview-config]").TextContent, StringComparison.Ordinal);
        Assert.Equal(ObjectLinks.ModelSettings("alpha"), cut.Find("[data-testid=overview-change]").GetAttribute("href"));
        Assert.Equal("No saved change waits for a restart.", cut.Find("[data-testid=overview-pending]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=overview-apply]"));
    }

    [Fact]
    public void Overview_Configuration_OfAContainerRuntime_ShowsItsImageAndExtraArgs_AndNoVllmRow()
    {
        var model = Alpha with
        {
            Runtime = RuntimeKind.Sglang,
            Container = new ContainerRuntimeSettings { Image = "lmsysorg/sglang:v0.5", ExtraArgs = ["--tp", "2"] },
        };
        using var ctx = MakeContext(new FakeModelRuntime(), model);

        var cut = Overview(ctx);

        Assert.Equal("lmsysorg/sglang:v0.5", cut.Find("[data-testid=overview-image]").TextContent);
        Assert.Equal("--tp 2", cut.Find("[data-testid=overview-extra-args]").TextContent);
        Assert.Equal("SGLang", cut.Find("[data-testid=overview-runtime]").TextContent.Trim());
        Assert.Empty(cut.FindAll("[data-testid=overview-at-once]"));
    }

    [Fact]
    public void Overview_RestartPending_NamesTheSettingsThatWait_AndAppliesThroughTheSharedDialog()
    {
        var launched = Alpha with { MaxNumSeqs = 4 };
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Ready, RestartPending: true));
        using var ctx = MakeContext(runtime, Alpha);
        ctx.Services.AddSingleton<IModelLauncher>(new FakeCluster().Running(launched));

        var cut = Overview(ctx);

        string pending = cut.Find("[data-testid=overview-pending]").TextContent;
        Assert.Contains("1 change waits:", pending, StringComparison.Ordinal);
        Assert.Contains(SettingChanges.AllRestartNeeded(launched, Alpha).Single().Label, pending, StringComparison.Ordinal);
        Assert.Equal("dialog", cut.Find("[data-testid=overview-apply]").GetAttribute("aria-haspopup"));
    }

    // ------------------------------------------------------------------ Last benchmark and Tuning

    [Fact]
    public async Task Overview_LastBenchmarkAndTuning_ShowTheSavedRuns_TheirCounts_AndWhatWasMeasured()
    {
        var ct = Xunit.TestContext.Current.CancellationToken;
        var path = Directory.CreateTempSubdirectory("mirbad-overview-results-");
        try
        {
            var store = new BenchmarkStore(Options.Create(new MirbadLLMOptions { DataPath = path.FullName }));
            var started = DateTimeOffset.UtcNow.AddMinutes(-10);
            await store.SaveBenchmarkAsync(new BenchmarkRun("run-1", "alpha", BenchmarkOrigin.OnDemand, started, started.AddMinutes(4),
                Alpha, FakeCluster.Hash(Alpha), Results.Make(15.7, 159), Error: null, Cancelled: false), ct);
            var tuned = Alpha with { MaxNumSeqs = 16 };
            TuningCandidateResult Candidate(int index, string label, ModelDefinition settings) => new(index, "Concurrency", label, settings,
                FakeCluster.Hash(settings), CandidateOutcome.Accepted, null, null, 1.0, null);
            await store.SaveTuningAsync(new TuningRun("tune-1", "alpha", TuningGoal.Balanced, started, started.AddMinutes(8), TuningRunStatus.Completed,
                Alpha, [Candidate(0, "Baseline", Alpha), Candidate(1, "16 at once", tuned)], WinnerIndex: 1, WinnerGainPercent: 12.5, Error: null, Notes: []), ct);
            using var ctx = MakeContext(new FakeModelRuntime(), Alpha);
            ctx.Services.AddSingleton(store);

            var cut = Overview(ctx);

            cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=overview-benchmark-summary]")), Wait); // the saved runs are read from disk
            var summary = cut.Find("[data-testid=overview-benchmark-summary]");
            Assert.Equal(ObjectLinks.ModelBenchmark("alpha"), summary.QuerySelector("a")!.GetAttribute("href"));
            Assert.Equal(ModelCapabilityPanel.When(started), summary.QuerySelector("a")!.TextContent);
            Assert.Contains(BenchmarkCells.N16(Results.Make(15.7, 159)), summary.TextContent, StringComparison.Ordinal);
            Assert.Equal("1 run", cut.Find("[data-testid=overview-benchmark-runs]").TextContent.Trim());
            Assert.Equal("2 saved runs", cut.Find("[data-testid=overview-benchmark-saved]").TextContent.Trim());
            Assert.Equal(ObjectLinks.SavedRuns("alpha"), cut.Find("[data-testid=overview-benchmark-saved]").GetAttribute("href"));
            Assert.Equal(ObjectLinks.AllJobsOf("alpha"), cut.Find("[data-testid=overview-benchmark-jobs]").GetAttribute("href")); // only this model's jobs (NAV-04)
            Assert.StartsWith("Measured with ", cut.Find("[data-testid=overview-benchmark-settings]").TextContent, StringComparison.Ordinal);
            Assert.Empty(cut.FindAll("[data-testid=overview-benchmark-empty]"));

            // The tuning run found a setting that is not the model's yet: the card says so and its button is the one to press.
            Assert.Equal("Faster setting found", cut.Find("[data-testid=overview-tuning-found]").TextContent.Trim());
            Assert.Equal("Review and apply", cut.Find("[data-testid=overview-tuning-open]").TextContent.Trim());
            string text = cut.Find("[data-testid=overview-tuning-text]").TextContent;
            Assert.Contains("Best for Balanced: 16 at once", text, StringComparison.Ordinal);
            Assert.Contains("Saved, not applied: applying restarts the model.", text, StringComparison.Ordinal);
        }
        finally { path.Delete(recursive: true); }
    }

    [Fact]
    public async Task Overview_Tuning_WhoseBestSettingIsAlreadyTheModels_OffersNothingToApply()
    {
        var ct = Xunit.TestContext.Current.CancellationToken;
        var path = Directory.CreateTempSubdirectory("mirbad-overview-results-");
        try
        {
            var store = new BenchmarkStore(Options.Create(new MirbadLLMOptions { DataPath = path.FullName }));
            var started = DateTimeOffset.UtcNow.AddMinutes(-10);
            var baseline = Alpha with { MaxNumSeqs = 4 };
            TuningCandidateResult Candidate(int index, string label, ModelDefinition settings) => new(index, "Concurrency", label, settings,
                FakeCluster.Hash(settings), CandidateOutcome.Accepted, null, null, 1.0, null);
            await store.SaveTuningAsync(new TuningRun("tune-1", "alpha", TuningGoal.Balanced, started, started.AddMinutes(8), TuningRunStatus.Completed,
                baseline, [Candidate(0, "Baseline", baseline), Candidate(1, "8 at once", Alpha)], WinnerIndex: 1, WinnerGainPercent: 9, Error: null, Notes: []), ct);
            using var ctx = MakeContext(new FakeModelRuntime(), Alpha);
            ctx.Services.AddSingleton(store);

            var cut = Overview(ctx);

            cut.WaitForAssertion(() => Assert.Equal("Open Tune", cut.Find("[data-testid=overview-tuning-open]").TextContent.Trim()), Wait);
            Assert.Empty(cut.FindAll("[data-testid=overview-tuning-found]"));
            Assert.Contains("8 at once. Already the model's settings.", cut.Find("[data-testid=overview-tuning-text]").TextContent, StringComparison.Ordinal);
            Assert.Contains("No benchmark yet.", cut.Find("[data-testid=overview-benchmark-empty]").TextContent, StringComparison.Ordinal);
        }
        finally { path.Delete(recursive: true); }
    }

    // ------------------------------------------------------------------ the failed form

    [Fact]
    public void Overview_Failed_ShowsTheWholeCause_TheKeptLines_AndTheWaysToFixIt()
    {
        string cause = "CUDA out of memory while loading weights: tried to allocate 3.2 GiB with 1.1 GiB free on GPU 0 after the tokenizer and the "
            + "safetensors index were read, which is longer than a table cell would hold";
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Failed, Since: DateTimeOffset.UtcNow.AddMinutes(-3), Error: "loading shard 3 of 4\n" + cause));
        using var ctx = MakeContext(runtime, Alpha);
        ctx.Services.AddSingleton<IRouterStats>(new FakeRouterStats([new RouterModelStats("Alpha-9B", 40, 6, 0)]));

        var cut = Overview(ctx);

        cut.WaitForAssertion(() => Assert.Contains(cause, cut.Find("[data-testid=overview-failure]").TextContent, StringComparison.Ordinal), Wait); // not cut short
        Assert.Contains("It did not start or stopped unexpectedly.", cut.Find("[data-testid=overview-failure]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=overview-failure-nodetail]"));
        string lines = cut.Find("[data-testid=overview-log-lines]").TextContent;
        Assert.Contains("loading shard 3 of 4", lines, StringComparison.Ordinal);
        Assert.Contains(cause, lines, StringComparison.Ordinal);
        Assert.Contains("2 lines kept at the failure", cut.Find("[data-testid=overview-log]").TextContent, StringComparison.Ordinal);
        Assert.NotNull(cut.Find("[data-testid=overview-log-copy]"));

        // The ways to fix it: every row has its action, and starting again opens the shared Start dialog.
        Assert.Equal(ObjectLinks.ModelSettings("alpha"), cut.Find("[data-testid=overview-fix-settings]").QuerySelector("a")!.GetAttribute("href"));
        Assert.Contains("Not computed", cut.Find("[data-testid=overview-fix-settings]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Not known", cut.Find("[data-testid=overview-fix-start]").TextContent, StringComparison.Ordinal); // no node report in this test: never a guess
        Assert.Equal("dialog", cut.Find("[data-testid=overview-fix-start-button]").GetAttribute("aria-haspopup"));

        // Configuration, Capabilities and Results are tabs of one card (Placement only where there are several nodes).
        Assert.Equal("true", cut.Find("[data-testid=overview-about-tab-config]").GetAttribute("aria-selected"));
        Assert.Empty(cut.FindAll("[data-testid=overview-about-tab-placement]"));
        Assert.True(cut.Find("[data-testid=overview-results]").HasAttribute("hidden"));

        cut.Find("[data-testid=overview-about-tab-results]").Click();

        Assert.False(cut.Find("[data-testid=overview-results]").HasAttribute("hidden"));
        Assert.True(cut.Find("#tabpanel-config").HasAttribute("hidden"));
        Assert.Equal("Router, since the controller started: 40 requests, 6 failed, 0 in flight.",
            cut.Find("[data-testid=overview-router]").TextContent.Trim());
    }

    [Fact]
    public void Overview_Failed_WithoutDetails_SaysNoneWereReported_AndTheLogCardIsEmpty()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Failed));
        using var ctx = MakeContext(runtime, Alpha);

        var cut = Overview(ctx);

        cut.WaitForAssertion(() => Assert.Contains("No details were reported", cut.Find("[data-testid=overview-failure-nodetail]").TextContent, StringComparison.Ordinal), Wait);
        Assert.StartsWith("Alpha-9B failed", cut.Find("[data-testid=overview-failure]").TextContent.Trim(), StringComparison.Ordinal);
        Assert.Contains("No output was captured", cut.Find("[data-testid=overview-log-empty]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=overview-log-lines]"));
        Assert.Empty(cut.FindAll("[data-testid=overview-log-copy]")); // nothing to copy
        Assert.Contains("nothing was captured", cut.Find("[data-testid=overview-log]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Overview_CrashedAndStartingAgain_KeepsTheFailedForm_SaysWhichAttempt_AndOffersStop()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Starting, Since: DateTimeOffset.UtcNow));
        using var ctx = MakeContext(runtime, Alpha);
        var recovery = new ModelRecoveryState(Options.Create(new MirbadLLMOptions { DataPath = "", CrashRestartLimit = 3 })); // no data path: nothing is written
        recovery.RecordCrash("node-a", "alpha", "engine exited with code 137");
        ctx.Services.AddSingleton(recovery);

        var cut = Overview(ctx);

        var notice = cut.Find("[data-testid=overview-restarting]");
        Assert.Contains("Alpha-9B crashed and is starting again (attempt 1 of 2)", notice.TextContent, StringComparison.Ordinal);
        Assert.Contains("The last start failed with: engine exited with code 137", notice.TextContent, StringComparison.Ordinal);
        Assert.Equal("dialog", cut.Find("[data-testid=overview-restarting-stop]").GetAttribute("aria-haspopup"));
        Assert.Contains("engine exited with code 137", cut.Find("[data-testid=overview-log-lines]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=overview-starting]")); // not the calm "Loading…" of a first start
        Assert.Empty(cut.FindAll("[data-testid=overview-failure]"));
    }

    [Fact]
    public void Overview_Failed_AfterTheCrashLimit_SaysRestartsArePaused()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Failed, Error: "engine exited with code 137"));
        using var ctx = MakeContext(runtime, Alpha);
        var recovery = new ModelRecoveryState(Options.Create(new MirbadLLMOptions { DataPath = "", CrashRestartLimit = 2 })); // no data path: nothing is written
        recovery.RecordCrash("node-a", "alpha", "engine exited with code 137");
        recovery.RecordCrash("node-a", "alpha", "engine exited with code 137");
        ctx.Services.AddSingleton(recovery);

        var cut = Overview(ctx);

        cut.WaitForAssertion(() => Assert.Contains("It crashed 2 times, so automatic restarts are paused until you start it.",
            cut.Find("[data-testid=overview-failure]").TextContent, StringComparison.Ordinal), Wait);
    }

    [Fact]
    public void Overview_UnknownModel_OffersTheListAndAddModel()
    {
        using var ctx = MakeContext(new FakeModelRuntime());

        var cut = Overview(ctx, "ghost");

        var links = cut.Find("[data-testid=overview-not-found]").QuerySelectorAll("a").Select(a => a.GetAttribute("href"));
        Assert.Equal(["models", "models/new"], links);
        Assert.Contains("No model called \"ghost\"", cut.Find("[data-testid=overview-not-found]").TextContent, StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ capabilities

    [Fact]
    public async Task Capabilities_ListTheTasksInOneOrder_AndAnUntaggedTaskIsNeverFailed()
    {
        var ct = Xunit.TestContext.Current.CancellationToken;
        var path = Directory.CreateTempSubdirectory("mirbad-qualification-ui-");
        try
        {
            var runtime = new FakeModelRuntime();
            runtime.SetStatus(new ModelStatus(Alpha.Id, ModelState.Ready));
            using var ctx = MakeContext(runtime, Alpha);
            var cluster = new FakeCluster().Running(Alpha);
            using var http = new HttpClient();
            var store = new BenchmarkStore(Options.Create(new MirbadLLMOptions { DataPath = path.FullName }));
            string digest = FakeCluster.Hash(Alpha);
            var checkedAt = DateTimeOffset.UtcNow.AddHours(-2);
            // A result of a task the model is not tagged for: the row reads Not offered, whatever an old check said.
            await store.SaveDeploymentEvidenceAsync(Alpha.Id, new(DeploymentProbeTask.Embedding, DeploymentProbeState.Failed, "The runtime has no embeddings route.", checkedAt, digest), ct);
            await store.SaveDeploymentEvidenceAsync(Alpha.Id, new(DeploymentProbeTask.Chat, DeploymentProbeState.Supported, "The runtime answered.", checkedAt, digest), ct);
            ctx.Services.AddSingleton(new DeploymentQualificationService(new FakeModelRegistry([Alpha]), cluster, cluster, new ProbeTargets(http), store, new MaintenanceModeService(), TimeProvider.System));

            var cut = Overview(ctx);

            cut.WaitForAssertion(() => Assert.Equal("Works", cut.Find("[data-testid=capability-chat-state]").TextContent.Trim()), Wait); // the results are read from disk
            var rows = cut.Find("[data-testid=overview-capabilities]").QuerySelectorAll("tbody tr:not(.c-cap-note)").Select(r => r.GetAttribute("data-testid")).ToList();
            Assert.Equal(["capability-chat", "capability-toolcalling", "capability-coding", "capability-vision", "capability-visionjpeg", "capability-embedding", "capability-reranking"], rows);
            Assert.Equal("Works", cut.Find("[data-testid=capability-chat-state]").TextContent.Trim());
            Assert.Equal(ModelCapabilityPanel.When(checkedAt), cut.Find("[data-testid=capability-chat] time").TextContent.Replace('\u00A0', ' ')); // it breaks between day and hour only
            Assert.Empty(cut.FindAll("[data-testid=capability-chat-by]")); // the record does not say who ran it, so the page does not either
            Assert.Equal("Not offered", cut.Find("[data-testid=capability-embedding-state]").TextContent.Trim());
            Assert.Empty(cut.FindAll("[data-testid=capability-embedding-result]")); // and what the old check said is not shown
            Assert.Equal("The runtime answered.", cut.Find("[data-testid=capability-chat-result]").TextContent.Trim()); // the result, in the row under the task
            Assert.DoesNotContain("Failed", cut.Find("[data-testid=overview-capabilities] tbody").TextContent, StringComparison.Ordinal);
        }
        finally { path.Delete(recursive: true); }
    }

    [Fact]
    public async Task Capabilities_OfAFailedModel_AreATab_GroupedByWord_WithWhatEachReadBefore_AndCheckIsOffWithItsReason()
    {
        var ct = Xunit.TestContext.Current.CancellationToken;
        var path = Directory.CreateTempSubdirectory("mirbad-qualification-ui-");
        try
        {
            var runtime = new FakeModelRuntime();
            runtime.SetStatus(new ModelStatus(Alpha.Id, ModelState.Failed, Error: "boom"));
            using var ctx = MakeContext(runtime, Alpha);
            var cluster = new FakeCluster(); // nothing runs: the last results apply to no running deployment
            using var http = new HttpClient();
            var store = new BenchmarkStore(Options.Create(new MirbadLLMOptions { DataPath = path.FullName }));
            var checkedAt = DateTimeOffset.UtcNow.AddDays(-1);
            await store.SaveDeploymentEvidenceAsync(Alpha.Id, new(DeploymentProbeTask.Chat, DeploymentProbeState.Supported, "The runtime answered.", checkedAt, "digest-1"), ct);
            ctx.Services.AddSingleton(new DeploymentQualificationService(new FakeModelRegistry([Alpha]), cluster, cluster, new ProbeTargets(http), store, new MaintenanceModeService(), TimeProvider.System));

            var cut = Overview(ctx);
            cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=overview-about-tab-capabilities]")), Wait);
            await cut.InvokeAsync(() => cut.Find("[data-testid=overview-about-tab-capabilities]").Click()); // the page may render again between a Find and a Click

            cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=capability-group-not-checked]")), Wait); // the results are read from disk
            Assert.False(cut.Find("#tabpanel-capabilities").HasAttribute("hidden"));
            Assert.Empty(cut.Find("#tabpanel-capabilities").QuerySelectorAll("table")); // three or four lines, not seven rows
            Assert.Empty(cut.FindAll("[data-testid=capability-group-works]"));
            string notChecked = cut.Find("[data-testid=capability-group-not-checked]").TextContent;
            Assert.Contains("Chat", notChecked, StringComparison.Ordinal);
            Assert.Contains($"Chat ({ModelCapabilityPanel.When(checkedAt)}, was Works before)", notChecked, StringComparison.Ordinal);
            Assert.Contains("The last result is not counted: the model is not running", notChecked, StringComparison.Ordinal);
            Assert.DoesNotContain("digest", notChecked, StringComparison.Ordinal); // the record's own sentence stays out of the page
            Assert.DoesNotContain("No task probe was recorded", notChecked, StringComparison.Ordinal); // "Not checked" already says it
            string notOffered = cut.Find("[data-testid=capability-group-not-offered]").TextContent;
            Assert.Contains("Embedding", notOffered, StringComparison.Ordinal);
            Assert.Contains("not tagged, so not a failure", notOffered, StringComparison.Ordinal);
            Assert.True(cut.Find("[data-testid=capability-check]").HasAttribute("disabled"));
            Assert.Equal("Start the model to check", cut.Find("[data-testid=capability-check-why]").TextContent);
        }
        finally { path.Delete(recursive: true); }
    }

    [Fact]
    public void CapabilityDates_AreDayMonthAndTime_WithTheYearOnlyWhenItDiffers()
    {
        var offset = TimeZoneInfo.Local.GetUtcOffset(new DateTime(2026, 12, 9, 21, 40, 0, DateTimeKind.Unspecified));
        var at = new DateTimeOffset(2026, 12, 9, 21, 40, 0, offset);
        string zone = offset == TimeSpan.Zero ? " UTC" : "";

        Assert.Equal("9 Dec 21:40" + zone, ModelCapabilityPanel.When(at, at.AddDays(2)));
        Assert.Equal("9 Dec 2026 21:40" + zone, ModelCapabilityPanel.When(at, at.AddYears(1)));
    }

    // ------------------------------------------------------------------ the charts

    [Theory]
    [InlineData(0, 1)]
    [InlineData(0.4, 0.5)]
    [InlineData(1, 1)]
    [InlineData(13, 20)]
    [InlineData(42.5, 50)]
    [InlineData(180, 200)]
    [InlineData(900, 1000)]
    public void LiveChart_ScaleEnds_AtARoundNumberNotBelowTheHighestSample(double max, double expected) =>
        Assert.Equal(expected, ModelLiveChart.Round(max), 6);

    [Fact]
    public void LiveChart_BreaksTheLineAtAGap_AndSaysWhyItIsEmpty()
    {
        using var ctx = new BunitContext();
        var now = new DateTimeOffset(2026, 12, 9, 21, 40, 0, TimeSpan.Zero);
        LineChartPoint At(int minutesAgo, double? value) => new(now.AddMinutes(-minutesAgo), value);

        var cut = ctx.Render<ModelLiveChart>(p => p.Add(x => x.Title, "Generation · tok/s").Add(x => x.Unit, "tokens per second").Add(x => x.Now, now)
            .Add(x => x.Window, TimeSpan.FromMinutes(10)).Add(x => x.TestId, "chart")
            .Add(x => x.Solid, (IReadOnlyList<LineChartPoint>)[At(20, 500), At(10, 0), At(5, 50), At(4, null), At(2, 100), At(0, 100)]));

        // The sample before the window is left out (and does not set the scale); the missing one lifts the pen.
        Assert.Equal("M0 99 L200 50 M320 1 L400 1", cut.Find("path.c-s1").GetAttribute("d"));
        Assert.Equal(["100", "50", "0"], cut.Find(".c-ax").QuerySelectorAll("span").Select(s => s.TextContent));
        Assert.Empty(cut.FindAll("[data-testid=chart-empty]"));

        var empty = ctx.Render<ModelLiveChart>(p => p.Add(x => x.Title, "KV cache in use · %").Add(x => x.Now, now).Add(x => x.Top, 100)
            .Add(x => x.Empty, "not reported").Add(x => x.TestId, "chart"));

        Assert.Equal("not reported", empty.Find("[data-testid=chart-empty]").TextContent);
        Assert.Equal("KV cache in use · %: not reported in the last 15 minutes", empty.Find("svg").GetAttribute("aria-label"));
        Assert.Empty(empty.FindAll("path"));
    }

    /// <summary>A runtime that does not answer the status list until <see cref="Answer"/> is set.</summary>
    private sealed class UnreadableRuntime : IModelRuntime
    {
        public IReadOnlyList<ModelStatus>? Answer { get; set; }

        public Task<IReadOnlyList<ModelStatus>> ListStatusAsync(CancellationToken ct = default) =>
            Answer is { } answer ? Task.FromResult(answer) : Task.FromException<IReadOnlyList<ModelStatus>>(new HttpRequestException("no answer"));

        public Task<ModelStatus> GetStatusAsync(string id, CancellationToken ct = default) =>
            Answer?.FirstOrDefault(s => s.Id == id) is { } status ? Task.FromResult(status) : Task.FromException<ModelStatus>(new HttpRequestException("no answer"));

        public Task<ModelStatus> StartAsync(string id, bool force = false, CancellationToken ct = default) => throw new NotSupportedException();

        public Task StopAsync(string id, CancellationToken ct = default) => throw new NotSupportedException();

        public async IAsyncEnumerable<string> StreamLogsAsync(string id, int tail = 200, bool follow = true, [EnumeratorCancellation] CancellationToken ct = default)
        {
            await Task.CompletedTask;
            yield break;
        }
    }
}
