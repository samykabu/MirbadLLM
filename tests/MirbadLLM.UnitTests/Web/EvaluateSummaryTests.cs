using Bunit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.UnitTests.Benchmarking.Fakes;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Layout;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;
using FakeModelRegistry = MirbadLLM.UnitTests.Orchestration.Fakes.FakeModelRegistry;
using TestContext = Xunit.TestContext;

#pragma warning disable CA1707 // underscore test names

namespace MirbadLLM.UnitTests.Web;

/// <summary>
/// Evaluate › Summary (changes.md 4.28): what runs now, what needs you with one action per line, and every model with
/// its latest attempt of each kind, failed ones included (NAV-06), each date a link to that run (NAV-05) and links to
/// all its results (NAV-04). Its counts are the top bar's (build-phase3 item 3), and it acts on nothing.
/// </summary>
public sealed class EvaluateSummaryTests : IDisposable
{
    private readonly string _dataPath = Path.Combine(Path.GetTempPath(), "mirbadllm-summary-" + Guid.NewGuid().ToString("N"));
    private readonly FakeModelRegistry _registry = new();
    private readonly FakeCluster _cluster = new();
    private FakeSuite _suite = default!;
    private BenchmarkStore _store = default!;
    private ModelJobService _jobs = default!;

    private static readonly ModelDefinition Alpha = new()
    {
        Id = "alpha", ServedName = "Alpha 8B", ModelPath = "Alpha", MemoryBudgetGiB = 20, MaxModelLen = 4096, MaxNumSeqs = 16,
        Placement = new ModelPlacement("node-a"), KeepServingDuringJobs = true,
    };

    private static readonly ModelDefinition Beta = Alpha with { Id = "beta", ServedName = "Beta 4B", KeepServingDuringJobs = false };

    public void Dispose()
    {
        if (Directory.Exists(_dataPath)) Directory.Delete(_dataPath, recursive: true);
    }

    private BunitContext Page(params ModelDefinition[] models)
    {
        foreach (var model in models) _registry.Add(model);
        var options = Options.Create(new MirbadLLMOptions { DataPath = _dataPath, VllmImage = "default-image" });
        _store = new BenchmarkStore(options);
        _suite = new FakeSuite(_cluster);
        _jobs = new ModelJobService(_registry, _cluster, _cluster, _suite, _store, new MaintenanceModeService(options), new FakeMetricsHistory(),
            new FakeGpu(0), new StartupTimeTracker(), options, new ModelJobOptions
            {
                PollInterval = TimeSpan.FromMilliseconds(1), DrainTimeout = TimeSpan.FromMilliseconds(30),
                GpuIdleSampleDuration = TimeSpan.FromMilliseconds(3), GpuIdleSampleInterval = TimeSpan.FromMilliseconds(1),
            },
            NullLogger<ModelJobService>.Instance, new ContainerNetworkTargets());
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelRegistry>(_registry);
        ctx.Services.AddSingleton<IModelRuntime>(_cluster);
        ctx.Services.AddSingleton(_jobs);
        ctx.Services.AddSingleton(_store);
        ctx.Services.AddSingleton(new JobRecoveryWatch(_store, _jobs));
        ctx.Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        ctx.Services.AddHttpClient();
        ctx.Services.AddSingleton<AlmanacPublisher>();
        return ctx;
    }

    private static BenchmarkRun Bench(string model, DateTimeOffset at, BenchmarkResult? result, string? error = null) =>
        new(BenchmarkStore.NewId(at), model, BenchmarkOrigin.OnDemand, at, at.AddMinutes(7), Alpha with { Id = model }, "h", result, error, Cancelled: false, TuningGoal.InteractiveChat);

    private static ScenarioJob Job(string suite, DateTimeOffset at, string evaluation, string restoration = "Verified", params string[] models) =>
        new(Guid.NewGuid(), new ScenarioPlan([Guid.NewGuid()], models, [4096], 1, false), [], at, evaluation, restoration, "node-a", SuiteName: suite);

    private static string Text(IRenderedComponent<EvaluateSummary> page, string testId) => page.Find($"[data-testid={testId}]").TextContent.Trim();

