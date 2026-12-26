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
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;
using FakeHttpMessageHandler = MirbadLLM.UnitTests.Orchestration.Fakes.FakeHttpMessageHandler;
using FakeModelRegistry = MirbadLLM.UnitTests.Orchestration.Fakes.FakeModelRegistry;
using TestContext = Xunit.TestContext;

#pragma warning disable CA1707 // underscore test names

namespace MirbadLLM.UnitTests.Web;

/// <summary>
/// The Evidence Board as option C's job page (changes.md 4.17 to 4.27): the job bar with two state words, tabs that open
/// from the address, the failed job's What failed and What to do next, every trial a cell with a written state, the
/// three reasons a trial has no result, Settled not verified, the interrupted job's "Check node", Cancel and Retry that
/// ask first and never act on load, the re-run of the deployments without a result, the baseline-only job, All jobs
/// paged and filtered, and the share dialog. Behaviour of the saved records themselves is in JobResultsTests.
/// </summary>
public sealed class EvidenceBoardPageTests : IDisposable
{
    private readonly string _dataPath = Path.Combine(Path.GetTempPath(), "mirbadllm-evidence-" + Guid.NewGuid().ToString("N"));
    private readonly BenchmarkStore _store;
    private readonly FakeModelRegistry _registry;
    private readonly FakeCluster _cluster;
    private readonly FakeSuite _suite;
    private readonly ModelJobService _jobs;
    private readonly Toasts _toasts = new();

    private static readonly ModelDefinition Alpha = new()
    {
        Id = "alpha", ServedName = "Alpha 8B", ModelPath = "Alpha", MemoryBudgetGiB = 20, MaxModelLen = 16_384, Placement = new ModelPlacement("node-a"),
    };

    private static readonly ModelDefinition Beta = Alpha with { Id = "beta", ServedName = "Beta 4B", Placement = new ModelPlacement("node-b") };

    private static readonly ModelDefinition Gamma = Alpha with { Id = "gamma", ServedName = "Gamma 3B" };

    private static readonly ScenarioRevision First = new(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, "Summarize", "Summarize a memo", "Summarize this memo in one line.");
    private static readonly ScenarioRevision Second = new(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, "Extract", "Extract fields", "Extract these.");

    public EvidenceBoardPageTests()
    {
        var options = Options.Create(new MirbadLLMOptions { DataPath = _dataPath, VllmImage = "default-image" });
        _store = new BenchmarkStore(options);
        _registry = new FakeModelRegistry().Add(Alpha).Add(Beta);
        _cluster = new FakeCluster().Running(Alpha);
        _suite = new FakeSuite(_cluster);
        _jobs = new ModelJobService(_registry, _cluster, _cluster, _suite, _store, new MaintenanceModeService(options), new FakeMetricsHistory(),
            new FakeGpu(0), new StartupTimeTracker(), options, new ModelJobOptions(), NullLogger<ModelJobService>.Instance, new ContainerNetworkTargets(),
            scenarioFit: (node, request, _) => Task.FromResult<NodeFitResult?>(new()
            {
                NodeId = node, Model = MemoryModel.Unified, FreeGiB = 100, NeedGiB = request.Definition!.MemoryBudgetGiB, Fits = true,
                FitsPhysicalCapacity = true, Message = "100 GiB free",
            }),
            scenarioRouterStats: new IdleRouter());
    }

    private sealed class IdleRouter : IRouterStats
    {
        public IReadOnlyList<RouterModelStats> Snapshot() => [];
    }

    public void Dispose()
    {
        _suite.ScenarioGate?.TrySetResult();
        if (Directory.Exists(_dataPath)) Directory.Delete(_dataPath, recursive: true);
    }

