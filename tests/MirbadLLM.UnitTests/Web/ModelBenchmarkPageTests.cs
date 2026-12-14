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
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;
using FakeHttpMessageHandler = MirbadLLM.UnitTests.Orchestration.Fakes.FakeHttpMessageHandler;
using FakeModelRegistry = MirbadLLM.UnitTests.Orchestration.Fakes.FakeModelRegistry;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The Benchmark page in option C (changes.md 4.1 to 4.6, 4.9, 4.10): the start form or the running card, one Cancel for
/// its own benchmark that asks first, another job named and linked, a refused start kept in its dialog, the Runs card's
/// parts, and publish and withdraw through dialogs. Nothing starts or cancels on load.
/// </summary>
public sealed class ModelBenchmarkPageTests : IDisposable
{
    private readonly string _dataPath = Path.Combine(Path.GetTempPath(), "mirbadllm-bench-page-" + Guid.NewGuid().ToString("N"));

    private static readonly ModelDefinition Qwen = new() { Id = "qwen", ServedName = "Qwen", ModelPath = "Qwen", MemoryBudgetGiB = 44 };
    private static readonly ModelDefinition Coder = new() { Id = "coder", ServedName = "Coder 30B", ModelPath = "Coder", MemoryBudgetGiB = 20 };

    private sealed record Harness(BunitContext Ctx, ModelJobService Jobs, BenchmarkStore Store, FakeSuite Suite, FakeHttpMessageHandler Http) : IDisposable
    {
        public void Dispose()
        {
            Suite.Gate?.TrySetResult();
            Jobs.WhenIdleAsync().Wait(TimeSpan.FromSeconds(10)); // a released job saves its run; let it finish before the folder goes
            Ctx.Dispose();
            Http.Dispose();
        }
    }

    public void Dispose()
    {
        if (Directory.Exists(_dataPath))
        {
            Directory.Delete(_dataPath, recursive: true);
        }
    }

    private static BenchmarkRun MakeRun(string id, DateTimeOffset at, BenchmarkResult? result, string? error = null) => new(
        id, "qwen", BenchmarkOrigin.OnDemand, at, at.AddMinutes(6), Qwen, FakeCluster.Hash(Qwen), result, error, Cancelled: false);

    private Harness Create(bool running = true, bool publisher = false, params BenchmarkRun[] runs)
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
            store.SaveBenchmarkAsync(run).GetAwaiter().GetResult();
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

