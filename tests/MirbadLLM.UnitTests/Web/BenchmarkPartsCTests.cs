using Bunit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.Orchestration.Multinode;
using MirbadLLM.UnitTests.Benchmarking.Fakes;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web.Components.Ui;
using FakeHttpMessageHandler = MirbadLLM.UnitTests.Orchestration.Fakes.FakeHttpMessageHandler;
using FakeModelRegistry = MirbadLLM.UnitTests.Orchestration.Fakes.FakeModelRegistry;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The option C forms of the Benchmark page's shared parts (drawn inside CPage or CScope): what a job pauses, the start
/// dialog, the running card, the Checks part, Compare's verdicts, and the Almanac dialogs' refusals in plain words.
/// Their old look on pages nobody rebuilt is covered by the existing tests (UiComponentTests, ModelJobServiceTests,
/// BenchmarkResultViewTests, ProvenanceTests, ModelBenchmarkHistoryTests).
/// </summary>
public sealed class BenchmarkPartsCTests : IDisposable
{
    private readonly string _dataPath = Path.Combine(Path.GetTempPath(), "mirbadllm-bench-parts-" + Guid.NewGuid().ToString("N"));

    private static readonly ModelDefinition Qwen = new() { Id = "qwen", ServedName = "Qwen", ModelPath = "Qwen", MemoryBudgetGiB = 44, Placement = new ModelPlacement("pc") };
    private static readonly ModelDefinition Coder = new() { Id = "coder", ServedName = "Coder 30B", ModelPath = "Coder", MemoryBudgetGiB = 20, Placement = new ModelPlacement("pc"), KeepServingDuringJobs = true };
    private static readonly ModelDefinition Planner = new() { Id = "planner", ServedName = "Planner 3B", ModelPath = "Planner", MemoryBudgetGiB = 4, Placement = new ModelPlacement("pc") };
    private static readonly ModelDefinition Small = new() { Id = "small", ServedName = "Small", ModelPath = "Small", MemoryBudgetGiB = 4, Placement = new ModelPlacement("dgx") };

    public void Dispose()
    {
        if (Directory.Exists(_dataPath))
        {
            Directory.Delete(_dataPath, recursive: true);
        }
    }

    // ---- JobPause ----

    [Fact]
    public void JobPause_NodeScoped_NamesTheNodeThePausedModelsTheExemptOnesAndTheNodesThatKeepServing()
    {
        var window = new MaintenanceState("job", MaintenanceJobKinds.Benchmark, "qwen", DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, "pc");
        var pause = JobPause.Of(window, [Qwen, Coder, Planner, Small]);

        Assert.Equal("pc is paused; dgx keeps serving", pause.Headline);
        Assert.Equal("Clients of Planner 3B and Qwen get 503 with a Retry-After until it ends. Coder 30B keeps serving: set to keep serving during jobs.", pause.Clients);
        Assert.Equal("dgx keeps serving; the admin UI keeps working.", pause.Rest);
        Assert.Equal("Pauses pc while it runs (503).", pause.Footnote);
    }

    [Fact]
    public void JobPause_Global_SaysTheWholeApiPauses()
    {
        var window = new MaintenanceState("job", MaintenanceJobKinds.Benchmark, "qwen", DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch);
        var pause = JobPause.Of(window, [Qwen, Small]);

        Assert.Same(JobPause.Everything, pause);
        Assert.Equal("The API is paused for every model", pause.Headline);
        Assert.StartsWith("Clients of every model get 503", pause.Clients, StringComparison.Ordinal);
    }

    // ---- StartJobDialog ----

