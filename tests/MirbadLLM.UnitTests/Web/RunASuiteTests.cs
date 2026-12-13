using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.UnitTests.Benchmarking.Fakes;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Ui;
using FakeModelRegistry = MirbadLLM.UnitTests.Orchestration.Fakes.FakeModelRegistry;
using TestContext = Xunit.TestContext;

#pragma warning disable CA1707 // underscore test names

namespace MirbadLLM.UnitTests.Web;

/// <summary>
/// Evaluate › Run a suite in option C (changes.md 4.11 to 4.16): the five steps, the context windows checked while
/// typing, every control that is off with its reason, the targets with their state and what the job does with each,
/// and the jobs that run, wait or need recovery, whose Cancel and Retry ask first.
/// </summary>
public sealed class RunASuiteTests : IDisposable
{
    private readonly string _dataPath = Path.Combine(Path.GetTempPath(), "mirbadllm-runner-" + Guid.NewGuid().ToString("N"));
    private readonly FakeModelRuntime _runtime = new();
    private readonly Toasts _toasts = new();
    private BenchmarkStore _store = default!;
    private ModelJobService _jobs = default!;

    private static readonly ModelDefinition Alpha = new()
    {
        Id = "alpha", ServedName = "Alpha 8B", ModelPath = "Alpha", MemoryBudgetGiB = 20, MaxModelLen = 4096, Placement = new ModelPlacement("node-a"),
    };

    public void Dispose()
    {
        if (Directory.Exists(_dataPath)) Directory.Delete(_dataPath, recursive: true);
    }

    private BunitContext Page(params ModelDefinition[] models)
    {
        var registry = new FakeModelRegistry();
        foreach (var model in models) registry.Add(model);
        var cluster = new FakeCluster();
        var options = Options.Create(new MirbadLLMOptions { DataPath = _dataPath, VllmImage = "default-image" });
        _store = new BenchmarkStore(options);
        _jobs = new ModelJobService(registry, cluster, cluster, new FakeSuite(cluster), _store, new MaintenanceModeService(options), new FakeMetricsHistory(),
            new FakeGpu(0), new StartupTimeTracker(), options, new ModelJobOptions(), NullLogger<ModelJobService>.Instance, new ContainerNetworkTargets());
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelRegistry>(registry);
        ctx.Services.AddSingleton<IModelRuntime>(_runtime);
        ctx.Services.AddSingleton(_jobs);
        ctx.Services.AddSingleton(_store);
        ctx.Services.AddSingleton(_toasts);
        ctx.Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        ctx.Services.AddHttpClient();
        ctx.Services.AddSingleton<AlmanacPublisher>();
        return ctx;
    }

    private static string Why(IRenderedComponent<BenchmarkJobs> page, string testId) => page.Find($"[data-testid={testId}-why]").TextContent.Trim();

    private static bool Off(IRenderedComponent<BenchmarkJobs> page, string testId) => page.Find($"button[data-testid={testId}]").HasAttribute("disabled");