    [Fact]
    public void Many_unmeasured_models_name_two_and_the_count_in_the_note_with_every_name_in_its_tooltip()
    {
        // phase 5 fixes: with 11 unmeasured models the one-line note ran out of its box. Up to three names are written
        // out; past three, two and "and N more", whose tooltip names them all; each model still has its own row.
        var models = Enumerable.Range(1, 5).Select(i => Alpha with { Id = $"m{i}", ServedName = $"Model {i}" }).ToArray();
        using var ctx = Page(models);

        var page = ctx.Render<EvaluateSummary>();
        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=evaluate-models-empty]")));

        string note = string.Join(' ', page.Find("[data-testid=evaluate-models] .c-note").TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        Assert.Matches(@"· not measured yet: Model \d, Model \d and 3 more$", note);
        string title = page.Find("[data-testid=evaluate-not-measured-more]").GetAttribute("title")!;
        Assert.StartsWith("Not measured yet: ", title, StringComparison.Ordinal);
        Assert.All(models, m => Assert.Contains(m.ServedName, title, StringComparison.Ordinal));
    }

    [Fact]
    public void Three_unmeasured_models_are_all_named_in_the_note()
    {
        var models = Enumerable.Range(1, 3).Select(i => Alpha with { Id = $"m{i}", ServedName = $"Model {i}" }).ToArray();
        using var ctx = Page(models);

        var page = ctx.Render<EvaluateSummary>();
        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=evaluate-models-empty]")));