    [Fact]
    public async Task StartDialog_NamesThePausedNodeAndModels_AndTheBusyGpusServicesLinkOpensThatNode()
    {
        var registry = new FakeModelRegistry().Add(Qwen).Add(Coder).Add(Planner).Add(Small);
        var cluster = new FakeCluster().Running(Qwen);
        var options = Options.Create(new MirbadLLMOptions { DataPath = _dataPath, VllmImage = "default-image" });
        var jobs = new ModelJobService(registry, cluster, cluster, new FakeSuite(cluster), new BenchmarkStore(options), new MaintenanceModeService(options),
            new FakeMetricsHistory(), new FakeGpu(50), new StartupTimeTracker(), options,
            new ModelJobOptions { GpuIdleSampleDuration = TimeSpan.FromMilliseconds(3), GpuIdleSampleInterval = TimeSpan.FromMilliseconds(1) },
            NullLogger<ModelJobService>.Instance, new ContainerNetworkTargets());
        using var nodes = new MirbadLLM.Orchestration.Nodes.JsonNodeRegistry(Options.Create(new MirbadLLMOptions { DataPath = _dataPath }), TimeProvider.System);
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(jobs);
        ctx.Services.AddSingleton<IModelRegistry>(registry);
        ctx.Services.AddSingleton(new NodeScopedMaintenancePolicy(true, nodes));
        var cut = ctx.Render<CScope>(p => p.AddChildContent<StartJobDialog>(d => d
            .Add(x => x.Title, "Benchmark Qwen?").Add(x => x.ConfirmLabel, "Run benchmark").Add(x => x.Estimate, "about 7 min")
            .Add(x => x.ModelId, "qwen").Add(x => x.TestId, "job")));

        await cut.InvokeAsync(() => cut.FindComponent<StartJobDialog>().Instance.Show());

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=job-gpu-busy]")), TimeSpan.FromSeconds(10));
        var pause = cut.Find("[data-testid=job-maintenance]");
        Assert.Contains("Pauses pc for about 7 min", pause.TextContent, StringComparison.Ordinal);
        Assert.Contains("Clients of Planner 3B and Qwen get 503", pause.TextContent, StringComparison.Ordinal);
        Assert.Contains("Coder 30B keeps serving", pause.TextContent, StringComparison.Ordinal);
        Assert.Contains("dgx keeps serving; the admin UI keeps working.", pause.TextContent, StringComparison.Ordinal);
        Assert.Contains("Other GPU work is active on pc", cut.Find("[data-testid=job-gpu-busy]").TextContent, StringComparison.Ordinal);
        Assert.Equal("services?node=pc", cut.Find("[data-testid=job-gpu-services]").GetAttribute("href"));
        Assert.Equal("Run benchmark anyway", cut.Find("[data-testid=job-confirm]").TextContent.Trim());
    }

    // ---- JobProgressPanel ----

    private static JobSnapshot Job(JobKind kind, DateTimeOffset now) =>
        new("job-1", kind, "qwen", now.AddMinutes(-3), now.AddMinutes(4), "256 output tokens at N = 16, run 2 of 3", 6, 11,
            kind == JobKind.Tuning ? "Max num seqs 32" : null, kind == JobKind.Tuning ? 3 : 0, kind == JobKind.Tuning ? 7 : 0, [], null, false,
            kind == JobKind.Tuning ? "More requests decoded together." : null);

    [Fact]
    public void RunningCard_NamesTheModelByItsServedName_AndItsCancelAsksFirst()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var now = DateTimeOffset.UtcNow;
        int cancels = 0;
        var cut = ctx.Render<CScope>(p => p.AddChildContent<JobProgressPanel>(x => x
            .Add(c => c.Job, Job(JobKind.Benchmark, now)).Add(c => c.Now, now).Add(c => c.ModelName, "Qwen 8B").Add(c => c.Detail, "Interactive chat")
            .Add(c => c.OnCancel, () => cancels++)));

        Assert.Contains("Benchmarking Qwen 8B · Interactive chat", cut.Find("[data-testid=job-live]").TextContent, StringComparison.Ordinal);
        Assert.Equal("Now: 256 output tokens at N = 16, run 2 of 3", cut.Find("[data-testid=job-phase]").TextContent);
        Assert.Contains("6of115done", cut.Find("[data-testid=job-step]").TextContent.Replace(" ", "", StringComparison.Ordinal).Replace("\n", "", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Equal("Step 6 of 11", cut.Find("[role=progressbar]").GetAttribute("aria-valuetext"));
        Assert.Equal("The API is paused for every model", cut.Find("[data-testid=job-pause] .c-ct").TextContent);
        Assert.Equal("polite", cut.Find("[data-testid=job-live]").GetAttribute("aria-live"));

        cut.Find("[data-testid=job-cancel]").Click();
        Assert.Equal("true", cut.Find("[data-testid=job-cancel-dialog]").GetAttribute("data-open"));
        Assert.Equal(0, cancels);
        Assert.Contains("only", cut.Find("[data-testid=job-cancel-dialog]").TextContent, StringComparison.Ordinal);
        Assert.Contains("A tuning run is cancelled from the model's Tune page.", cut.Find("[data-testid=job-cancel-dialog]").TextContent, StringComparison.Ordinal);

        cut.Find("[data-testid=job-cancel-dialog-confirm]").Click();
        Assert.Equal(1, cancels);
    }

    [Fact]
    public void RunningCard_ForTuning_CountsCandidates_AndNamesItsOwnCancel()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var now = DateTimeOffset.UtcNow;
        var cut = ctx.Render<CScope>(p => p.AddChildContent<JobProgressPanel>(x => x
            .Add(c => c.Job, Job(JobKind.Tuning, now)).Add(c => c.Now, now).Add(c => c.OnCancel, () => { })));

        Assert.Equal("Tune", cut.Find("[data-testid=job-progress] h2").TextContent);
        Assert.Equal("Candidate 3 of about 7: Max num seqs 32", cut.Find("[data-testid=job-candidate]").TextContent);
        Assert.Equal("More requests decoded together.", cut.Find("[data-testid=job-candidate-description]").TextContent);
        Assert.Equal("Candidate 3 of about 7", cut.Find("[role=progressbar]").GetAttribute("aria-valuetext"));
        Assert.Contains("Cancel tuning", cut.Find("[data-testid=job-cancel]").TextContent, StringComparison.Ordinal);
        Assert.Contains("gets its saved settings back", cut.Find("[data-testid=job-cancel-dialog]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void RunningCard_WithoutACancelHandler_OffersNoCancel()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var now = DateTimeOffset.UtcNow;
        var cut = ctx.Render<CScope>(p => p.AddChildContent<JobProgressPanel>(x => x.Add(c => c.Job, Job(JobKind.Benchmark, now)).Add(c => c.Now, now)));

        Assert.Empty(cut.FindAll("[data-testid=job-cancel]"));
    }

    // ---- BenchmarkResultView: the Checks part ----

    [Fact]
    public void ChecksPart_ListsEveryAnswer_WithWhatTheModelReturned_AndTheClassicSuitesOneToolCall()
    {
        using var ctx = new BunitContext();
        var result = Results.Make(10, 100) with
        {
            Guardrails = new GuardrailResult(true, "get_time({\"city\":\"Riyadh\"})", 1, 2,
                [new QaAnswer("What is 17 × 23?", "391", "391", true), new QaAnswer("Capital of Australia?", "Canberra", "", false),
                 new QaAnswer("Days in a leap year?", "366", string.Concat(Enumerable.Repeat("it depends on the calendar ", 10)), false)]),
        };
        var cut = ctx.Render<CScope>(p => p.AddChildContent<BenchmarkResultView>(x => x
            .Add(c => c.Result, result).Add(c => c.TestId, "r").Add(c => c.Part, BenchmarkResultView.ChecksPart)));

        var rows = cut.FindAll("[data-testid=r-qa] tbody tr");
        Assert.Equal(3, rows.Count);
        Assert.Contains("Right", rows[0].TextContent, StringComparison.Ordinal);
        Assert.Contains("(empty)", rows[1].TextContent, StringComparison.Ordinal);
        Assert.Contains("Wrong", rows[1].TextContent, StringComparison.Ordinal);
        // A long answer is cut in the table and whole on hover (and on Saved runs), so one rambling answer cannot fill the page.
        var got = rows[2].QuerySelectorAll("td")[2];
        Assert.EndsWith("…", got.TextContent, StringComparison.Ordinal);
        Assert.True(got.TextContent.Length <= 41);
        Assert.StartsWith("it depends on the calendar it depends", got.GetAttribute("title"), StringComparison.Ordinal);
        Assert.Contains("get_time", cut.Find("[data-testid=r-tool]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void ChecksPart_OfAWorkloadWithoutToolCalls_SaysTheyAreNotPartOfIt()
    {
        using var ctx = new BunitContext();
        var result = Results.Workload(40, 600) with { Tools = null };
        var cut = ctx.Render<CScope>(p => p.AddChildContent<BenchmarkResultView>(x => x
            .Add(c => c.Result, result).Add(c => c.TestId, "r").Add(c => c.Part, BenchmarkResultView.ChecksPart)));

        Assert.Contains("Not part of Interactive chat.", cut.Find("[data-testid=r-tool]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void ResultPart_NoisyRun_SaysSoBesideTheStateAndKeepsTheReasons()
    {
        using var ctx = new BunitContext();
        var result = Results.Make(10, 100) with { Noise = new NoiseReport(true, ["another model served 3 requests"], 2, new Dictionary<string, int>()), SpecAcceptanceRate = 0.62 };
        var cut = ctx.Render<CScope>(p => p.AddChildContent<BenchmarkResultView>(x => x.Add(c => c.Result, result).Add(c => c.TestId, "r")));

        Assert.Equal("Noisy", cut.Find("[data-testid=r-noise]").TextContent.Trim());
        Assert.Contains("Another model served 3 requests.", cut.Find("[data-testid=r-noisy]").TextContent, StringComparison.Ordinal);
        // Classic suite: First token p95 is a column (MB-02) and the facts it does not measure say so (4.10).
        Assert.Contains(cut.FindAll("[data-testid=r-levels] thead th"), th => th.TextContent == "First tokenp95 · s");
        Assert.Contains("not part of this workload", cut.Find("[data-testid=r]").TextContent, StringComparison.Ordinal);
        Assert.Equal("accepted 62 % of drafted tokens during these runs", cut.Find("[data-testid=r-acceptance]").TextContent.Trim());
    }

    // ---- BenchmarkCompare ----

    [Fact]
    public void Compare_SaysSameWhenTheChangeIsWithinOnePercent_AndSameHardware()
    {
        using var ctx = new BunitContext();
        var at = DateTimeOffset.UtcNow;
        BenchmarkRun Run(string id, double n1) => new(id, "qwen", BenchmarkOrigin.OnDemand, at, at, Qwen, "h", Results.Make(n1, 100), null, false);
        var cut = ctx.Render<CScope>(p => p.AddChildContent<BenchmarkCompare>(x => x.Add(c => c.A, Run("a", 10)).Add(c => c.B, Run("b", 10.05))));

        var row = cut.Find("[data-testid=compare-delta-n1-per-request]").ParentElement!;
        Assert.Contains("Same", row.TextContent, StringComparison.Ordinal);
        Assert.Contains("Same settings in both runs.", cut.Find("[data-testid=benchmark-compare]").TextContent, StringComparison.Ordinal);
        Assert.Contains("both runs Quiet", cut.Find("[data-testid=benchmark-compare]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=compare-hardware]"));
    }

    [Fact]
    public void Compare_AZeroBaseline_StillGetsAVerdict_AndAMissingValueIsNotMeasured()
    {
        static string String(double? v) => v?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "-";
        Assert.Equal("same", BenchmarkCompare.VerdictOf(new("qa", "Objective answers", 0, 0, true, String)));
        Assert.Equal("better", BenchmarkCompare.VerdictOf(new("qa", "Objective answers", 0, 6, true, String)));
        Assert.Equal("worse", BenchmarkCompare.VerdictOf(new("t", "First token", 0, 0.2, false, String)));
        Assert.Equal("unmeasured", BenchmarkCompare.VerdictOf(new("t", "First token", null, 0.2, false, String)));
        Assert.Equal("better", BenchmarkCompare.VerdictOf(new("n", "Total", 100, 120, true, String)));
    }

    // ---- Almanac dialogs ----

    private BunitContext Publisher(Func<HttpRequestMessage, HttpResponseMessage> answer, out FakeHttpMessageHandler http)
    {
        var handler = new FakeHttpMessageHandler { Handler = answer };
        http = handler;
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["MirbadLLM:Almanac:PublisherToken"] = "test-only" }).Build());
        ctx.Services.AddHttpClient(AlmanacPublisher.ClientName).ConfigurePrimaryHttpMessageHandler(() => handler);
        ctx.Services.AddSingleton<AlmanacPublisher>();
        ctx.Services.AddSingleton(new BenchmarkStore(Options.Create(new MirbadLLMOptions { DataPath = _dataPath })));
        return ctx;
    }

    [Fact]
    public void PublishDialog_ARefusalStaysInTheDialog_InThePublishersOwnWords()
    {
        using var ctx = Publisher(_ => new HttpResponseMessage(System.Net.HttpStatusCode.Conflict), out var http);
        using var _ = http;
        var cut = ctx.Render<CScope>(p => p.AddChildContent<AlmanacSubmit>(x => x.Add(c => c.Source, "benchmark\nqwen\nrun-1").Add(c => c.Json, "{}")));

        cut.WaitForAssertion(() => Assert.False(cut.Find("[data-testid=almanac-publish]").HasAttribute("disabled")), TimeSpan.FromSeconds(5));
        cut.Find("[data-testid=almanac-publish]").Click();
        Assert.Empty(http.Requests);
        cut.Find("[data-testid=almanac-publish-dialog-confirm]").Click();

        // A refused first publication says that nothing is public (changes.md 5.28).
        cut.WaitForAssertion(() => Assert.Equal("The portal already has a different snapshot for this run. Nothing is public.",
            cut.Find("[data-testid=almanac-publish-dialog-refusal] .c-ct").TextContent), TimeSpan.FromSeconds(5));
        Assert.Equal("true", cut.Find("[data-testid=almanac-publish-dialog]").GetAttribute("data-open"));
    }

    [Fact]
    public void WithdrawDialog_AFailedWithdrawal_IsSaidInPlainWords_NotTheExceptionText()
    {
        using var ctx = Publisher(_ => new HttpResponseMessage(System.Net.HttpStatusCode.InternalServerError), out var http);
        using var _ = http;
        var cut = ctx.Render<CScope>(p => p.AddChildContent<AlmanacWithdrawal>(x => x
            .Add(c => c.Source, "benchmark\nqwen\nrun-1").Add(c => c.PublicationId, Guid.NewGuid())));

        Assert.Empty(cut.FindAll("[data-testid=almanac-withdraw-check]"));
        cut.Find("[data-testid=almanac-withdraw]").Click();
        Assert.Contains("cannot be undone", cut.Find("[data-testid=almanac-withdraw-dialog]").TextContent, StringComparison.Ordinal);
        cut.Find("[data-testid=almanac-withdraw-dialog-confirm]").Click();

        cut.WaitForAssertion(() => Assert.Equal("Model Almanac answered HTTP 500. Withdraw again later.",
            cut.Find("[data-testid=almanac-withdraw-dialog-refusal] .c-ct").TextContent), TimeSpan.FromSeconds(5));
        Assert.Equal(HttpMethod.Delete, Assert.Single(http.Requests).Method);
    }

    [Fact]
    public void Plain_NeverPassesOnTheTextOfAnUnexpectedException()
    {
        Assert.Equal("Model Almanac could not be reached. Check the connection, then try again.",
            AlmanacSubmit.Plain(new HttpRequestException("No such host is known. (portal:443)"), "Publish"));
        Assert.Equal("Model Almanac answered HTTP 404. Check again later.",
            AlmanacSubmit.Plain(new HttpRequestException("Response status code does not indicate success: 404 (Not Found).", null, System.Net.HttpStatusCode.NotFound), "Check"));
        Assert.Equal("Model Almanac did not confirm. Publish again.", AlmanacSubmit.Plain(new System.Text.Json.JsonException("'<' is an invalid start of a value."), "Publish"));
        Assert.Equal("The portal returned an invalid publication receipt. You can retry.",
            AlmanacSubmit.Plain(new HttpRequestException("The portal returned an invalid publication receipt. You can retry."), "Publish"));
    }

    [Fact]
    public void StatusCheck_AFailure_IsAResultLineInPlainWords_AndAlwaysCheckKeepsTheButtonBesideWithdraw()
    {
        using var ctx = Publisher(_ => throw new HttpRequestException("No such host is known. (portal:443)"), out var http);
        using var _ = http;
        var cut = ctx.Render<CScope>(p => p.AddChildContent<AlmanacWithdrawal>(x => x
            .Add(c => c.Source, "benchmark\nqwen\nrun-1").Add(c => c.PublicationId, Guid.NewGuid()).Add(c => c.AlwaysCheck, true)));

        Assert.NotNull(cut.Find("[data-testid=almanac-withdraw]"));
        cut.Find("[data-testid=almanac-withdraw-check]").Click();

        cut.WaitForAssertion(() => Assert.Equal("Model Almanac could not be reached. Check the connection, then try again.",
            cut.Find("[data-testid=almanac-withdraw-result]").TextContent.Trim()), TimeSpan.FromSeconds(5));
        Assert.DoesNotContain("No such host", cut.Markup, StringComparison.Ordinal);
    }
}