    private BunitContext Page(string address, Dictionary<string, string?>? config = null, HttpMessageHandler? http = null, UserRole? role = null)
    {
        var ctx = new BunitContext();
        if (role is { } signedIn) ctx.SignIn(signedIn);
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelRegistry>(_registry);
        ctx.Services.AddSingleton(_jobs);
        ctx.Services.AddSingleton(_store);
        ctx.Services.AddSingleton(_toasts);
        ctx.Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(config ?? []).Build());
        var client = ctx.Services.AddHttpClient(AlmanacPublisher.ClientName);
        if (http is not null) client.ConfigurePrimaryHttpMessageHandler(() => http);
        ctx.Services.AddSingleton<AlmanacPublisher>();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo(address);
        return ctx;
    }

    private static ScenarioTrial Ok(int window, int repetition, double elapsed = 4) =>
        new(window, repetition, new ScenarioSample(elapsed, 0.5, 900, 351, "answer", "stop"), null);

    private static ScenarioJob Job(string evaluation, string restoration, IReadOnlyList<Guid>? revisions = null, IReadOnlyList<string>? models = null,
        IReadOnlyList<int>? windows = null, int repetitions = 2, string? node = "node-a") =>
        new(Guid.NewGuid(), new ScenarioPlan(revisions ?? [First.Revision], models ?? ["alpha", "beta"], windows ?? [4096, 8192], repetitions, PresetProtocol: false),
            [], DateTimeOffset.UtcNow.AddMinutes(-5), evaluation, restoration, node, SuiteName: "Memo suite");

    private static ScenarioExecution Execution(Guid job, ModelDefinition model, ScenarioRevision scenario, IReadOnlyList<ScenarioTrial> trials,
        string status = "Completed", IReadOnlyList<int>? windows = null, int repetitions = 2, string? note = null) =>
        new(Guid.NewGuid(), scenario, model, DateTimeOffset.UtcNow.AddMinutes(-4), trials, status, DateTimeOffset.UtcNow.AddMinutes(-3), note, JobId: job)
        {
            Protocol = new ScenarioProtocol(windows ?? [4096, 8192], repetitions, null, false),
        };

    private static string Text(IRenderedComponent<JobResults> page, string testId) => page.Find($"[data-testid={testId}]").TextContent;

    [Fact]
    public async Task DeleteJob_CountsWhatGoes_DeletesNothingBeforeTheConfirm_AndLeavesTheGoneJobsAddress()
    {
        var job = Job("Completed", "Verified");
        var other = Job("Completed", "Verified");
        await _store.SaveScenarioJobAsync(job);
        await _store.SaveScenarioJobAsync(other);
        await _store.SaveExecutionAsync(Execution(job.Id, Alpha, First, [Ok(4096, 1), Ok(4096, 2)]));
        using var ctx = Page($"jobs?job={job.Id:N}");
        var page = ctx.Render<JobResults>();

        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=job-delete]")));
        await page.ClickAtAsync("[data-testid=job-delete]");
        page.WaitForAssertion(() => Assert.Equal("1 result, 2 evidence items, 1 job", Text(page, "evidence-delete-goes").Trim()));
        Assert.Equal(2, (await _store.ScenarioJobsAsync(TestContext.Current.CancellationToken)).Count);

        await page.ClickAtAsync("[data-testid=evidence-delete-dialog-confirm]");
        page.WaitForAssertion(() => Assert.DoesNotContain(job.Id.ToString("N"), ctx.Services.GetRequiredService<NavigationManager>().Uri, StringComparison.Ordinal));
        Assert.Equal(other.Id, Assert.Single(await _store.ScenarioJobsAsync(TestContext.Current.CancellationToken)).Id);
    }

    [Fact]
    public async Task ClearTheBoard_SaysWhatStays_AndARunningJobCannotBeDeleted()
    {
        var running = Job("Queued", "Waiting");
        var done = Job("Completed", "Verified");
        await _store.SaveScenarioJobAsync(running);
        await _store.SaveScenarioJobAsync(done);
        using var ctx = Page($"jobs?job={done.Id:N}#all");
        var page = ctx.Render<JobResults>();

        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=jobs-clear-board]")));
        await page.ClickAtAsync($"[data-testid=job-delete-{running.Id:N}]");
        page.WaitForAssertion(() => Assert.Equal("Off: it is running or waits for recovery.", Text(page, "evidence-delete-dialog-why").Trim()));
        Assert.True(page.Find("[data-testid=evidence-delete-dialog-confirm]").HasAttribute("disabled"));

        await page.ClickAtAsync("[data-testid=jobs-clear-board]");
        page.WaitForAssertion(() => Assert.Contains("1 running or waiting for recovery", Text(page, "evidence-delete-kept"), StringComparison.Ordinal));
        await page.ClickAtAsync("[data-testid=evidence-delete-dialog-confirm]");
        page.WaitForAssertion(() => Assert.Empty(page.FindAll($"[data-testid=job-{done.Id:N}]")));
        Assert.Equal(running.Id, Assert.Single(await _store.ScenarioJobsAsync(TestContext.Current.CancellationToken)).Id);
    }

    [Fact]
    public async Task AViewer_SeesNoDeleteOnTheBoard()
    {
        var done = Job("Completed", "Verified");
        await _store.SaveScenarioJobAsync(done);
        using var ctx = Page($"jobs?job={done.Id:N}#all", role: UserRole.Viewer);
        var page = ctx.Render<JobResults>();
        page.WaitForAssertion(() => Assert.NotNull(page.Find($"[data-testid=job-{done.Id:N}]")));
        Assert.Empty(page.FindAll($"button[data-testid=job-delete], button[data-testid=jobs-clear-board], button[data-testid=job-delete-{done.Id:N}]"));
    }

    [Fact]
    public async Task AFailedJob_OpensOnWhatFailed_AndTheAddressOpensATab()
    {
        var job = Job("Failed", "Verified");
        await _store.SaveScenarioJobAsync(job);
        // The saved error carries the runtime's raw body; the page shows its message, one sentence, never the JSON (XC-05).
        await _store.SaveExecutionAsync(Execution(job.Id, Alpha, First, [Ok(4096, 1), new ScenarioTrial(4096, 2, null, """The model returned HTTP 500: {"error":{"message":"Out of memory."}}""")], "Failed"));

        using (var ctx = Page($"jobs?job={job.Id:N}"))
        {
            var page = ctx.Render<JobResults>();
            page.WaitForAssertion(() => Assert.Equal("true", page.Find("#tab-failed").GetAttribute("aria-selected")));
            // The job's outcome and its serving restoration are two words in the bar (changes.md 4.19).
            Assert.Equal("Failed", Text(page, "job-outcome").Trim());
            Assert.Equal("Restoration: Restored", Text(page, "job-restoration").Trim());
            Assert.Equal(["failed", "trials", "compare", "outputs", "all"], page.FindAll("[role=tab]").Select(t => t.Id!["tab-".Length..]));
            Assert.Equal("tabpanel-failed", page.Find("[role=tabpanel]").Id);
            // The step where the job stopped is marked, and the reason is in the table, not a tooltip.
            Assert.Contains("Failed at 4K·2", page.Find("[data-testid=failed-steps] [aria-current=step]").TextContent, StringComparison.Ordinal);
            Assert.Contains("Trial 4K·2 failed: The model returned HTTP 500: Out of memory.", Text(page, "failed-alpha"), StringComparison.Ordinal);
            Assert.DoesNotContain("memory..", Text(page, "failed-alpha"), StringComparison.Ordinal);
            Assert.DoesNotContain("{", Text(page, "failed-alpha"), StringComparison.Ordinal);
            Assert.Contains("Not reached", Text(page, "failed-beta"), StringComparison.Ordinal);
        }

        using (var ctx = Page($"jobs?job={job.Id:N}#trials"))
        {
            var page = ctx.Render<JobResults>();
            page.WaitForAssertion(() => Assert.Equal("true", page.Find("#tab-trials").GetAttribute("aria-selected")));
        }

        using (var ctx = Page($"jobs?job={job.Id:N}#recover"))
        {
            var page = ctx.Render<JobResults>();
            page.WaitForAssertion(() => Assert.Equal("true", page.Find("#tab-failed").GetAttribute("aria-selected")));
            Assert.Equal("recover", page.Find("[data-testid=recover]").Id);
        }

        using (var ctx = Page(ObjectLinks.AllJobs))
        {
            var page = ctx.Render<JobResults>();
            page.WaitForAssertion(() => Assert.Equal("true", page.Find("#tab-all").GetAttribute("aria-selected")));
            Assert.NotNull(page.Find($"[data-testid=job-{job.Id:N}]"));
        }
    }

    [Fact]
    public async Task EveryTrialIsACellWithAWrittenState_TheReasonsAreWritten_AndAWholeSkippedWindowIsOneWideCell()
    {
        var job = Job("Failed", "Verified", revisions: [First.Revision, Second.Revision]);
        await _store.SaveScenarioJobAsync(job);
        var run = Execution(job.Id, Alpha, First, [Ok(4096, 1), new ScenarioTrial(4096, 2, null, "HTTP 500"),
            new ScenarioTrial(8192, 0, null, "Skipped: unsupported context or insufficient room for output.")], "Partial");
        var cut = Execution(job.Id, Alpha, Second, [Ok(4096, 1)], "Completed");
        await _store.SaveExecutionAsync(run);
        await _store.SaveExecutionAsync(cut);
        using var ctx = Page($"jobs?job={job.Id:N}#trials");

        var page = ctx.Render<JobResults>();
        page.WaitForAssertion(() => Assert.NotNull(page.Find($"[data-testid='trial-{run.Id:N}-4096-1']")));
        string Cell(string key, int window, int repetition) => page.Find($"[data-testid='trial-{key}-{window}-{repetition}']").TextContent;
        Assert.Contains("Done", Cell(run.Id.ToString("N"), 4096, 1), StringComparison.Ordinal);
        Assert.Contains("Failed", Cell(run.Id.ToString("N"), 4096, 2), StringComparison.Ordinal);
        Assert.Contains("Skipped", Cell(run.Id.ToString("N"), 8192, 0), StringComparison.Ordinal);
        Assert.Contains("whole 8K window", Cell(run.Id.ToString("N"), 8192, 0), StringComparison.Ordinal);
        Assert.Equal("2", page.Find($"[data-testid='trial-{run.Id:N}-8192-0']").ParentElement!.GetAttribute("colspan"));
        Assert.Contains("Not reached", Cell(cut.Id.ToString("N"), 8192, 1), StringComparison.Ordinal);
        Assert.Contains("Not reached", Cell($"beta|{First.Revision:N}", 4096, 1), StringComparison.Ordinal);
        // No state or reason lives in a tooltip (EB-08).
        Assert.Empty(page.FindAll(".c-ocard[title]"));

        // On load the failed trial is the selected one, a pressed button, its reason under the grid.
        Assert.Equal("true", page.Find($"[data-testid='trial-{run.Id:N}-4096-2']").GetAttribute("aria-pressed"));
        Assert.Contains("HTTP 500", Text(page, "trial-reason"), StringComparison.Ordinal);

        // The reasons a trial has no result are written (missed.md 4.9).
        async Task<string> Reason(string key, int window, int repetition)
        {
            await page.Find($"[data-testid='trial-{key}-{window}-{repetition}']").ClickAsync(new MouseEventArgs());
            page.WaitForAssertion(() => Assert.Equal("true", page.Find($"[data-testid='trial-{key}-{window}-{repetition}']").GetAttribute("aria-pressed")));
            return Text(page, "trial-reason");
        }

        Assert.Equal("The job stopped before this trial.", await Reason($"beta|{First.Revision:N}", 4096, 1));
        Assert.Equal("No record: the execution ended before this trial.", await Reason(cut.Id.ToString("N"), 8192, 1));
        Assert.Contains("unsupported context", await Reason(run.Id.ToString("N"), 8192, 0), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnInterruptedJob_ReadsNotVerified_OffersCheckNode_AndNoCancel()
    {
        var job = Job("Running", "Pending");
        await _store.SaveScenarioJobAsync(job);
        using var ctx = Page($"jobs?job={job.Id:N}");

        var page = ctx.Render<JobResults>();
        page.WaitForAssertion(() => Assert.Equal("Interrupted", Text(page, "job-outcome").Trim()));
        Assert.Equal("Restoration: Not verified", Text(page, "job-restoration").Trim());
        Assert.Equal("services?node=node-a", page.Find("[data-testid=job-check-node]").GetAttribute("href"));
        Assert.Contains("Check node-a", Text(page, "job-check-node"), StringComparison.Ordinal);
        Assert.Equal("No Cancel: nothing runs this job.", Text(page, "job-no-cancel"));
        Assert.Empty(page.FindAll("[data-testid=job-cancel]"));
        Assert.Empty(page.FindAll("[data-testid=job-retry]"));
        Assert.Empty(page.FindAll("[data-testid=job-rerun]"));

        await page.Find("#tab-trials").ClickAsync(new MouseEventArgs());
        await page.Find($"[data-testid='trial-alpha|{First.Revision:N}-4096-1']").ClickAsync(new MouseEventArgs());
        page.WaitForAssertion(() => Assert.Equal("No live runner: the job was interrupted before this trial.", Text(page, "trial-reason")));
    }

    [Fact]
    public async Task WhatToDoNext_SaysWhatHappensToTheFinishedResults_AndNeverCountsZero()
    {
        // No trial finished: an interrupted job with no record.
        var none = Job("Running", "Pending");
        await _store.SaveScenarioJobAsync(none);
        // One and two finished trials: failed jobs.
        var one = Job("Failed", "Verified");
        await _store.SaveScenarioJobAsync(one);
        await _store.SaveExecutionAsync(Execution(one.Id, Alpha, First, [Ok(4096, 1), new ScenarioTrial(4096, 2, null, "HTTP 500")], "Failed"));
        var two = Job("Failed", "Verified");
        await _store.SaveScenarioJobAsync(two);
        await _store.SaveExecutionAsync(Execution(two.Id, Alpha, First, [Ok(4096, 1), Ok(4096, 2), new ScenarioTrial(8192, 1, null, "HTTP 500")], "Failed"));

        foreach (var (job, words) in new[]
        {
            (none, "No trial of this job finished, so it has no result to compare or share."),
            (one, "The one finished result stays and can be compared and shared as it is."),
            (two, "The 2 finished results stay and can be compared and shared as they are."),
        })
        {
            using var ctx = Page($"jobs?job={job.Id:N}#recover");
            var page = ctx.Render<JobResults>();
            page.WaitForAssertion(() => Assert.Equal(words, page.Find("[data-testid=recover] .c-cf").TextContent.Trim()));
        }
    }

    [Fact]
    public async Task ADeploymentBackOnANodeThatNeedsRecovery_ReadsSettledNotVerified_AndRetryAsksFirst()
    {
        var job = Job("Failed", JobRecovery.RecoveryRequired, models: ["alpha"], windows: [4096], repetitions: 1) with
        {
            RecoveryNote = "Gamma 3B did not return to Ready within 300 s.",
            Roster = new ScenarioRoster([Gamma], [], ["alpha", "gamma"], ["gamma"]),
        };
        await _store.SaveScenarioJobAsync(job);
        await _store.SaveExecutionAsync(Execution(job.Id, Alpha, First, [Ok(4096, 1)], windows: [4096], repetitions: 1));
        using var ctx = Page($"jobs?job={job.Id:N}");

        var page = ctx.Render<JobResults>();
        page.WaitForAssertion(() => Assert.Equal("true", page.Find("#tab-failed").GetAttribute("aria-selected")));
        Assert.Equal("Restoration: Needs recovery", Text(page, "job-restoration").Trim());
        Assert.Contains("Settled, not verified", Text(page, "failed-alpha"), StringComparison.Ordinal);
        // A model the job paused without testing it is named, with its own restoration (missed.md 4.8).
        Assert.Contains("not under test", Text(page, "failed-gamma"), StringComparison.Ordinal);
        Assert.Contains("Needs recovery", Text(page, "failed-gamma"), StringComparison.Ordinal);
        Assert.Contains("Gamma 3B did not return to Ready within 300 s.", Text(page, "recover"), StringComparison.Ordinal);
        Assert.Equal("services?node=node-a", page.Find("[data-testid=recover-services]").GetAttribute("href"));
        Assert.Equal("models/gamma/logs", page.Find("[data-testid=recover-logs]").GetAttribute("href"));

        // Nothing acts on load: the dialog is closed and the record is as saved.
        Assert.Equal("false", page.Find("[data-testid=job-retry-dialog]").GetAttribute("data-open"));
        Assert.Equal(JobRecovery.RecoveryRequired, Assert.Single(await _store.ScenarioJobsAsync(TestContext.Current.CancellationToken)).Restoration);
        await page.Find("[data-testid=job-retry]").ClickAsync(new MouseEventArgs());
        page.WaitForAssertion(() => Assert.Equal("true", page.Find("[data-testid=job-retry-dialog]").GetAttribute("data-open")));
        Assert.Contains("Retry serving restoration on node-a?", Text(page, "job-retry-dialog"), StringComparison.Ordinal);
        Assert.Contains("not known here", Text(page, "job-retry-fit-unknown"), StringComparison.Ordinal); // no fit preview in this host: no figure is made up
        Assert.Equal(JobRecovery.RecoveryRequired, Assert.Single(await _store.ScenarioJobsAsync(TestContext.Current.CancellationToken)).Restoration);
    }

    [Fact]
    public async Task ARunningJob_CancelAsksFirst_AndNothingActsOnLoad()
    {
        var ct = TestContext.Current.CancellationToken;
        var revision = await _store.SaveRevisionAsync(null, "Summarize", "Summarize a memo", "Summarize this.", ct);
        var plan = new ScenarioPlan([revision.Revision], [Beta.Id], [4096], 2, false);
        var preview = await _jobs.PreviewScenarioPlanAsync(plan, ct);
        _suite.ScenarioEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _suite.ScenarioGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var id = await _jobs.QueueScenarioPlanAsync(plan, [.. preview.SelectMany(p => p.Pauses)], ct);
        await _suite.ScenarioEntered.Task.WaitAsync(ct);
        using var ctx = Page(ObjectLinks.Job(id));

        var page = ctx.Render<JobResults>();
        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=job-cancel]")));
        Assert.Equal("Running", Text(page, "job-outcome").Trim());
        Assert.Equal("status", page.Find("[data-testid=job-stamp]").GetAttribute("role"));
        Assert.Contains("now 4K·1 on Beta 4B", Text(page, "trials-note"), StringComparison.Ordinal);
        Assert.True(_jobs.IsScenarioPlanRunning(id));

        await page.Find("[data-testid=job-cancel]").ClickAsync(new MouseEventArgs());
        page.WaitForAssertion(() => Assert.Equal("true", page.Find("[data-testid=job-cancel-dialog]").GetAttribute("data-open")));
        Assert.Contains("cannot be undone", Text(page, "job-cancel-dialog"), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("No trial is done yet; the trials not yet started are recorded as Not reached.", Text(page, "job-cancel-dialog"), StringComparison.Ordinal);
        Assert.True(_jobs.IsScenarioPlanRunning(id)); // asking does not cancel

        await page.Find("[data-testid=job-cancel-dialog-confirm]").ClickAsync(new MouseEventArgs());
        page.WaitForAssertion(() => Assert.Contains(_toasts.Entries, t => t.Outcome.Text.StartsWith("Cancelling the remaining trials", StringComparison.Ordinal)));
        await _jobs.WhenIdleAsync().WaitAsync(ct);
        Assert.Equal("Cancelled", Assert.Single(await _store.ScenarioJobsAsync(ct)).Evaluation);
    }

    [Fact]
    public async Task ReRun_SaysWhatRuns_AndQueuesTheSameScenariosOnTheDeploymentsWithoutAResult()
    {
        var ct = TestContext.Current.CancellationToken;
        var revision = await _store.SaveRevisionAsync(null, "Summarize", "Summarize a memo", "Summarize this.", ct);
        var job = Job("Failed", "Verified", revisions: [revision.Revision], models: ["beta"], windows: [4096], node: "node-b") with
        {
            Plan = new ScenarioPlan([revision.Revision], ["beta"], [4096], 2, false, IncludeBaseline: true),
        };
        await _store.SaveScenarioJobAsync(job);
        await _store.SaveExecutionAsync(Execution(job.Id, Beta, revision, [Ok(4096, 1), new ScenarioTrial(4096, 2, null, "HTTP 500")], "Failed",
            windows: [4096]));
        using var ctx = Page($"jobs?job={job.Id:N}");

        var page = ctx.Render<JobResults>();
        page.WaitForAssertion(() => Assert.Contains("Re-run 2 trials…", Text(page, "job-rerun"), StringComparison.Ordinal));
        Assert.Contains("Get the 1 missing result", Text(page, "recover-missing"), StringComparison.Ordinal);
        Assert.Single(await _store.ScenarioJobsAsync(ct)); // nothing is queued on load

        await page.Find("[data-testid=job-rerun]").ClickAsync(new MouseEventArgs());
        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll("[data-testid=job-rerun-node]")));
        var dialog = Text(page, "job-rerun-dialog");
        Assert.Contains("Run 2 trials of Memo suite", dialog, StringComparison.Ordinal);
        Assert.Contains("Of these, 1 already has a result here", dialog, StringComparison.Ordinal);
        Assert.Contains("No technical baseline is taken.", dialog, StringComparison.Ordinal);
        Assert.Contains("The one result of this job is kept, and the new job is listed under All jobs.", dialog, StringComparison.Ordinal);
        Assert.Contains("node-b:", Text(page, "job-rerun-node"), StringComparison.Ordinal);
        Assert.Single(await _store.ScenarioJobsAsync(ct)); // asking does not queue

        page.WaitForAssertion(() => Assert.False(page.Find("[data-testid=job-rerun-dialog-confirm]").HasAttribute("disabled")));
        await page.Find("[data-testid=job-rerun-dialog-confirm]").ClickAsync(new MouseEventArgs());
        page.WaitForAssertion(() => Assert.Equal("false", page.Find("[data-testid=job-rerun-dialog]").GetAttribute("data-open")));
        await _jobs.WhenIdleAsync().WaitAsync(ct);
        var queued = (await _store.ScenarioJobsAsync(ct)).Single(j => j.Id != job.Id);
        Assert.Equal(["beta"], queued.Plan.ModelIds);
        Assert.Equal(job.Plan.Revisions, queued.Plan.Revisions);
        Assert.Equal(job.Plan.Windows, queued.Plan.Windows);
        Assert.Equal(job.Plan.Repetitions, queued.Plan.Repetitions);
        Assert.False(queued.Plan.IncludeBaseline);
        Assert.Contains(_toasts.Entries, t => t.Outcome.Text.StartsWith("2 trials queued as a new job.", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ABaselineOnlyJob_SaysBaselineOnlyWhereOthersCountTrials()
    {
        var job = Job("Completed", "Verified", revisions: [], models: ["beta"], windows: [4096], repetitions: 1) with
        {
            Plan = new ScenarioPlan([], ["beta"], [4096], 1, true, IncludeBaseline: true),
            Baselines = [new ScenarioBaseline("beta", 4096, Results.Make(42, 230), null)],
        };
        await _store.SaveScenarioJobAsync(job);
        using var ctx = Page($"jobs?job={job.Id:N}");

        var page = ctx.Render<JobResults>();
        page.WaitForAssertion(() => Assert.Equal("true", page.Find("#tab-baseline").GetAttribute("aria-selected")));
        Assert.Equal("baseline only", Text(page, "job-tab-trials-count"));
        Assert.Equal("1/1", Text(page, "job-tab-baseline-count"));
        Assert.Contains("baseline only · 1 measurement", Text(page, "job-stamp"), StringComparison.Ordinal);
        Assert.Contains("42", Text(page, "baseline"), StringComparison.Ordinal);
        Assert.DoesNotContain("0/0", page.Markup, StringComparison.Ordinal);

        await page.Find("#tab-all").ClickAsync(new MouseEventArgs());
        var row = Text(page, $"job-{job.Id:N}");
        Assert.Contains("baseline only", row, StringComparison.Ordinal);
        Assert.Contains("1 measurement, no trials to count", row, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AllJobs_IsTheOneListOfJobs_PagedAndFiltered()
    {
        var ct = TestContext.Current.CancellationToken;
        var failed = Job("Failed", "Verified");
        await _store.SaveScenarioJobAsync(failed);
        for (int i = 0; i < 9; i++)
            await _store.SaveScenarioJobAsync(Job("Completed", "Verified") with { StartedAt = DateTimeOffset.UtcNow.AddHours(-i - 1) });
        await _store.SaveExecutionAsync(new ScenarioExecution(Guid.NewGuid(), Second, Beta, DateTimeOffset.UtcNow.AddDays(-3), [Ok(8192, 1)], "Completed", DateTimeOffset.UtcNow.AddDays(-3)));
        using var ctx = Page(ObjectLinks.AllJobs);

        var page = ctx.Render<JobResults>();
        page.WaitForAssertion(() => Assert.Equal("10 jobs · newest first", Text(page, "jobs-count")));
        Assert.Equal(8, page.FindAll("[data-testid=jobs-groups] tbody tr").Count);
        Assert.Contains("of 11", Text(page, "jobs-pager-range"), StringComparison.Ordinal);
        Assert.Equal("jobs?job=standalone", page.Find("[data-testid=jobs-standalone-link]").GetAttribute("href"));

        page.Find("[data-testid=jobs-state]").Change("Failed");
        // The filter re-renders the list; wait for it (the page's own refresh can land in between on a busy runner).
        page.WaitForAssertion(() => Assert.Equal($"job-{failed.Id:N}", Assert.Single(page.FindAll("[data-testid=jobs-groups] tbody tr")).GetAttribute("data-testid")));
        Assert.Contains("Failed · 1", page.Find("[data-testid=jobs-state]").TextContent, StringComparison.Ordinal);

        page.Find("[data-testid=jobs-state]").Change("");
        page.Find("[data-testid=jobs-suite]").Change("standalone");
        page.WaitForAssertion(() => Assert.Equal("job-standalone", Assert.Single(page.FindAll("[data-testid=jobs-groups] tbody tr")).GetAttribute("data-testid")));

        page.Find("[data-testid=jobs-suite]").Change("");
        page.Find("[data-testid=jobs-find]").Input("no such job");
        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=jobs-clear]")));
        await page.Find("[data-testid=jobs-clear]").ClickAsync(new MouseEventArgs());
        page.WaitForAssertion(() => Assert.Equal(8, page.FindAll("[data-testid=jobs-groups] tbody tr").Count));
        Assert.Equal(10, (await _store.ScenarioJobsAsync(ct)).Count);
    }

    [Fact]
    public async Task AllJobs_FiltersByModel_FromTheAddress_ShowsWhichModel_KeepsTheOtherFilters_AndSaysWhenTheModelHasNoJobs()
    {
        // Owner decision of phase 4 (NAV-01, NAV-04): jobs?model=<id>#all, the address ObjectLinks.AllJobsOf builds.
        var withAlpha = Job("Failed", "Verified", models: ["alpha"]);
        var withBeta = Job("Completed", "Verified", models: ["beta"]) with { StartedAt = DateTimeOffset.UtcNow.AddHours(-1) };
        var withBoth = Job("Completed", "Verified") with { StartedAt = DateTimeOffset.UtcNow.AddHours(-2) };
        await _store.SaveScenarioJobAsync(withAlpha);
        await _store.SaveScenarioJobAsync(withBeta);
        await _store.SaveScenarioJobAsync(withBoth);
        _registry.Add(Gamma); // registered, in no job
        using var ctx = Page(ObjectLinks.AllJobsOf("alpha"));
        var nav = ctx.Services.GetRequiredService<NavigationManager>();

        var page = ctx.Render<JobResults>();
        page.WaitForAssertion(() => Assert.Equal("2 jobs with Alpha 8B · newest first", Text(page, "jobs-count")));
        Assert.Equal("true", page.Find("#tab-all").GetAttribute("aria-selected"));
        Assert.Equal([$"job-{withAlpha.Id:N}", $"job-{withBoth.Id:N}"], page.FindAll("[data-testid=jobs-groups] tbody tr").Select(r => r.GetAttribute("data-testid")));
        // The filter is visible: the picker names the model; the bar shows the newest job with it.
        var picked = page.Find("[data-testid=jobs-model] option[selected]");
        Assert.Equal("alpha", picked.GetAttribute("value"));
        Assert.Equal("Alpha 8B · 2 jobs", picked.TextContent);
        Assert.Contains("c-sel", page.Find($"[data-testid=job-{withAlpha.Id:N}]").ClassName, StringComparison.Ordinal);

        // The page's other filters still apply on top of the model.
        page.Find("[data-testid=jobs-state]").Change("Completed");
        page.WaitForAssertion(() => Assert.Equal($"job-{withBoth.Id:N}", Assert.Single(page.FindAll("[data-testid=jobs-groups] tbody tr")).GetAttribute("data-testid")));
        page.Find("[data-testid=jobs-state]").Change("");

        // Picking another model, then All models, changes the address and keeps the tab.
        await page.InvokeAsync(() => page.Find("[data-testid=jobs-model]").Change("beta"));
        Assert.EndsWith(ObjectLinks.AllJobsOf("beta"), nav.Uri, StringComparison.Ordinal);
        page.WaitForAssertion(() => Assert.Equal("2 jobs with Beta 4B · newest first", Text(page, "jobs-count")));
        await page.InvokeAsync(() => page.Find("[data-testid=jobs-model]").Change(""));
        Assert.EndsWith(ObjectLinks.AllJobs, nav.Uri, StringComparison.Ordinal);
        page.WaitForAssertion(() => Assert.Equal("3 jobs · newest first", Text(page, "jobs-count")));
        Assert.Equal("true", page.Find("#tab-all").GetAttribute("aria-selected"));

        // A model in no job says so plainly, with the way back to every model.
        nav.NavigateTo(ObjectLinks.AllJobsOf("gamma"));
        page.WaitForAssertion(() => Assert.Equal("No job has run Gamma 3B", page.Find("[data-testid=jobs-model-empty] h3").TextContent));
        Assert.Contains("None of the 3 saved jobs has a deployment of Gamma 3B.", Text(page, "jobs-model-empty"), StringComparison.Ordinal);
        Assert.Equal(ObjectLinks.AllJobs, page.Find("[data-testid=jobs-model-clear]").GetAttribute("href"));
        Assert.Equal("Gamma 3B · no jobs", page.Find("[data-testid=jobs-model] option[selected]").TextContent);
    }

    [Fact]
    public async Task TheSelectedTrial_ShowsTheBasePrompt_TheExecutionNote_AndMatchOrMismatchPerField()
    {
        var job = Job("Partial", "Verified", models: ["alpha"], windows: [4096], repetitions: 1);
        await _store.SaveScenarioJobAsync(job);
        var trial = Ok(4096, 1) with { Checks = [new AnswerCheck("total", true), new AnswerCheck("currency", false)] };
        var run = Execution(job.Id, Alpha, First, [trial], "Partial", windows: [4096], repetitions: 1, note: "1 of 2 fields did not match.");
        await _store.SaveExecutionAsync(run);
        using var ctx = Page($"jobs?job={job.Id:N}#trials");

        var page = ctx.Render<JobResults>();
        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=trial-checks]")));
        Assert.Contains("Summarize this memo in one line.", Text(page, "trial-prompt"), StringComparison.Ordinal);
        Assert.Equal("Partial: 1 of 2 fields did not match.", Text(page, "trial-note"));
        Assert.Equal("1 of 2 matched", Text(page, "trial-fields"));
        var rows = page.FindAll("[data-testid=trial-checks] tbody tr");
        Assert.Contains("Match", rows.Single(r => r.TextContent.Contains("total", StringComparison.Ordinal)).TextContent, StringComparison.Ordinal);
        Assert.Contains("Mismatch", rows.Single(r => r.TextContent.Contains("currency", StringComparison.Ordinal)).TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SharingATrial_IsADialog_OptionsBesideTheSnapshot_ThatSaysItBecomesPublic()
    {
        var job = Job("Completed", "Verified", models: ["alpha"], windows: [4096], repetitions: 1);
        await _store.SaveScenarioJobAsync(job);
        var run = Execution(job.Id, Alpha, First, [Ok(4096, 1)], windows: [4096], repetitions: 1);
        await _store.SaveExecutionAsync(run);

        // Without a publisher credential Publish is off and says why; the snapshot can still be read and copied.
        using (var ctx = Page($"jobs?job={job.Id:N}#trials"))
        {
            var page = ctx.Render<JobResults>();
            page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=share-open]")));
            Assert.Equal("false", page.Find("[data-testid=share-dialog]").GetAttribute("data-open"));
            await page.Find("[data-testid=share-open]").ClickAsync(new MouseEventArgs());
            page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=share-publish-no-credential]")));
            Assert.Contains("Share this trial · 4K·1 of Alpha 8B", Text(page, "share-dialog"), StringComparison.Ordinal);
            Assert.NotNull(page.Find("[data-testid=share-options] textarea[maxlength='512']"));
            Assert.Contains("\"kind\": \"scenario\"", Text(page, "share-publish-json"), StringComparison.Ordinal);
            Assert.True(page.Find("[data-testid=share-dialog-confirm]").HasAttribute("disabled"));
            Assert.Equal("Off: no publisher credential.", Text(page, "share-dialog-why"));
        }

        // With one, the line that it becomes visible to everyone stands before Publish; a refusal stays in the dialog.
        using var http = new FakeHttpMessageHandler { Handler = _ => new HttpResponseMessage(System.Net.HttpStatusCode.Conflict) };
        using (var ctx = Page($"jobs?job={job.Id:N}#trials", new() { ["MirbadLLM:Almanac:PublisherToken"] = "test-only" }, http))
        {
            var page = ctx.Render<JobResults>();
            page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=share-open]")));
            await page.Find("[data-testid=share-open]").ClickAsync(new MouseEventArgs());
            page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=share-publish-visible]")));
            Assert.Contains("visible to everyone", Text(page, "share-publish-visible"), StringComparison.Ordinal);
            Assert.NotNull(page.Find("[data-testid=share-publish-withdraw-check]"));
            Assert.Empty(http.Requests);
            await page.Find("[data-testid=share-dialog-confirm]").ClickAsync(new MouseEventArgs());
            page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=share-dialog-refusal]")), TimeSpan.FromSeconds(5));
            Assert.Equal("true", page.Find("[data-testid=share-dialog]").GetAttribute("data-open"));
        }
    }
}