        string note = page.Find("[data-testid=evaluate-models] .c-note").TextContent;
        Assert.Contains("not measured yet: ", note, StringComparison.Ordinal);
        Assert.All(models, m => Assert.Contains(m.ServedName, note, StringComparison.Ordinal));
        Assert.Empty(page.FindAll("[data-testid=evaluate-not-measured-more]"));
    }

    [Fact]
    public void First_use_says_nothing_is_measured_yet_and_offers_the_first_benchmark()
    {
        _cluster.Running(Alpha);
        using var ctx = Page(Alpha, Beta);

        var page = ctx.Render<EvaluateSummary>();
        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=evaluate-models-empty]")));

        Assert.Equal("No job is running", page.Find("[data-testid=evaluate-running-empty] h3").TextContent);
        Assert.Equal("Nothing needs you", page.Find("[data-testid=evaluate-needs-empty] h3").TextContent);
        Assert.Equal("0", Text(page, "evaluate-running-count"));
        Assert.NotNull(page.Find("[data-testid=evaluate-running] [role=status][aria-live=polite]")); // CC-04: what runs is a live region
        Assert.Equal("0", Text(page, "evaluate-needs-count"));
        Assert.Equal("No model has been measured yet", page.Find("[data-testid=evaluate-models-empty] h3").TextContent);
        Assert.Equal("models/alpha/benchmark", page.Find("[data-testid=evaluate-first-benchmark]").GetAttribute("href"));
        Assert.Contains("Benchmark Alpha 8B", Text(page, "evaluate-first-benchmark"), StringComparison.Ordinal);
        Assert.Equal("benchmark-jobs", page.Find("[data-testid=evaluate-running-empty] a").GetAttribute("href"));
        Assert.Contains("not measured yet: Alpha 8B, Beta 4B", page.Find("[data-testid=evaluate-models] .c-note").TextContent, StringComparison.Ordinal);
        Assert.Contains("2 models · 0 jobs", Text(page, "page-stamp"), StringComparison.Ordinal);

        // The page acts on nothing: no job started, no model launched.
        Assert.Empty(_jobs.Running);
        Assert.Equal(0, _jobs.ScenarioPlansRunning);
        Assert.Empty(_cluster.Launches);
    }

    [Fact]
    public void An_installation_without_models_leads_to_Add_model()
    {
        using var ctx = Page();

        var page = ctx.Render<EvaluateSummary>();
        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=evaluate-models-none]")));

        Assert.Equal("models/new", page.Find("[data-testid=evaluate-models-none] a").GetAttribute("href"));
    }

    [Fact]
    public async Task Every_model_shows_its_latest_attempt_of_each_kind_failed_ones_included_each_date_a_link()
    {
        _cluster.Running(Alpha);
        using var ctx = Page(Alpha, Beta);
        var now = DateTimeOffset.UtcNow;
        var good = Bench("alpha", now.AddDays(-2), Results.Make(48.2, 612, 0.84));
        var failed = Bench("alpha", now.AddHours(-1), null, "fake-coder stopped being Ready (state: Failed).");
        await _store.SaveBenchmarkAsync(good, TestContext.Current.CancellationToken);
        await _store.SaveBenchmarkAsync(failed, TestContext.Current.CancellationToken);
        var tune = new TuningRun(BenchmarkStore.NewId(now.AddHours(-3)), "alpha", TuningGoal.Balanced, now.AddHours(-3), now.AddHours(-2), TuningRunStatus.Completed, Alpha,
            [new TuningCandidateResult(0, "Baseline", "Baseline (saved settings)", Alpha, "h0", CandidateOutcome.Accepted, null, Results.Make(48, 600), 1, null)],
            0, 0, null, []);
        await _store.SaveTuningAsync(tune, TestContext.Current.CancellationToken);
        var older = Job("Ledger suite", now.AddDays(-4), "Completed", "Verified", "alpha");
        var latest = Job("Ledger suite", now.AddDays(-1), "Cancelled", "Operator takeover", "alpha", "beta");
        await _store.SaveScenarioJobAsync(older);
        await _store.SaveScenarioJobAsync(latest);

        var page = ctx.Render<EvaluateSummary>();
        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=evaluate-model-alpha]")));

        // Benchmark: the latest attempt failed, so it says so; the figures are the last good run's, marked by its date (NAV-06).
        var bench = page.Find("[data-testid=evaluate-bench-alpha]");
        Assert.Contains("Failed", bench.TextContent, StringComparison.Ordinal);
        Assert.Contains("stopped being Ready", bench.TextContent, StringComparison.Ordinal);
        Assert.Equal(ObjectLinks.Run("alpha", failed.Id), bench.QuerySelector("a")!.GetAttribute("href"));
        Assert.StartsWith(" ", bench.QuerySelector("a")!.NextSibling!.TextContent, StringComparison.Ordinal); // the date and its state word do not touch
        var cells = page.Find("[data-testid=evaluate-model-alpha]").QuerySelectorAll("td");
        Assert.StartsWith("48.2", cells[3].TextContent.Trim(), StringComparison.Ordinal);
        Assert.StartsWith("612", cells[4].TextContent.Trim(), StringComparison.Ordinal);
        Assert.StartsWith("0.84", cells[5].TextContent.Trim(), StringComparison.Ordinal);
        Assert.Contains(good.StartedAt.ToLocalTime().ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture), cells[3].TextContent, StringComparison.Ordinal);
        Assert.Contains("c-muted", cells[3].ClassName, StringComparison.Ordinal);

        // Tuning: its state word, what it found, and a link to that run (NAV-05).
        var tuning = page.Find("[data-testid=evaluate-tune-alpha]");
        Assert.Contains("Completed", tuning.TextContent, StringComparison.Ordinal);
        Assert.Contains("baseline stayed best", tuning.TextContent, StringComparison.Ordinal);
        Assert.Equal(ObjectLinks.Run("alpha", tune.Id), tuning.QuerySelector("a")!.GetAttribute("href"));

        // Scenario job: the latest one with this model, with the job's own word, the name a link to that job.
        var job = page.Find("[data-testid=evaluate-job-alpha]");
        Assert.Contains("Cancelled", job.TextContent, StringComparison.Ordinal);
        Assert.Equal(ObjectLinks.Job(latest.Id), job.QuerySelector("a")!.GetAttribute("href"));

        // Every result of the model is one click from its row (NAV-04); its jobs open All jobs filtered by it.
        var results = page.Find("[data-testid=evaluate-results-alpha]").QuerySelectorAll("a");
        Assert.Equal(["2 benchmarks", "1 tuning run", "2 jobs"], results.Select(a => a.TextContent));
        Assert.Equal([ObjectLinks.ModelBenchmark("alpha"), ObjectLinks.ModelTune("alpha"), ObjectLinks.AllJobsOf("alpha")], results.Select(a => a.GetAttribute("href")));

        // A model with no run of a kind says "never"; a stopped model needs to be Ready for a benchmark.
        Assert.Contains("never", Text(page, "evaluate-bench-beta"), StringComparison.Ordinal);
        Assert.Contains("needs the model Ready", Text(page, "evaluate-bench-beta"), StringComparison.Ordinal);
        Assert.Equal("never", Text(page, "evaluate-tune-beta"));
        Assert.Equal(["1 job"], page.Find("[data-testid=evaluate-results-beta]").QuerySelectorAll("a").Select(a => a.TextContent));

        // The failed benchmark is a line of "Needs you"; a cancelled job is not.
        Assert.Equal("models/alpha/benchmark", page.Find("[data-testid=evaluate-need-bench-alpha-action]").GetAttribute("href"));
        Assert.Contains("Latest benchmark failed on Alpha 8B", Text(page, "evaluate-need-bench-alpha"), StringComparison.Ordinal);
        Assert.Empty(page.FindAll($"[data-testid=evaluate-need-job-{latest.Id:N}]"));
    }

    [Fact]
    public async Task Needs_you_names_each_condition_most_urgent_first_with_one_action_each()
    {
        _cluster.Running(Alpha);
        using var ctx = Page(Alpha, Beta);
        var now = DateTimeOffset.UtcNow;
        var stuck = Job("Game build suite", now.AddHours(-2), "Failed", JobRecovery.RecoveryRequired, "beta") with
        {
            RecoveryNote = "Beta 4B did not return to Ready within 300 s.",
        };
        var failed = Job("Ledger suite", now.AddHours(-1), "Failed", "Verified", "alpha") with
        {
            Outcomes = [new ScenarioModelOutcome("alpha", "Alpha 8B", "Failed", "The model returned HTTP 503.")],
        };
        await _store.SaveScenarioJobAsync(stuck);
        await _store.SaveScenarioJobAsync(failed);
        var faster = Alpha with { MaxNumSeqs = 32 };
        var tune = new TuningRun(BenchmarkStore.NewId(now.AddHours(-3)), "alpha", TuningGoal.Balanced, now.AddHours(-3), now.AddHours(-2), TuningRunStatus.Completed, Alpha,
        [
            new TuningCandidateResult(0, "Baseline", "Baseline (saved settings)", Alpha, "h0", CandidateOutcome.Accepted, null, Results.Make(48, 600), 1, null),
            new TuningCandidateResult(1, "Max num seqs", "Max num seqs 32", faster, "h1", CandidateOutcome.Accepted, null, Results.Make(52, 700), 1.074, 60),
        ], 1, 7.4, null, []);
        await _store.SaveTuningAsync(tune, TestContext.Current.CancellationToken);

        var page = ctx.Render<EvaluateSummary>();
        page.WaitForAssertion(() => Assert.Equal("3", Text(page, "evaluate-needs-count")));

        var lines = page.FindAll("[data-testid=evaluate-needs-list] > li");
        Assert.Equal(["recovery", "job", "tuning"], lines.Select(l => l.GetAttribute("data-kind")));
        string key = stuck.Id.ToString("N");
        var recover = page.Find($"[data-testid=evaluate-need-recover-{key}]");
        Assert.Contains("node-a needs recovery after Game build suite", recover.TextContent, StringComparison.Ordinal);
        Assert.Contains("Beta 4B did not return to Ready within 300 s.", recover.TextContent, StringComparison.Ordinal);
        Assert.Equal(ObjectLinks.JobRecover(stuck.Id), page.Find($"[data-testid=evaluate-need-recover-{key}-action]").GetAttribute("href"));
        Assert.Equal("Recover", Text(page, $"evaluate-need-recover-{key}-action"));

        var job = page.Find($"[data-testid=evaluate-need-job-{failed.Id:N}]");
        Assert.Contains("Ledger suite failed on Alpha 8B", job.TextContent, StringComparison.Ordinal);
        Assert.Contains("The model returned HTTP 503.", job.TextContent, StringComparison.Ordinal);
        Assert.Equal(ObjectLinks.Job(failed.Id), page.Find($"[data-testid=evaluate-need-job-{failed.Id:N}-action]").GetAttribute("href"));

        var winner = page.Find("[data-testid=evaluate-need-tune-alpha]");
        Assert.Contains("Tuning winner not applied on Alpha 8B", winner.TextContent, StringComparison.Ordinal);
        Assert.Contains("Max num seqs 32 scored +7.4%", winner.TextContent, StringComparison.Ordinal);
        Assert.Equal(ObjectLinks.ModelTune("alpha"), page.Find("[data-testid=evaluate-need-tune-alpha-action]").GetAttribute("href"));
        Assert.Contains("not applied", Text(page, "evaluate-tune-alpha"), StringComparison.Ordinal);

        // Looking acted on nothing: the job still needs recovery.
        Assert.Equal(JobRecovery.RecoveryRequired, (await _store.ScenarioJobsAsync(TestContext.Current.CancellationToken)).Single(j => j.Id == stuck.Id).Restoration);
    }

    [Fact]
    public async Task Running_jobs_and_jobs_that_need_recovery_add_up_to_Evaluates_count_in_the_top_bar()
    {
        var ct = TestContext.Current.CancellationToken;
        _cluster.Running(Alpha);
        using var ctx = Page(Alpha, Beta);
        var stuck = Job("Game build suite", DateTimeOffset.UtcNow.AddHours(-2), "Failed", JobRecovery.RecoveryRequired, "beta");
        await _store.SaveScenarioJobAsync(stuck);
        var revision = await _store.SaveRevisionAsync(null, "Ledger", "Reconcile", "Two ledgers.", ct);
        _suite.ScenarioGate = new TaskCompletionSource();
        _suite.ScenarioEntered = new TaskCompletionSource();
        var id = await _jobs.QueueScenarioPlanAsync(new ScenarioPlan([revision.Revision], ["alpha"], [4096], 1, false), [], ct);
        await _suite.ScenarioEntered.Task.WaitAsync(TimeSpan.FromSeconds(15), ct);
        try
        {
            var page = ctx.Render<EvaluateSummary>();
            page.WaitForAssertion(() => Assert.NotNull(page.Find($"[data-testid=evaluate-running-job-{id:N}]")));

            var running = page.Find($"[data-testid=evaluate-running-job-{id:N}]");
            Assert.Equal(ObjectLinks.Job(id), running.QuerySelector("a")!.GetAttribute("href"));
            Assert.Contains("Running", running.TextContent, StringComparison.Ordinal);
            // The deployment the job works on now reads Running (the job names it by its served name).
            Assert.Contains("Running", Text(page, "evaluate-deployment-alpha"), StringComparison.Ordinal);
            int jobsRunning = page.FindAll("[data-testid^=evaluate-running-job-]").Count;
            int recovering = page.FindAll("[data-kind=recovery]").Count;
            Assert.Equal((1, 1), (jobsRunning, recovering));
            Assert.Equal("1", Text(page, "evaluate-running-count")); // the card's count is the jobs it lists

            var bar = ctx.Render<TopBarLive>();
            var count = bar.Find("[data-testid=goal-count-evaluate]");
            Assert.Equal((jobsRunning + recovering).ToString(System.Globalization.CultureInfo.InvariantCulture), count.TextContent.Trim());
            Assert.Equal("1 job running, 1 needs recovery", count.GetAttribute("title"));
            Assert.Equal(ObjectLinks.EvaluateSummary, NavMap.Evaluate.Href);
        }
        finally
        {
            _jobs.CancelScenarioPlan(id);
            _suite.ScenarioGate.TrySetResult();
            await _jobs.WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(15), ct);
        }
    }

    [Fact]
    public async Task A_benchmark_or_tuning_run_of_a_model_is_listed_under_running_now_but_counted_as_the_top_bar_counts()
    {
        var ct = TestContext.Current.CancellationToken;
        _cluster.Running(Alpha);
        using var ctx = Page(Alpha);
        _suite.Gate = new TaskCompletionSource();
        await _jobs.StartBenchmarkAsync("alpha", ct);
        try
        {
            var page = ctx.Render<EvaluateSummary>();
            page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=evaluate-running-run-alpha]")));

            Assert.Contains("Benchmark of Alpha 8B", Text(page, "evaluate-running-run-alpha"), StringComparison.Ordinal);
            Assert.Equal(ObjectLinks.ModelBenchmark("alpha"), page.Find("[data-testid=evaluate-running-run-alpha] a").GetAttribute("href"));
            Assert.Contains("Running", Text(page, "evaluate-bench-alpha"), StringComparison.Ordinal);
            // Owner decision 1 on phase 3: "Running now" counts jobs only, as the top bar's Evaluate number does, so the two agree.
            Assert.Equal("0", Text(page, "evaluate-running-count"));
            Assert.Equal("0 jobs running; 1 benchmark or tuning run of one model listed, not counted", page.Find("[data-testid=evaluate-running-count]").GetAttribute("title"));
            Assert.Empty(page.FindAll("[data-testid=evaluate-running-empty]")); // the run is listed, so the card is not empty
            var bar = ctx.Render<TopBarLive>();
            Assert.Empty(bar.FindAll("[data-testid=goal-count-evaluate]")); // the top bar counts no job either
            Assert.DoesNotContain("not measured yet", page.Find("[data-testid=evaluate-models] .c-note").TextContent, StringComparison.Ordinal); // it is being measured
        }
        finally
        {
            _suite.Gate.TrySetResult();
            await _jobs.WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(15), ct);
        }
    }

    [Fact]
    public async Task A_note_saved_before_jobs_stopped_saving_exception_text_reads_without_the_stack_or_type_name()
    {
        _cluster.Running(Alpha);
        using var ctx = Page(Alpha);
        var now = DateTimeOffset.UtcNow;
        const string raw = "System.Net.Http.HttpRequestException (0x80004005): The node did not answer.\n   at MirbadLLM.Orchestration.Agents.AgentClient.SendAsync()";
        var failed = Job("Ledger suite", now.AddHours(-1), "Failed", "Verified", "alpha") with { Note = raw };
        await _store.SaveScenarioJobAsync(failed);
        await _store.SaveBenchmarkAsync(Bench("alpha", now.AddHours(-2), null, raw), TestContext.Current.CancellationToken);

        var page = ctx.Render<EvaluateSummary>();
        page.WaitForAssertion(() => Assert.NotNull(page.Find($"[data-testid=evaluate-need-job-{failed.Id:N}]")));

        Assert.Contains("The node did not answer.", Text(page, $"evaluate-need-job-{failed.Id:N}"), StringComparison.Ordinal);
        Assert.Contains("The node did not answer.", Text(page, "evaluate-bench-alpha"), StringComparison.Ordinal);
        Assert.DoesNotContain("Exception", page.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("AgentClient", page.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void A_store_that_cannot_be_read_says_so_in_plain_words_with_a_way_on()
    {
        using var ctx = Page(Alpha);
        ctx.Services.AddSingleton<EvaluateSources>(new FailingSources(_store));

        var page = ctx.Render<EvaluateSummary>();
        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=evaluate-jobs-error]")));

        Assert.Contains("The saved jobs could not be read.", Text(page, "evaluate-jobs-error"), StringComparison.Ordinal);
        Assert.Contains("What needs you could not be worked out.", Text(page, "evaluate-needs-error"), StringComparison.Ordinal);
        Assert.Contains("The saved benchmark and tuning runs could not be read.", Text(page, "evaluate-models-error"), StringComparison.Ordinal);
        Assert.Equal("alert", page.Find("[data-testid=evaluate-jobs-error]").GetAttribute("role"));
        Assert.NotNull(page.Find("[data-testid=evaluate-read-again]"));
        Assert.Contains("not read in full", Text(page, "page-stamp"), StringComparison.Ordinal);
        Assert.DoesNotContain("secret disk detail", page.Markup, StringComparison.Ordinal); // never exception text
    }

    [Fact]
    public void A_deployments_trials_name_the_failed_and_skipped_ones_and_a_baseline_only_deployment_says_so()
    {
        TrialCell Cell(int window, int repetition, TrialCellState state) => new(window, repetition, state, null, null, false);

        Assert.Equal("baseline only", EvaluateSummary.TrialWords([]));
        Assert.Equal("2 of 3 done", EvaluateSummary.TrialWords([Cell(4096, 1, TrialCellState.Done), Cell(4096, 2, TrialCellState.Done), Cell(8192, 1, TrialCellState.Queued)]));
        Assert.Equal("1 of 4 done · 1 failed · 1 skipped · 1 window skipped", EvaluateSummary.TrialWords(
            [Cell(4096, 1, TrialCellState.Done), Cell(4096, 2, TrialCellState.Failed), Cell(4096, 3, TrialCellState.Skipped), Cell(8192, 0, TrialCellState.Skipped)]));
    }

    private sealed class FailingSources(BenchmarkStore store) : EvaluateSources(store)
    {
        public override Task<IReadOnlyList<ScenarioJob>> JobsAsync(CancellationToken ct = default) => throw new IOException("secret disk detail");

        public override Task<IReadOnlyList<BenchmarkRun>> BenchmarksAsync(string modelId, CancellationToken ct = default) =>
            throw new UnauthorizedAccessException("secret disk detail");
    }
}