    [Fact]
    public async Task Context_windows_are_checked_while_typing_and_no_letter_reaches_the_job()
    {
        using var ctx = Page(Alpha);
        _runtime.SetStatus(new ModelStatus("alpha", ModelState.Ready));
        var rev = await _store.SaveRevisionAsync(null, "Policy", "Find the deadline", "Find it.", TestContext.Current.CancellationToken);
        var page = ctx.Render<BenchmarkJobs>();
        page.WaitForAssertion(() => Assert.NotNull(page.Find("input[data-target='alpha']")));
        page.ChangeAt($"input[data-revision='{rev.Revision}']", true);
        page.ChangeAt("input[data-target='alpha']", true);
        Assert.False(Off(page, "runner-check"));

        await page.InvokeAsync(() => page.Find("[data-testid=runner-windows]").Input("4096, 8k"));

        Assert.Equal("\"8k\" is not a number. Example: 4096, 8192", page.Find("[data-testid=runner-windows-error]").TextContent.Trim());
        Assert.Equal("true", page.Find("[data-testid=runner-windows]").GetAttribute("aria-invalid"));
        Assert.Equal("err-jr-win", page.Find("[data-testid=runner-windows]").GetAttribute("aria-describedby"));
        Assert.True(Off(page, "runner-check"));
        Assert.Equal("Check is off until the context windows are numbers from 256 to 2,097,152.", Why(page, "runner-check"));
        Assert.Contains("c-fail", page.Find("[data-testid=runner-step-settings]").ClassName, StringComparison.Ordinal);
        Assert.Empty(page.FindAll("[data-testid=runner-queue]")); // Queue is offered once Check is on
        Assert.DoesNotContain("input string", page.Markup, StringComparison.OrdinalIgnoreCase); // no exception text

        await page.InvokeAsync(() => page.Find("[data-testid=runner-windows]").Input("4096, 100"));
        Assert.Equal("100 is outside 256 to 2,097,152 tokens.", page.Find("[data-testid=runner-windows-error]").TextContent.Trim());

        await page.InvokeAsync(() => page.Find("[data-testid=runner-windows]").Input("4096, 8192"));
        Assert.Empty(page.FindAll("[data-testid=runner-windows-error]"));
        Assert.False(Off(page, "runner-check"));
        Assert.Contains("4K, 8K", page.Find("[data-testid=runner-step-settings]").TextContent, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("4096,", true)]
    [InlineData("", false)]
    [InlineData("4096, 4096", true)]
    [InlineData("1,2,3", false)]
    [InlineData("99999999999", false)]
    [InlineData("300, 400, 500, 600, 700, 800, 900, 1000, 1100", false)]
    public void Windows_are_read_as_the_job_reads_them(string typed, bool accepted)
    {
        var (windows, error) = BenchmarkJobs.ParseWindows(typed);
        Assert.Equal(accepted, error is null);
        if (accepted) Assert.Equal([4096], windows);
    }

    [Fact]
    public void An_installation_without_targets_says_why_and_where_to_add_one()
    {
        using var ctx = Page(Alpha with { Placement = null });
        var page = ctx.Render<BenchmarkJobs>();
        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=runner-no-targets]")));

        var empty = page.Find("[data-testid=runner-no-targets]");
        Assert.Contains("A target is a model that is placed on a node and generates text.", empty.TextContent, StringComparison.Ordinal);
        Assert.Equal(["models/new", "models"], empty.QuerySelectorAll("a").Select(a => a.GetAttribute("href")));
        Assert.Equal("Check is off: no deployment can run scenarios.", Why(page, "runner-check"));
        Assert.Contains("c-fail", page.Find("[data-testid=runner-step-targets]").ClassName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Every_control_that_is_off_says_what_turns_it_on()
    {
        using var ctx = Page(Alpha);
        _runtime.SetStatus(new ModelStatus("alpha", ModelState.Ready));
        var rev = await _store.SaveRevisionAsync(null, "Policy", "Find the deadline", "Find it.", TestContext.Current.CancellationToken);
        var page = ctx.Render<BenchmarkJobs>();
        page.WaitForAssertion(() => Assert.NotNull(page.Find("input[data-target='alpha']")));

        Assert.Equal("Check is off: tick at least one target.", Why(page, "runner-check"));
        Assert.Empty(page.FindAll("[data-testid=runner-queue]")); // while Check is off, Queue is not offered
        Assert.Equal("Save is off until a scenario is ticked.", Why(page, "runner-save-suite"));

        page.ChangeAt("input[data-target='alpha']", true);
        Assert.Equal("Check is off: tick at least one scenario or choose a suite.", Why(page, "runner-check"));

        page.ChangeAt($"input[data-revision='{rev.Revision}']", true);
        Assert.False(Off(page, "runner-check"));
        Assert.Equal("Off until the serving impact is checked.", Why(page, "runner-queue"));
        Assert.Equal("Save is off until the suite has a name.", Why(page, "runner-save-suite"));

        await page.InvokeAsync(() => page.Find("[data-testid=runner-repetitions]").Input("12"));
        Assert.Equal("Check is off until the repetitions are 1 to 10.", Why(page, "runner-check"));

        // Every disabled button is tied to its printed reason.
        foreach (var button in page.FindAll("button[disabled]"))
        {
            var reason = page.Find($"#{button.GetAttribute("aria-describedby")}");
            Assert.False(string.IsNullOrWhiteSpace(reason.TextContent));
        }
    }

    [Fact]
    public async Task Each_target_shows_its_state_and_what_the_job_will_do_with_it()
    {
        var other = Alpha with { Id = "other", ServedName = "Other 8B", MaxModelLen = 8192 };
        var stopped = Alpha with { Id = "stopped", ServedName = "Stopped 4B", AdvertisedContext = 4096 };
        var failed = Alpha with { Id = "failed", ServedName = "Failed 12B", Placement = new ModelPlacement("node-b") };
        var starting = Alpha with { Id = "starting", ServedName = "Starting 3B", Placement = new ModelPlacement("node-b") };
        using var ctx = Page(Alpha, other, stopped, failed, starting);
        _runtime.SetStatus(new ModelStatus("alpha", ModelState.Ready));
        _runtime.SetStatus(new ModelStatus("other", ModelState.Ready));
        _runtime.SetStatus(new ModelStatus("stopped", ModelState.Stopped));
        _runtime.SetStatus(new ModelStatus("failed", ModelState.Failed, Error: "out of memory"));
        _runtime.SetStatus(new ModelStatus("starting", ModelState.Starting, Since: DateTimeOffset.UtcNow.AddSeconds(-102)));
        var page = ctx.Render<BenchmarkJobs>();
        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=runner-state-starting]")));

        string Does(string id) => page.Find($"[data-testid=runner-does-{id}]").TextContent.Trim();
        Assert.Equal("Tests it as it runs.", Does("alpha"));
        Assert.Equal("Restarts it at each window, then puts it back.", Does("other"));
        Assert.Equal("Starts it for the test, then stops it.", Does("stopped"));
        Assert.Contains("Ready", page.Find("[data-testid=runner-state-alpha]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Starting", page.Find("[data-testid=runner-state-starting]").TextContent, StringComparison.Ordinal);

        // The check refuses a deployment that is not Ready or Stopped, so it is off with the reason.
        var failedBox = page.Find("input[data-target='failed']");
        Assert.True(failedBox.HasAttribute("disabled"));
        Assert.StartsWith("Off: it failed", page.Find($"#{failedBox.GetAttribute("aria-describedby")}").TextContent.Trim(), StringComparison.Ordinal);
        Assert.Equal("models/failed/overview", page.Find("[data-testid=runner-does-failed] a").GetAttribute("href"));
        Assert.Contains("starts again. Open it", Does("failed"), StringComparison.Ordinal); // a space before the link
        var startingBox = page.Find("input[data-target='starting']");
        Assert.True(startingBox.HasAttribute("disabled"));
        Assert.Equal("Off until it is Ready or Stopped.", page.Find($"#{startingBox.GetAttribute("aria-describedby")}").TextContent.Trim());
        Assert.Contains("a model is starting or stopping", page.Find("[data-testid=runner-node-node-b]").TextContent, StringComparison.Ordinal);

        // The row says in advance which window the job skips for it.
        await page.InvokeAsync(() => page.Find("[data-testid=runner-windows]").Input("4096, 8192"));
        Assert.Equal("Skips 8K: over its advertised context.", page.Find("[data-testid=runner-skips-stopped]").TextContent.Trim());
        Assert.Empty(page.FindAll("[data-testid=runner-skips-alpha]"));
        Assert.Equal("Restarts it at each window, then puts it back.", Does("alpha"));
    }

    [Fact]
    public void A_model_in_the_address_arrives_ticked()
    {
        using var ctx = Page(Alpha, Alpha with { Id = "beta", ServedName = "Beta" });
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("benchmark-jobs?model=beta");
        var page = ctx.Render<BenchmarkJobs>();
        page.WaitForAssertion(() => Assert.True(page.Find("input[data-target='beta']").HasAttribute("checked")));
        Assert.False(page.Find("input[data-target='alpha']").HasAttribute("checked"));
    }

    [Fact]
    public async Task Current_jobs_lists_a_job_that_needs_recovery_with_Recover_and_a_retry_that_asks_first()
    {
        using var ctx = Page(Alpha);
        var ct = TestContext.Current.CancellationToken;
        var plan = new ScenarioPlan([Guid.NewGuid()], ["alpha"], [4096], 1, false);
        var done = new ScenarioJob(Guid.NewGuid(), plan, [], DateTimeOffset.UtcNow.AddHours(-2), "Completed", "Verified", "node-a", SuiteName: "Done suite");
        var stuck = new ScenarioJob(Guid.NewGuid(), plan, [], DateTimeOffset.UtcNow.AddHours(-1), "Failed", JobRecovery.RecoveryRequired, "node-a",
            Note: "Alpha 8B timed out after 600 s.", RecoveryNote: "Alpha 8B is not Ready.", SuiteName: "Game suite");
        await _store.SaveScenarioJobAsync(done);
        await _store.SaveScenarioJobAsync(stuck);
        string key = stuck.Id.ToString("N");

        var page = ctx.Render<BenchmarkJobs>();
        page.WaitForAssertion(() => Assert.NotNull(page.Find($"[data-testid=runner-job-{key}]")));

        // Finished jobs are on the Evidence Board, not here.
        Assert.Single(page.FindAll("[data-testid=runner-jobs-table] tbody tr"));
        var row = page.Find($"[data-testid=runner-job-{key}]");
        Assert.Contains("c-bad", row.ClassName, StringComparison.Ordinal);
        Assert.Equal("Failed", page.Find($"[data-testid=runner-job-state-{key}]").TextContent.Trim());
        Assert.Equal("Needs recovery", page.Find($"[data-testid=runner-job-restoration-{key}]").TextContent.Trim());
        Assert.Contains("Alpha 8B is not Ready.", row.TextContent, StringComparison.Ordinal);
        Assert.Contains("0 jobs running or queued · 1 needs recovery", page.Find("[data-testid=runner-jobs-note]").TextContent, StringComparison.Ordinal);
        Assert.Equal($"jobs?job={key}#recover", page.Find($"[data-testid=runner-job-recover-{key}]").GetAttribute("href"));
        Assert.Equal($"jobs?job={key}", page.Find($"[data-testid=runner-job-open-{key}]").GetAttribute("href"));
        Assert.Empty(page.FindAll($"[data-testid=runner-job-cancel-{key}]")); // Cancel only while a job runs or waits

        // Nothing acted on load, and Retry asks first.
        Assert.Equal(JobRecovery.RecoveryRequired, (await _store.ScenarioJobsAsync(ct)).Single(j => j.Id == stuck.Id).Restoration);
        await page.Find($"[data-testid=runner-job-retry-{key}]").ClickAsync(new MouseEventArgs());
        var dialog = page.Find("[data-testid=runner-retry-dialog]");
        Assert.Equal("true", dialog.GetAttribute("data-open"));
        Assert.Contains("Retry the serving restoration of Game suite", dialog.TextContent, StringComparison.Ordinal);
        Assert.Contains("Alpha 8B is not Ready.", dialog.TextContent, StringComparison.Ordinal);

        // The product's call runs on confirm; a restoration that is still not back stays a state of the dialog.
        await page.Find("[data-testid=runner-retry-dialog-confirm]").ClickAsync(new MouseEventArgs());
        page.WaitForAssertion(() => Assert.Contains("Tried again; the serving set is still not back: Alpha 8B is not Ready.",
            page.Find("[data-testid=runner-retry-dialog-refusal]").TextContent, StringComparison.Ordinal));
    }

    [Fact]
    public async Task An_interrupted_job_that_needs_recovery_reads_Not_verified_as_on_its_job_page()
    {
        using var ctx = Page(Alpha);
        var plan = new ScenarioPlan([Guid.NewGuid()], ["alpha"], [4096], 1, false);
        // Saved Running with restoration Pending, and no runner: the job lost its runner part way.
        var lost = new ScenarioJob(Guid.NewGuid(), plan, [], DateTimeOffset.UtcNow.AddHours(-1), "Running", "Pending", "node-a", SuiteName: "Lost suite");
        await _store.SaveScenarioJobAsync(lost);
        string key = lost.Id.ToString("N");

        var page = ctx.Render<BenchmarkJobs>();
        page.WaitForAssertion(() => Assert.NotNull(page.Find($"[data-testid=runner-job-{key}]")));

        Assert.Equal("Not verified", page.Find($"[data-testid=runner-job-restoration-{key}]").TextContent.Trim());
        var state = page.Find($"[data-testid=runner-job-state-{key}]");
        Assert.Equal("Interrupted", state.TextContent.Trim());
        Assert.Contains("c-st--failed", state.ClassName, StringComparison.Ordinal); // the job page's tone (JobWords)
        Assert.NotEmpty(page.FindAll($"[data-testid=runner-job-recover-{key}]"));
    }

    [Fact]
    public async Task No_current_job_is_an_empty_state_that_leads_to_all_jobs()
    {
        using var ctx = Page(Alpha);
        var plan = new ScenarioPlan([Guid.NewGuid()], ["alpha"], [4096], 1, false);
        await _store.SaveScenarioJobAsync(new ScenarioJob(Guid.NewGuid(), plan, [], DateTimeOffset.UtcNow, "Completed", "Verified", "node-a"));
        var page = ctx.Render<BenchmarkJobs>();
        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=runner-jobs-empty]")));
        Assert.Equal("jobs#all", page.Find("[data-testid=runner-jobs-empty] a").GetAttribute("href"));
        Assert.Equal("jobs#all", page.Find("[data-testid=runner-all-jobs]").GetAttribute("href"));
    }

    [Fact]
    public async Task Execution_records_are_read_on_the_job_page_so_the_runner_has_no_records_drawer()
    {
        using var ctx = Page(Alpha);
        var scenario = new ScenarioRevision(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, "Summarize", "Summarize a memo", "Summarize this memo in one line.");
        await _store.SaveExecutionAsync(new ScenarioExecution(Guid.NewGuid(), scenario, Alpha, DateTimeOffset.UtcNow, [], "Failed", DateTimeOffset.UtcNow,
            Note: "Start the model before running a scenario."));
        var page = ctx.Render<BenchmarkJobs>();
        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=runner-all-jobs]")));
        Assert.Empty(page.FindAll("[data-testid=runner-records]"));
        Assert.Empty(page.FindAll("[data-testid=runner-records-drawer]"));

        // The same record on the Evidence Board: its state and note in the grid, its base prompt in the selected trial.
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("jobs?job=standalone");
        var board = ctx.Render<JobResults>();
        board.WaitForAssertion(() => Assert.Contains("Failed", board.Find("[data-testid=jobs-tree]").TextContent, StringComparison.Ordinal));
        Assert.Contains("Start the model before running a scenario.", board.Find("[data-testid=trial-detail]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Summarize this memo in one line.", board.Find("[data-testid=trial-prompt]").TextContent, StringComparison.Ordinal);
    }
}