        var http = new FakeHttpMessageHandler();
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelRegistry>(registry);
        ctx.Services.AddSingleton<IModelRuntime>(cluster);
        ctx.Services.AddSingleton<IModelLauncher>(cluster);
        ctx.Services.AddSingleton(jobs);
        ctx.Services.AddSingleton(store);
        ctx.Services.AddSingleton<IMaintenanceMode>(maintenance);
        ctx.Services.AddSingleton<Toasts>();
        ctx.Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(publisher
            ? new Dictionary<string, string?> { ["MirbadLLM:Almanac:PublisherToken"] = "test-only" }
            : []).Build());
        ctx.Services.AddHttpClient(AlmanacPublisher.ClientName).ConfigurePrimaryHttpMessageHandler(() => http);
        ctx.Services.AddSingleton<AlmanacPublisher>();
        return new Harness(ctx, jobs, store, suite, http);
    }

    private static IRenderedComponent<ModelBenchmark> Render(Harness h, string id = "qwen")
    {
        var cut = h.Ctx.Render<ModelBenchmark>(p => p.Add(x => x.Id, id));
        cut.WaitForState(() => cut.FindAll("[data-testid=benchmark-runs], [data-testid=benchmark-not-found]").Count > 0, TimeSpan.FromSeconds(10));
        return cut;
    }

    private static void Part(IRenderedComponent<ModelBenchmark> cut, string part)
    {
        cut.ClickAt($"[data-testid=benchmark-parts-tab-{part}]");
        cut.WaitForState(() => cut.FindAll($"[data-testid=benchmark-part-{part}]").Count > 0, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void IsARebuiltPage_WithTheStartFormBesideTheRunsCard_AndNothingStartsOnLoad()
    {
        using var h = Create();
        var cut = Render(h);

        Assert.True(typeof(ModelBenchmark).IsDefined(typeof(RebuiltPageAttribute), inherit: false));
        Assert.Contains("c-ui", cut.Find("[data-testid=model-benchmark]").ClassName, StringComparison.Ordinal);
        Assert.NotNull(cut.Find("[data-testid=benchmark-start]"));
        Assert.NotNull(cut.Find("[data-testid=benchmark-runs]"));
        Assert.Equal("dialog", cut.Find("[data-testid=run-benchmark]").GetAttribute("aria-haspopup"));
        Assert.Equal("benchmark", cut.Find("[data-testid=run-benchmark]").GetAttribute("data-shortcut"));
        Assert.Empty(h.Jobs.Running);
    }

    [Fact]
    public async Task ARecoveryJobHoldingTheNode_SwitchesRunBenchmarkOff_WithTheReasonAndALinkToTheJob()
    {
        // Owner decision 2 on phase 3: off up front with the reason in words and the job one click away; the service still refuses.
        var ct = Xunit.TestContext.Current.CancellationToken;
        using var h = Create();
        string node = h.Jobs.NodeOf(Qwen);
        var stuck = new ScenarioJob(Guid.NewGuid(), new ScenarioPlan([Guid.NewGuid()], ["coder"], [4096], 1, false), [], DateTimeOffset.UtcNow.AddHours(-1),
            "Failed", JobRecovery.RecoveryRequired, node, SuiteName: "Game build suite", Roster: new ScenarioRoster([Coder], [Coder], ["coder"]));
        await h.Store.SaveScenarioJobAsync(stuck);

        var cut = Render(h);

        Assert.True(cut.Find("[data-testid=run-benchmark]").HasAttribute("disabled"));
        Assert.Equal($"Off: {node} needs recovery.", cut.Find("[data-testid=run-benchmark-why]").TextContent);
        var link = cut.Find("[data-testid=benchmark-recovery] a");
        Assert.Equal(ObjectLinks.JobRecover(stuck.Id), link.GetAttribute("href"));
        Assert.Equal(JobRecovery.Title(stuck), link.TextContent);
        Assert.Contains($"needs recovery and holds {node}. Recover it on its page first.", cut.Find("[data-testid=benchmark-recovery]").TextContent, StringComparison.Ordinal);
        Assert.Equal(ObjectLinks.JobRecover(stuck.Id), cut.Find("[data-testid=benchmark-empty-next]").GetAttribute("href")); // no run yet: the empty state leads there too

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => h.Jobs.StartBenchmarkAsync("qwen", ct));
        Assert.Equal($"A benchmark on {node} is awaiting serving-set recovery.", refused.Message);
        Assert.Empty(h.Jobs.Running);

        // Once the serving set is back (no roster), Run benchmark is on again.
        await h.Store.SaveScenarioJobAsync(stuck with { Restoration = "Verified", Roster = null });
        var again = Render(h);
        Assert.False(again.Find("[data-testid=run-benchmark]").HasAttribute("disabled"));
        Assert.Empty(again.FindAll("[data-testid=benchmark-recovery]"));
    }

    [Fact]
    public void UnknownModel_SaysSo_WithGoToModelsAndTheResultsLibrary()
    {
        using var h = Create();
        var cut = Render(h, "gone");

        var empty = cut.Find("[data-testid=benchmark-not-found]");
        Assert.Contains("No model called \"gone\"", empty.TextContent, StringComparison.Ordinal);
        Assert.Equal(["models", "benchmarks"], empty.QuerySelectorAll("a").Select(a => a.GetAttribute("href")).ToList());
    }

    [Fact]
    public void NoRunsYet_ShowsTheEmptyStateWithItsNextStep_AndTheEstimateWording()
    {
        using var h = Create();
        var cut = Render(h);

        var empty = cut.Find("[data-testid=benchmark-history-empty]");
        Assert.Contains("No benchmarks yet", empty.TextContent, StringComparison.Ordinal);
        Assert.NotNull(empty.QuerySelector("[data-testid=benchmark-empty-run]"));
        Assert.Contains("(estimate; nothing measured yet)", cut.Find("[data-testid=benchmark-estimate]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Pauses the API for every model while it runs (503).", cut.Find("[data-testid=benchmark-pause-short]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void StoppedModel_RunBenchmarkIsOff_WithTheReasonBesideIt()
    {
        using var h = Create(running: false);
        var cut = Render(h);

        var button = cut.Find("[data-testid=run-benchmark]");
        Assert.True(button.HasAttribute("disabled"));
        var why = cut.Find($"#{button.GetAttribute("aria-describedby")}");
        Assert.Equal("Qwen is Stopped. Start it first: a benchmark measures a running model.", why.TextContent);
        Assert.Null(button.GetAttribute("aria-haspopup"));
        // The empty state's own next step stays usable: the Overview, where the model is started.
        Assert.Equal(ObjectLinks.Model("qwen"), cut.Find("[data-testid=benchmark-empty-next]").GetAttribute("href"));
    }

    [Fact]
    public async Task RunBenchmark_AsksFirst_ThenStarts_AndTheRunningCardTakesTheFormsPlace()
    {
        using var h = Create();
        var cut = Render(h);

        cut.ClickAt("[data-testid=run-benchmark]");
        cut.WaitForAssertion(() => Assert.Equal("true", cut.Find("[data-testid=benchmark-dialog]").GetAttribute("data-open")), TimeSpan.FromSeconds(5));
        Assert.Empty(h.Jobs.Running);
        cut.WaitForAssertion(() => Assert.False(cut.Find("[data-testid=benchmark-dialog-confirm]").HasAttribute("disabled")), TimeSpan.FromSeconds(5));
        // No node-scoped pauses here: the dialog says the whole API pauses, and names nothing that keeps serving.
        Assert.Contains("Clients of every model get 503", cut.Find("[data-testid=benchmark-dialog-maintenance]").TextContent, StringComparison.Ordinal);

        await cut.InvokeAsync(() => cut.Find("[data-testid=benchmark-dialog-confirm]").Click());

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=job-progress]")), TimeSpan.FromSeconds(10));
        Assert.Single(h.Jobs.Running);
        Assert.Empty(cut.FindAll("[data-testid=benchmark-start]"));
        Assert.Contains("Benchmarking Qwen", cut.Find("[data-testid=job-live]").TextContent, StringComparison.Ordinal);
        Assert.Contains(h.Ctx.Services.GetRequiredService<Toasts>().Entries, t => t.Outcome.Text.StartsWith("Benchmark of Qwen started.", StringComparison.Ordinal));
    }

    [Fact]
    public async Task OwnBenchmark_CancelAsksFirst_AndCancelsOnlyThisBenchmark()
    {
        using var h = Create();
        await h.Jobs.StartBenchmarkAsync("qwen", Xunit.TestContext.Current.CancellationToken);
        var cut = Render(h);

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=job-cancel]")), TimeSpan.FromSeconds(5));
        Assert.Contains("Cancel benchmark", cut.Find("[data-testid=job-cancel]").TextContent, StringComparison.Ordinal);
        // With no run yet, the Runs card says the first one is running and offers its log, not a button that is off.
        Assert.Contains("The first benchmark is running", cut.Find("[data-testid=benchmark-history-empty]").TextContent, StringComparison.Ordinal);
        Assert.Equal(ObjectLinks.ModelLogs("qwen"), cut.Find("[data-testid=benchmark-history-empty] a").GetAttribute("href"));
        cut.ClickAt("[data-testid=job-cancel]");
        cut.WaitForAssertion(() => Assert.Equal("true", cut.Find("[data-testid=job-cancel-dialog]").GetAttribute("data-open")), TimeSpan.FromSeconds(5));
        Assert.False(Assert.Single(h.Jobs.Running).Cancelling);
        Assert.Contains("Cancel the benchmark of Qwen?", cut.Find("[data-testid=job-cancel-dialog] h2").TextContent, StringComparison.Ordinal);

        await cut.InvokeAsync(() => cut.Find("[data-testid=job-cancel-dialog-confirm]").Click());

        await h.Jobs.WhenIdleAsync();
        Assert.Empty(h.Jobs.Running);
        Assert.Equal("Cancelled", h.Jobs.LastOutcome?.Status);
    }

    [Fact]
    public async Task AnotherJobOnTheNode_IsNamedAndLinked_AndThisPageOffersNoCancelForIt()
    {
        using var h = Create();
        await h.Jobs.StartBenchmarkAsync("coder", Xunit.TestContext.Current.CancellationToken);
        var cut = Render(h);

        var held = cut.Find("[data-testid=benchmark-held]");
        Assert.StartsWith("A benchmark on Coder 30B holds", held.TextContent, StringComparison.Ordinal);
        Assert.Equal(ObjectLinks.ModelBenchmark("coder"), held.QuerySelector("a")!.GetAttribute("href"));
        Assert.Empty(cut.FindAll("[data-testid=job-cancel]"));
        Assert.Empty(cut.FindAll("[data-testid=job-progress]"));
        Assert.True(cut.Find("[data-testid=run-benchmark]").HasAttribute("disabled"));
        Assert.Equal("Wait for it, or cancel it on its page.", cut.Find("[data-testid=run-benchmark-why]").TextContent);
    }

    [Fact]
    public async Task ARefusedStart_IsReportedInTheDialog_WhichStaysOpen()
    {
        using var h = Create();
        var cut = Render(h);
        cut.ClickAt("[data-testid=run-benchmark]");
        cut.WaitForAssertion(() => Assert.False(cut.Find("[data-testid=benchmark-dialog-confirm]").HasAttribute("disabled")), TimeSpan.FromSeconds(5));

        // Another job takes the node while the dialog is open.
        await h.Jobs.StartBenchmarkAsync("coder", Xunit.TestContext.Current.CancellationToken);
        await cut.InvokeAsync(() => cut.Find("[data-testid=benchmark-dialog-confirm]").Click());

        cut.WaitForAssertion(() => Assert.Contains("is in progress", cut.Find("[data-testid=benchmark-dialog-refusal]").TextContent, StringComparison.Ordinal), TimeSpan.FromSeconds(5));
        Assert.Equal("true", cut.Find("[data-testid=benchmark-dialog]").GetAttribute("data-open"));
        Assert.Equal("coder", Assert.Single(h.Jobs.Running).ModelId);
    }

    [Fact]
    public void ADateInHistory_OpensThatRunInResult()
    {
        var now = DateTimeOffset.UtcNow;
        var older = MakeRun("run-1", now.AddDays(-2), Results.Make(11, 111));
        using var h = Create(true, false, MakeRun("run-2", now.AddHours(-1), Results.Make(22, 222)), older);
        var cut = Render(h);
        Assert.Contains(UiFormat.RunTime(now.AddHours(-1)), cut.Find("[data-testid=benchmark-result-line]").TextContent, StringComparison.Ordinal);

        Part(cut, "history");
        // A run's date is a link to this page's Result part, where a click shows that run (a link elsewhere would be followed first).
        Assert.Equal(ObjectLinks.ModelBenchmark("qwen") + "#result", cut.Find("[data-testid=view-run-1]").GetAttribute("href"));
        cut.ClickAt("[data-testid=view-run-1]");

        cut.WaitForAssertion(() => Assert.Contains(UiFormat.RunTime(older.StartedAt), cut.Find("[data-testid=benchmark-result-line]").TextContent, StringComparison.Ordinal),
            TimeSpan.FromSeconds(5));
        Assert.Equal("true", cut.Find("[data-testid=benchmark-parts-tab-result]").GetAttribute("aria-selected"));
    }

    [Fact]
    public void Compare_TakesTwoRuns_TheOthersSayWhyTheyAreOff_AndTheVerdictIsAWord()
    {
        var now = DateTimeOffset.UtcNow;
        using var h = Create(true, false,
            MakeRun("run-a", now.AddDays(-3), Results.Make(10, 100)),
            MakeRun("run-b", now.AddDays(-2), Results.Make(12, 90)),
            MakeRun("run-c", now.AddDays(-1), Results.Make(11, 95)),
            MakeRun("run-f", now.AddHours(-1), null, "Cause: the container ran out of memory"));
        var cut = Render(h);
        Part(cut, "history");

        var failedBox = cut.Find("[data-testid=compare-run-f]");
        Assert.True(failedBox.HasAttribute("disabled"));
        Assert.Contains("no figures to compare", cut.Find($"#{failedBox.GetAttribute("aria-describedby")}").TextContent, StringComparison.Ordinal);

        cut.ChangeAt("[data-testid=compare-run-a]", true);
        cut.ChangeAt("[data-testid=compare-run-b]", true);
        cut.WaitForAssertion(() => Assert.True(cut.Find("[data-testid=compare-run-c]").HasAttribute("disabled")), TimeSpan.FromSeconds(5));
        Assert.Equal("why-bm-two", cut.Find("[data-testid=compare-run-c]").GetAttribute("aria-describedby"));
        Assert.Contains("untick one", cut.Find("#why-bm-two").TextContent, StringComparison.Ordinal);

        Part(cut, "compare");
        var table = cut.Find("[data-testid=compare-table]");
        Assert.Contains("Better", table.TextContent, StringComparison.Ordinal);
        Assert.Contains("Worse", table.TextContent, StringComparison.Ordinal);
        Assert.Equal("+20%", cut.Find("[data-testid=compare-delta-n1-per-request]").TextContent);
    }

    [Fact]
    public void Compare_WithFewerThanTwoTicked_SaysHowToFillIt()
    {
        using var h = Create(true, false, MakeRun("run-a", DateTimeOffset.UtcNow.AddDays(-1), Results.Make(10, 100)));
        var cut = Render(h);
        Part(cut, "compare");

        Assert.Contains("Tick two runs in History", cut.Find("[data-testid=benchmark-compare-empty]").TextContent, StringComparison.Ordinal);
        cut.ClickAt("[data-testid=benchmark-open-history]");
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=benchmark-history]")), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void AFailedRun_SaysWhatFailed_WithItsLogAndRunAgain_AndCannotBePublished()
    {
        using var h = Create(true, true, MakeRun("run-f", DateTimeOffset.UtcNow.AddHours(-1), null, "Cause: the container ran out of memory\nstack trace line"));
        var cut = Render(h);

        var callout = cut.Find("[data-testid=benchmark-failed]");
        Assert.Contains("failed on Qwen", callout.TextContent, StringComparison.Ordinal);
        Assert.Contains("the container ran out of memory", callout.TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("stack trace", callout.TextContent, StringComparison.Ordinal);
        Assert.Equal(ObjectLinks.ModelLogs("qwen"), callout.QuerySelector("a")!.GetAttribute("href"));
        Assert.NotNull(callout.QuerySelector("[data-testid=benchmark-run-again]"));
        Assert.True(cut.Find("[data-testid=benchmark-publish]").HasAttribute("disabled"));
        Assert.Equal("A failed run has no figures to publish", cut.Find("[data-testid=benchmark-publish-why]").TextContent);
    }

    [Fact]
    public void Result_ShowsTheWorkloadsMeasurements_AndNamesWhatItLeavesOut()
    {
        var result = Results.Workload(40, 600) with { SharedPrefix = null, Tools = null };
        using var h = Create(true, false, MakeRun("run-1", DateTimeOffset.UtcNow.AddHours(-1), result));
        var cut = Render(h);

        Assert.Contains("Interactive chat", cut.Find("[data-testid=benchmark-result-line]").TextContent, StringComparison.Ordinal);
        Assert.Equal("not part of this workload", cut.Find("[data-testid=benchmark-result-shared]").TextContent.Trim());
        var heads = cut.FindAll("[data-testid=benchmark-result-levels] thead th").Select(t => t.TextContent).ToList();
        Assert.Contains("First tokenp95 · s", heads);
        Assert.Contains("Errorsfailed", heads);
    }

    [Fact]
    public async Task PublishAndWithdraw_EachGoThroughADialog_AndHistorySaysPublished()
    {
        const string id = "00000000-0000-4000-8000-000000000007";
        var run = MakeRun("run-1", DateTimeOffset.UtcNow.AddHours(-1), Results.Make(15.7, 159));
        using var h = Create(true, true, run);
        h.Http.Handler = request => request.Method == HttpMethod.Post
            ? new HttpResponseMessage(System.Net.HttpStatusCode.Created) { Content = System.Net.Http.Json.JsonContent.Create(new { id }) }
            : new HttpResponseMessage(System.Net.HttpStatusCode.NoContent);
        var cut = Render(h);

        cut.WaitForAssertion(() => Assert.False(cut.Find("[data-testid=benchmark-publish]").HasAttribute("disabled")), TimeSpan.FromSeconds(5));
        cut.ClickAt("[data-testid=benchmark-publish]");
        cut.WaitForAssertion(() => Assert.Equal("true", cut.Find("[data-testid=benchmark-publish-dialog]").GetAttribute("data-open")), TimeSpan.FromSeconds(5));
        Assert.Contains("visible to everyone", cut.Find("[data-testid=benchmark-publish-dialog]").TextContent, StringComparison.Ordinal);
        string shown = cut.Find("[data-testid=benchmark-publish-json]").TextContent;
        Assert.Empty(h.Http.Requests);

        await cut.InvokeAsync(() => cut.Find("[data-testid=benchmark-publish-dialog-confirm]").Click());
        cut.WaitForAssertion(() => Assert.Single(h.Http.Requests), TimeSpan.FromSeconds(5));
        Assert.Equal(shown, Assert.Single(h.Http.RequestBodies).ReplaceLineEndings("\n"));
        Assert.Equal(BenchmarkPublicationPreview.CreateJson(run, BenchmarkEvidenceOptions.None).ReplaceLineEndings("\n"), shown.ReplaceLineEndings("\n"));

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=benchmark-published]")), TimeSpan.FromSeconds(5));
        Part(cut, "history");
        cut.ClickAt("[data-testid=withdraw-run-1]");
        cut.WaitForAssertion(() => Assert.Equal("true", cut.Find("[data-testid=withdraw-run-1-dialog]").GetAttribute("data-open")), TimeSpan.FromSeconds(5));
        Assert.Contains("cannot be undone", cut.Find("[data-testid=withdraw-run-1-dialog]").TextContent, StringComparison.Ordinal);
        Assert.Single(h.Http.Requests);

        await cut.InvokeAsync(() => cut.Find("[data-testid=withdraw-run-1-dialog-confirm]").Click());
        cut.WaitForAssertion(() => Assert.Equal(2, h.Http.Requests.Count), TimeSpan.FromSeconds(5));
        Assert.Equal(HttpMethod.Delete, h.Http.Requests[1].Method);
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=withdraw-run-1]")), TimeSpan.FromSeconds(5));
        Assert.False((await h.Store.PublicationAsync("benchmark\nqwen\nrun-1", Xunit.TestContext.Current.CancellationToken))!.Active);
    }

    [Fact]
    public void Publish_WithoutAPublisherCredential_IsOffAndSaysWhatTurnsItOn()
    {
        using var h = Create(true, false, MakeRun("run-1", DateTimeOffset.UtcNow.AddHours(-1), Results.Make(15.7, 159)));
        var cut = Render(h);

        cut.WaitForAssertion(() => Assert.True(cut.Find("[data-testid=benchmark-publish]").HasAttribute("disabled")), TimeSpan.FromSeconds(5));
        Assert.Equal("Pair under Publishing first", cut.Find("[data-testid=benchmark-publish-why]").TextContent);
    }
}
