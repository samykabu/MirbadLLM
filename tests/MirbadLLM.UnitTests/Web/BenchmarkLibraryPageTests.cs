using System.Net;
using System.Security.Cryptography;
using System.Text;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.UnitTests.Benchmarking.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;
using TestContext = Xunit.TestContext;
using FakeHttpMessageHandler = MirbadLLM.UnitTests.Orchestration.Fakes.FakeHttpMessageHandler;
using FakeModelRegistry = MirbadLLM.UnitTests.Orchestration.Fakes.FakeModelRegistry;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names

/// <summary>
/// The Results library in option C (changes.md 5.1 to 5.8, owner decisions of phase 4): every run of every family in one
/// table on arrival, each row opening its own run; the filter by model in the address; the one publication vocabulary
/// with the filter off until every row is settled; the newest tuning winner shown at once; loading, empty, no match and
/// not read as their own states. Model Almanac is a fake handler here: nothing leaves the test.
/// </summary>
public sealed class BenchmarkLibraryPageTests : IDisposable
{
    private const string Older = "20261202T100500Z";
    private const string Newer = "20261209T214000Z";
    private const string Tuned = "20261209T221000Z";
    private const string TunedEarlier = "20261206T092000Z";

    private static readonly ModelDefinition Model = new() { Id = "qwen", ServedName = "Qwen", ModelPath = "Qwen", MemoryBudgetGiB = 44, AlmanacFamily = "Qwen family" };
    private static readonly ModelDefinition Other = new() { Id = "gemma", ServedName = "Gemma", ModelPath = "Gemma", MemoryBudgetGiB = 20 };
    private static readonly BenchmarkProvenance OnAlpha = new() { NodeId = "node-a", Gpus = [new("a0", "GPU Alpha")] };

    private readonly string _dataPath = Path.Combine(Path.GetTempPath(), "mirbadllm-library-" + Guid.NewGuid().ToString("N"));
    private readonly BenchmarkStore _store;

    public BenchmarkLibraryPageTests() => _store = new BenchmarkStore(Options.Create(new MirbadLLMOptions { DataPath = _dataPath }));

    public void Dispose()
    {
        if (Directory.Exists(_dataPath))
        {
            Directory.Delete(_dataPath, recursive: true);
        }
    }

    private static DateTimeOffset At(string id) => DateTimeOffset.ParseExact(id, "yyyyMMdd'T'HHmmss'Z'", System.Globalization.CultureInfo.InvariantCulture,
        System.Globalization.DateTimeStyles.AssumeUniversal);

    private static BenchmarkRun Bench(string id, ModelDefinition? model = null) =>
        new(id, (model ?? Model).Id, BenchmarkOrigin.OnDemand, At(id), At(id).AddMinutes(6), model ?? Model, null, Results.Make(48.2, 612), null, false)
        { Provenance = OnAlpha };

    private static TuningRun Tune(string id, string winner = "MTP × 2", double gain = 7.4) =>
        new(id, "qwen", TuningGoal.InteractiveChat, At(id), At(id).AddMinutes(58), TuningRunStatus.Completed, Model,
        [
            new(0, "Baseline", "Baseline", Model, "h0", CandidateOutcome.Accepted, null, Results.Make(48.2, 612, 0.84), 1.0, null),
            new(1, "Speculative", winner, Model, "h1", CandidateOutcome.Accepted, null, Results.Make(51.8, 648, 0.86), 1.074, null),
        ], 1, gain, null, []) { Provenance = OnAlpha };

    private static string Key(string source) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(source)));

    private static string BenchSource(string id) => $"benchmark\nqwen\n{id}";

    private async Task<ScenarioExecution> SeedScenarioAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        var revision = await _store.SaveRevisionAsync(null, "Extract invoice totals", "Read the invoice", "Total?", ct);
        // Decode rates 40, 50 and 60 tok/s at 4K (median 50) and 10 tok/s at 8K, which the headline must not mix in.
        static ScenarioTrial Trial(int window, int rep, double decode) =>
            new(window, rep, new ScenarioSample(3, 1, 100, 101, "42") { LastTokenSeconds = 1 + 100 / decode }, null, OnAlpha);
        var run = new ScenarioExecution(Guid.NewGuid(), revision, Model, At(Older).AddHours(-1),
            [Trial(4096, 1, 40), Trial(4096, 2, 50), Trial(4096, 3, 60), Trial(8192, 1, 10)], "Completed")
        { Protocol = new ScenarioProtocol([4096, 8192], 3, null, false) };
        await _store.SaveExecutionAsync(run);
        return run;
    }

    private BunitContext Context(string address, bool credential = false, HttpMessageHandler? portal = null, IModelRegistry? registry = null)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(registry ?? new FakeModelRegistry().Add(Model).Add(Other));
        ctx.Services.AddSingleton(_store);
        ctx.Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(
            credential ? new Dictionary<string, string?> { ["MirbadLLM:Almanac:PublisherToken"] = "test-only" } : []).Build());
        var client = ctx.Services.AddHttpClient(AlmanacPublisher.ClientName);
        if (portal is not null)
        {
            client.ConfigurePrimaryHttpMessageHandler(() => portal);
        }

        ctx.Services.AddSingleton<AlmanacPublisher>();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo(address);
        return ctx;
    }

    /// <summary>Renders the page and, unless <paramref name="settle"/> is false, waits until no row reads Checking.</summary>
    private static IRenderedComponent<BenchmarkLibrary> Render(BunitContext ctx, bool settle = true)
    {
        var page = ctx.Render<BenchmarkLibrary>();
        page.WaitForAssertion(() => Assert.Empty(page.FindAll("[data-testid=library-loading]")), TimeSpan.FromSeconds(5));
        if (settle)
        {
            page.WaitForAssertion(() => Assert.DoesNotContain(page.FindAll("[data-testid=library-row-publication]"), c => c.TextContent.Contains("Checking", StringComparison.Ordinal)),
                TimeSpan.FromSeconds(5));
        }

        return page;
    }

    [Fact]
    public async Task Delete_AsksFirst_AndArchivedRunsAreBehindTheirToggle()
    {
        var ct = TestContext.Current.CancellationToken;
        await _store.SaveBenchmarkAsync(Bench(Older), ct);
        await _store.SaveBenchmarkAsync(Bench(Newer), ct);
        await _store.SetRunArchivedAsync("qwen", Older, tuning: false, archived: true, ct);
        using var ctx = Context("benchmarks");
        var page = Render(ctx);

        Assert.Single(Titles(page));
        await page.ClickAtAsync("[data-testid=library-delete]");
        Assert.StartsWith("1 result, ", page.Find("[data-testid=library-delete-goes]").TextContent, StringComparison.Ordinal);
        Assert.Equal(2, (await _store.ListAllBenchmarksAsync("qwen", ct)).Count);
        await page.ClickAtAsync("[data-testid=library-delete-dialog-confirm]");
        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=library-all-archived]")));

        await page.ClickAtAsync("[data-testid=library-archived]");
        Assert.Single(Titles(page));
        Assert.Equal(Older, Assert.Single(await _store.ListAllBenchmarksAsync("qwen", ct)).Id);
    }

    private static List<string> Titles(IRenderedComponent<BenchmarkLibrary> page) =>
        [.. page.FindAll("[data-testid=library-row-link]").Select(a => a.TextContent.Trim())];

    private static AngleSharp.Dom.IElement Button(IRenderedComponent<BenchmarkLibrary> page, string text) =>
        page.FindAll("button").Single(b => b.TextContent.Trim() == text);

    [Fact]
    public async Task EveryRun_IsOneOpenTable_AndEachRowOpensItsOwnRun()
    {
        var ct = TestContext.Current.CancellationToken;
        await _store.SaveBenchmarkAsync(Bench(Newer), ct);
        await _store.SaveTuningAsync(Tune(Tuned), ct);
        await _store.SaveBenchmarkAsync(Bench(Older, Other) with { Provenance = null }, ct);
        var scenario = await SeedScenarioAsync();
        using var ctx = Context(ObjectLinks.ResultsLibrary());
        var page = Render(ctx);

        // One table of every kind, newest first, nothing collapsed (XC-07, 5.2).
        Assert.Empty(page.FindAll("details"));
        Assert.Equal(["Tuning · Interactive chat", "Benchmark · Classic suite", "Benchmark · Classic suite", "Extract invoice totals"], Titles(page));
        var links = page.FindAll("[data-testid=library-row-link]").Select(a => a.GetAttribute("href")).ToList();
        // A benchmark or tuning row opens that run in Saved runs; a scenario row opens its job's trials (5.1, NAV-05).
        Assert.Equal(ObjectLinks.Run("qwen", Tuned), links[0]);
        Assert.Equal(ObjectLinks.Run("qwen", Newer), links[1]);
        Assert.Equal(ObjectLinks.Run("gemma", Older), links[2]);
        Assert.Equal($"{ObjectLinks.Job(BenchmarkJobResults.StandaloneKey)}&scenario={scenario.Id:N}#trials", links[3]);
        Assert.Equal("Run a suite", Assert.Single(page.FindAll(".c-btn--primary")).TextContent.Trim());

        // A headline figure only where the record holds one (5.6): 1-client tok/s, the winner's gain, the median decode
        // rate at the smallest window.
        var rows = page.FindAll("[data-testid=library-row]");
        Assert.Contains(UiFormat.SignedPercent(7.4), rows[0].TextContent, StringComparison.Ordinal);
        Assert.Contains("48.2", rows[1].TextContent, StringComparison.Ordinal);
        Assert.Contains("1 client", rows[1].TextContent, StringComparison.Ordinal);
        Assert.Contains("50", rows[3].QuerySelector("td.c-r")!.TextContent, StringComparison.Ordinal);
        Assert.Contains("median at 4K", rows[3].TextContent, StringComparison.Ordinal);
        Assert.Contains("4K, 8K × 3", rows[3].TextContent, StringComparison.Ordinal);
        Assert.Contains("4 of 6 trials", rows[3].TextContent, StringComparison.Ordinal);

        // Families are a list that filters (5.2); "no family set" when the model has none.
        Assert.Contains("no family set", page.Find("[data-testid=library-family-Gemma]").TextContent, StringComparison.Ordinal);
        await page.InvokeAsync(() => page.Find("[data-testid=library-family-Gemma]").Click());
        Assert.Equal(["Benchmark · Classic suite"], Titles(page));
        await page.InvokeAsync(() => page.Find("[data-testid=library-family-all]").Click());

        // Hardware is one segmented control with an Unrecorded choice (5.3, missed 15); kind is another (5.6).
        await page.InvokeAsync(() => Button(page, "Unrecorded · 1").Click());
        Assert.Equal(ObjectLinks.Run("gemma", Older), Assert.Single(page.FindAll("[data-testid=library-row-link]")).GetAttribute("href"));
        await page.InvokeAsync(() => Button(page, "All hardware").Click());
        await page.InvokeAsync(() => Button(page, "Scenario · 1").Click());
        Assert.Equal(["Extract invoice totals"], Titles(page));
    }

    [Fact]
    public async Task TheModelAddress_ShowsOneModel_AndThePageControlSetsIt()
    {
        var ct = TestContext.Current.CancellationToken;
        await _store.SaveBenchmarkAsync(Bench(Newer), ct);
        await _store.SaveBenchmarkAsync(Bench(Older, Other), ct);
        using var ctx = Context(ObjectLinks.ResultsLibrary("gemma"));
        var nav = ctx.Services.GetRequiredService<NavigationManager>();
        var page = Render(ctx);

        Assert.Equal([ObjectLinks.Run("gemma", Older)], page.FindAll("[data-testid=library-row-link]").Select(a => a.GetAttribute("href")));
        Assert.Equal("1 run · 1 family", page.Find("[data-testid=library-stamp]").TextContent.Trim());

        await page.InvokeAsync(() => page.Find("[data-testid=library-model]").Change("qwen"));
        Assert.EndsWith(ObjectLinks.ResultsLibrary("qwen"), nav.Uri, StringComparison.Ordinal);
        page.WaitForAssertion(() => Assert.Equal([ObjectLinks.Run("qwen", Newer)], page.FindAll("[data-testid=library-row-link]").Select(a => a.GetAttribute("href"))));

        await page.InvokeAsync(() => page.Find("[data-testid=library-model]").Change(""));
        Assert.EndsWith(ObjectLinks.ResultsLibrary(), nav.Uri, StringComparison.Ordinal);
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("[data-testid=library-row]").Count));

        // A model with no runs says so and offers its next steps, and the way back to every model.
        nav.NavigateTo(ObjectLinks.ResultsLibrary("nobody"));
        page.WaitForAssertion(() => Assert.Contains("No saved runs of nobody", page.Find("[data-testid=library-model-empty]").TextContent, StringComparison.Ordinal));
        Assert.Equal(ObjectLinks.ResultsLibrary(), page.Find("[data-testid=library-all-models]").GetAttribute("href"));
    }

    [Fact]
    public async Task WithoutACredential_EveryRowReadsADash_TheFilterIsOffWithItsReason_AndNothingIsAsked()
    {
        await _store.SaveBenchmarkAsync(Bench(Newer), TestContext.Current.CancellationToken);
        using var portal = new FakeHttpMessageHandler();
        using var ctx = Context(ObjectLinks.ResultsLibrary(), portal: portal);
        var page = Render(ctx);

        page.WaitForAssertion(() => Assert.Equal("—", page.Find("[data-testid=library-row-publication]").TextContent.Trim()));
        Assert.Contains("Off: no publisher credential.", page.Find("[data-testid=library-publication-why]").TextContent, StringComparison.Ordinal);
        Assert.Equal("almanac-publisher", page.Find("[data-testid=library-publication-why] a").GetAttribute("href"));
        Assert.All(page.FindAll("[data-testid=library-publication] button"), b =>
        {
            Assert.True(b.HasAttribute("disabled"));
            Assert.Equal("library-publication-why", b.GetAttribute("aria-describedby"));
        });
        Assert.Empty(portal.Requests);
    }

    [Fact]
    public async Task WhileStatusesAreRead_RowsSayChecking_AndTheFilterIsOffWithTheCount()
    {
        await _store.SaveBenchmarkAsync(Bench(Newer), TestContext.Current.CancellationToken);
        await _store.SaveBenchmarkAsync(Bench(Older), TestContext.Current.CancellationToken);
        using var portal = new GateHandler();
        using var ctx = Context(ObjectLinks.ResultsLibrary(), credential: true, portal: portal);
        var page = Render(ctx, settle: false);

        page.WaitForAssertion(() => Assert.Equal(1, portal.Asked));
        Assert.All(page.FindAll("[data-testid=library-row-publication]"), cell => Assert.Equal("Checking", cell.TextContent.Trim()));
        Assert.Equal("Off until every run is checked: 0 of 2", page.Find("[data-testid=library-publication-why]").TextContent.Trim());
        Assert.True(Button(page, "Published").HasAttribute("disabled"));

        portal.Open();
        page.WaitForAssertion(() => Assert.Empty(page.FindAll("[data-testid=library-publication-why]")));
        Assert.False(Button(page, "Published · 0").HasAttribute("disabled"));
        Assert.Equal(2, portal.Asked);
    }

    [Fact]
    public async Task WithACredential_TheWordsAreTheLibrarysOwn_AndCheckAgainAsksOnlyTheSilentRows()
    {
        var ct = TestContext.Current.CancellationToken;
        await _store.SaveBenchmarkAsync(Bench(Newer), ct);
        await _store.SaveBenchmarkAsync(Bench(Older), ct);
        await _store.SaveTuningAsync(Tune(Tuned), ct);
        var published = Guid.Parse("00000000-0000-4000-8000-000000000001");
        var withdrawn = Guid.Parse("00000000-0000-4000-8000-000000000002");
        await _store.RecordPublicationAsync(BenchSource(Newer), published, At(Newer).AddMinutes(20), ct);
        await _store.RecordPublicationAsync($"tuning/qwen/{Tuned}", withdrawn, At(Tuned).AddHours(1), ct);
        await _store.RecordWithdrawalAsync($"tuning/qwen/{Tuned}", withdrawn, At(Tuned).AddHours(2), ct);

        bool silent = true;
        using var portal = new FakeHttpMessageHandler
        {
            Handler = request =>
            {
                string path = request.RequestUri!.AbsolutePath;
                if (path.EndsWith(Key(BenchSource(Newer)), StringComparison.Ordinal))
                {
                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = System.Net.Http.Json.JsonContent.Create(new { id = published.ToString("D"), withdrawn = 0 }) };
                }

                return silent && path.EndsWith(Key(BenchSource(Older)), StringComparison.Ordinal)
                    ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                    : new HttpResponseMessage(HttpStatusCode.NotFound);
            },
        };
        using var ctx = Context(ObjectLinks.ResultsLibrary(), credential: true, portal: portal);
        var page = Render(ctx);

        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=library-check-again]")));
        string[] words = [.. page.FindAll("[data-testid=library-row-publication] .c-st").Select(s => s.TextContent.Trim())];
        Assert.Equal(["Withdrawn", "Published", "Not checked"], words);
        // As before option C: one call per run (one source each), nothing more.
        Assert.Equal(3, portal.Requests.Count);
        Assert.Contains("Off: Model Almanac did not answer for 1 run.", page.Find("[data-testid=library-publication-why]").TextContent, StringComparison.Ordinal);
        Assert.Contains(UiFormat.ShortDate(At(Newer).AddMinutes(20)), page.FindAll("[data-testid=library-row-publication]")[1].TextContent, StringComparison.Ordinal);

        silent = false;
        await page.InvokeAsync(() => page.Find("[data-testid=library-check-again]").Click());
        page.WaitForAssertion(() => Assert.Empty(page.FindAll("[data-testid=library-publication-why]")));
        Assert.Equal(4, portal.Requests.Count);
        Assert.Equal("Not published here", page.FindAll("[data-testid=library-row-publication] .c-st")[2].TextContent.Trim());

        // Settled: fixed options with their counts (BT-07).
        await page.InvokeAsync(() => Button(page, "Published · 1").Click());
        Assert.Equal([ObjectLinks.Run("qwen", Newer)], page.FindAll("[data-testid=library-row-link]").Select(a => a.GetAttribute("href")));
        Assert.Equal(["Any publication", "Published · 1", "Not published here · 1", "Withdrawn · 1"],
            page.FindAll("[data-testid=library-publication] button").Select(b => b.TextContent.Trim()));
    }

    [Fact]
    public async Task WithAModelInTheAddress_TheFilterWaitsOnlyForThatModelsRuns()
    {
        var ct = TestContext.Current.CancellationToken;
        await _store.SaveBenchmarkAsync(Bench(Newer), ct);
        await _store.SaveBenchmarkAsync(Bench(Older, Other), ct);
        string silent = Key($"benchmark\ngemma\n{Older}");
        using var portal = new FakeHttpMessageHandler
        {
            Handler = request => new HttpResponseMessage(request.RequestUri!.AbsolutePath.EndsWith(silent, StringComparison.Ordinal)
                ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.NotFound),
        };
        using var ctx = Context(ObjectLinks.ResultsLibrary("qwen"), credential: true, portal: portal);
        var page = Render(ctx);

        page.WaitForAssertion(() => Assert.Equal(2, portal.Requests.Count));
        Assert.Empty(page.FindAll("[data-testid=library-publication-why]"));
        Assert.False(Button(page, "Not published here · 1").HasAttribute("disabled"));

        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo(ObjectLinks.ResultsLibrary());
        page.WaitForAssertion(() => Assert.Contains("did not answer for 1 run", page.Find("[data-testid=library-publication-why]").TextContent, StringComparison.Ordinal));
    }

    [Fact]
    public async Task TheNewestTuningWinner_IsShownWithoutAChoice_AndTheSelectPicksAnother()
    {
        var ct = TestContext.Current.CancellationToken;
        await _store.SaveTuningAsync(Tune(Tuned, "MTP × 2"), ct);
        await _store.SaveTuningAsync(Tune(TunedEarlier, "Max num seqs 8", 3.1), ct);
        using var ctx = Context(ObjectLinks.ResultsLibrary());
        var page = Render(ctx);

        var sentence = page.Find("[data-testid=library-winner-sentence]");
        Assert.Contains("MTP × 2 won the Interactive chat run on GPU Alpha at 262,144 tokens.", sentence.TextContent, StringComparison.Ordinal);
        Assert.Equal(ObjectLinks.Run("qwen", Tuned), sentence.QuerySelector("a")!.GetAttribute("href"));

        await page.InvokeAsync(() => page.Find("[data-testid='library-winner-Qwen family']").Change(ObjectLinks.Run("qwen", TunedEarlier)));
        sentence = page.Find("[data-testid=library-winner-sentence]");
        Assert.Contains("Max num seqs 8 won", sentence.TextContent, StringComparison.Ordinal);
        Assert.Equal(ObjectLinks.Run("qwen", TunedEarlier), sentence.QuerySelector("a")!.GetAttribute("href"));
    }

    [Fact]
    public void AnEmptyLibrary_SaysSo_WithItsNextSteps()
    {
        using var ctx = Context(ObjectLinks.ResultsLibrary());
        var page = Render(ctx);

        var empty = page.Find("[data-testid=library-empty]");
        Assert.Contains("No saved runs yet", empty.TextContent, StringComparison.Ordinal);
        Assert.Equal(["benchmark-jobs", ObjectLinks.ModelBenchmark("qwen"), ObjectLinks.ModelTune("qwen")],
            empty.QuerySelectorAll("a").Select(a => a.GetAttribute("href")));
    }

    [Fact]
    public async Task NoMatch_NamesWhatHidesTheRuns_AndClearsIt()
    {
        await _store.SaveBenchmarkAsync(Bench(Newer), TestContext.Current.CancellationToken);
        using var ctx = Context(ObjectLinks.ResultsLibrary());
        var page = Render(ctx);

        page.Find("[data-testid=library-find]").Input("snake");
        Assert.Contains("Nothing matches \u201csnake\u201d. The filters hide 1 run.", page.Find("[data-testid=library-no-match]").TextContent, StringComparison.Ordinal);
        await page.InvokeAsync(() => page.Find("[data-testid=library-clear-find]").Click());
        Assert.Single(page.FindAll("[data-testid=library-row]"));
    }

    [Fact]
    public async Task ARunsFolderThatCannotBeRead_IsItsOwnState_AndReadAgainRecovers()
    {
        await _store.SaveBenchmarkAsync(Bench(Newer), TestContext.Current.CancellationToken);
        var registry = new FailingOnceRegistry(Model);
        using var ctx = Context(ObjectLinks.ResultsLibrary(), registry: registry);
        var page = Render(ctx);

        var error = page.Find("[data-testid=library-error]");
        Assert.Contains("Saved runs were not read", error.TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("disk", error.TextContent, StringComparison.Ordinal);
        Assert.Empty(page.FindAll("[data-testid=library-empty]"));

        await page.InvokeAsync(() => page.Find("[data-testid=library-reload]").Click());
        page.WaitForAssertion(() => Assert.Single(page.FindAll("[data-testid=library-row]")));
    }

    /// <summary>A portal that holds every answer until <see cref="Open"/>, then says it knows nothing.</summary>
    private sealed class GateHandler : HttpMessageHandler
    {
        private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _asked;

        public int Asked => _asked;

        public void Open() => _gate.TrySetResult();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _asked);
            await _gate.Task.WaitAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }
    }

    /// <summary>A registry whose first read fails as a full or unreadable disk would.</summary>
    private sealed class FailingOnceRegistry(ModelDefinition model) : IModelRegistry
    {
        private bool _failed;

        public Task<IReadOnlyList<ModelDefinition>> ListAsync(CancellationToken ct = default)
        {
            if (!_failed)
            {
                _failed = true;
                throw new IOException("disk");
            }

            return Task.FromResult<IReadOnlyList<ModelDefinition>>([model]);
        }

        public Task<ModelDefinition?> GetAsync(string id, CancellationToken ct = default) => Task.FromResult<ModelDefinition?>(id == model.Id ? model : null);

        public Task UpsertAsync(ModelDefinition model, CancellationToken ct = default) => Task.CompletedTask;

        public Task<bool> DeleteAsync(string id, CancellationToken ct = default) => Task.FromResult(false);
    }
}
