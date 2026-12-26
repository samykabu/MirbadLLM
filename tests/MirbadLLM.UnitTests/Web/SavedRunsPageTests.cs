using System.Net;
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
using TestContext = Xunit.TestContext;
using MirbadLLM.Web.Components.Ui;
using FakeHttpMessageHandler = MirbadLLM.UnitTests.Orchestration.Fakes.FakeHttpMessageHandler;
using FakeModelRegistry = MirbadLLM.UnitTests.Orchestration.Fakes.FakeModelRegistry;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names

/// <summary>
/// Saved runs in option C (changes.md 5.24 to 5.30, owner decisions of phase 4): the run address selects a benchmark or a
/// tuning run on arrival and says so when it names none; the bare address lists the models; a tuning run shows each
/// candidate's figures; Publish asks first and a refusal says nothing is public; Delete names the run and its
/// publication, deletes nothing before the confirm and removes the row after it, audited.
/// </summary>
public sealed class SavedRunsPageTests : IDisposable
{
    private const string Older = "20261202T100500Z";
    private const string Newer = "20261209T214000Z";
    private const string Tuned = "20261209T221000Z";

    private static readonly ModelDefinition Model = new() { Id = "qwen", ServedName = "Qwen", ModelPath = "Qwen", MemoryBudgetGiB = 44 };

    private readonly string _dataPath = Path.Combine(Path.GetTempPath(), "mirbadllm-savedruns-" + Guid.NewGuid().ToString("N"));
    private readonly BenchmarkStore _store;
    private readonly PerNodeApiTests.RecordingAuditLog _audit = new();
    private readonly Toasts _toasts = new();

    public SavedRunsPageTests() => _store = new BenchmarkStore(Options.Create(new MirbadLLMOptions { DataPath = _dataPath }));

    public void Dispose()
    {
        if (Directory.Exists(_dataPath))
        {
            Directory.Delete(_dataPath, recursive: true);
        }
    }

    private static DateTimeOffset At(string id) => DateTimeOffset.ParseExact(id, "yyyyMMdd'T'HHmmss'Z'", System.Globalization.CultureInfo.InvariantCulture,
        System.Globalization.DateTimeStyles.AssumeUniversal);

    private static BenchmarkRun Bench(string id, string model = "qwen") =>
        new(id, model, BenchmarkOrigin.OnDemand, At(id), At(id).AddMinutes(6), Model with { Id = model }, null, Results.Make(48.2, 612), null, false);

    private static TuningRun Tune(string id) =>
        new(id, "qwen", TuningGoal.InteractiveChat, At(id), At(id).AddMinutes(58), TuningRunStatus.Completed, Model,
        [
            new(0, "Baseline", "Baseline", Model, "h0", CandidateOutcome.Accepted, null, Results.Make(48.2, 612, 0.84), 1.0, null),
            new(1, "MTP × 2", "Speculative", Model, "h1", CandidateOutcome.Accepted, null, Results.Make(51.8, 648, 0.86), 1.074, null),
            new(2, "Max num seqs 8", "Max num seqs", Model, "h2", CandidateOutcome.Rejected, "below the baseline", Results.Make(48.6, 402, 0.62), 0.981, null),
        ], 1, 7.4, null, []);

    private async Task SeedAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        await _store.SaveBenchmarkAsync(Bench(Older), ct);
        await _store.SaveBenchmarkAsync(Bench(Newer), ct);
        await _store.SaveTuningAsync(Tune(Tuned), ct);
    }

    private BunitContext Context(string address, bool credential = false, HttpMessageHandler? portal = null, UserRole? role = null)
    {
        var ctx = new BunitContext();
        if (role is { } signedIn) ctx.SignIn(signedIn);
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelRegistry>(new FakeModelRegistry().Add(Model));
        ctx.Services.AddSingleton(_store);
        ctx.Services.AddSingleton<IAuditLog>(_audit);
        ctx.Services.AddSingleton(_toasts);
        ctx.Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(
            credential ? new Dictionary<string, string?> { ["MirbadLLM:Almanac:PublisherToken"] = "test-only" } : []).Build());
        var client = ctx.Services.AddHttpClient(AlmanacPublisher.ClientName);
        if (portal is not null) client.ConfigurePrimaryHttpMessageHandler(() => portal);
        ctx.Services.AddSingleton<AlmanacPublisher>();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo(address);
        return ctx;
    }

    private static IRenderedComponent<SavedRuns> Render(BunitContext ctx, string? model = "qwen")
    {
        var page = ctx.Render<SavedRuns>(p => p.Add(c => c.ModelId, model));
        page.WaitForAssertion(() => Assert.Empty(page.FindAll("[data-testid=saved-runs-loading]")), TimeSpan.FromSeconds(5));
        return page;
    }

    private static string Title(IRenderedComponent<SavedRuns> page) => page.Find("[data-testid=run-detail] .c-ch h2").TextContent;

    [Fact]
    public async Task TheRunAddress_SelectsThatRun_BenchmarkOrTuning_AndARowLinkCarriesItsId()
    {
        await SeedAsync();
        using var ctx = Context(ObjectLinks.Run("qwen", Tuned));
        var page = Render(ctx);

        page.WaitForAssertion(() => Assert.StartsWith("Tuning · ", Title(page), StringComparison.Ordinal));
        Assert.Contains("c-sel", page.Find($"[data-testid=run-row-{Tuned}]").ClassName, StringComparison.Ordinal);
        Assert.Equal(ObjectLinks.Run("qwen", Older), page.Find($"[data-testid=run-pick-{Older}]").GetAttribute("href"));
        Assert.Equal($"Benchmark · {UiFormat.ShortDate(At(Older))}", page.Find($"[data-testid=run-pick-{Older}]").TextContent); // the one date format
        Assert.Equal(UiFormat.RunTime(At(Older)), page.Find($"[data-testid=run-pick-{Older}]").GetAttribute("title")); // the full time in the tooltip

        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo(ObjectLinks.Run("qwen", Older));
        page.WaitForAssertion(() => Assert.Contains("c-sel", page.Find($"[data-testid=run-row-{Older}]").ClassName, StringComparison.Ordinal));
        Assert.StartsWith("Benchmark · ", Title(page), StringComparison.Ordinal);
        Assert.NotNull(page.Find($"[data-testid=history-benchmark-{Older}]"));
    }

    [Fact]
    public async Task WithoutARun_TheNewestIsSelected_AndTheTabOpensFromTheAddress()
    {
        await SeedAsync();
        using var ctx = Context(ObjectLinks.SavedRuns("qwen") + "#publish");
        var page = Render(ctx);

        page.WaitForAssertion(() => Assert.Contains("c-sel", page.Find($"[data-testid=run-row-{Tuned}]").ClassName, StringComparison.Ordinal));
        Assert.NotNull(page.Find("[data-testid=run-part-publish]"));
        Assert.Equal("3 runs", page.Find("[data-testid=saved-runs-kind-all]").TextContent.Replace("All · ", "", StringComparison.Ordinal) + " runs");
    }

    [Fact]
    public async Task AnIdThatNamesNoRun_SaysSo_AndSelectsNothingInItsPlace()
    {
        await SeedAsync();
        using var ctx = Context(ObjectLinks.Run("qwen", "20250101T000000Z"));
        var page = Render(ctx);

        page.WaitForAssertion(() => Assert.Contains("There is no saved run 20250101T000000Z of Qwen", page.Find("[data-testid=run-missing]").TextContent, StringComparison.Ordinal));
        Assert.Empty(page.FindAll("[data-testid=run-detail]"));
        Assert.Empty(page.FindAll("tr.c-sel"));
    }

    [Fact]
    public async Task TheBareAddress_ListsTheModels_WithCounts_NewestRun_AndRemovedModels()
    {
        await SeedAsync();
        await _store.SaveBenchmarkAsync(Bench(Older, "old-7b"), TestContext.Current.CancellationToken);
        using var ctx = Context("benchmark-history");
        var page = Render(ctx, model: null);

        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=saved-model-qwen]")));
        var cells = page.FindAll("[data-testid=saved-model-qwen] td").Select(td => td.TextContent.Trim()).ToList();
        Assert.Equal(["2", "1"], cells.Skip(1).Take(2));
        Assert.StartsWith("Tuning · ", cells[3], StringComparison.Ordinal);
        Assert.Contains("Removed model", page.Find("[data-testid=saved-model-old-7b]").TextContent, StringComparison.Ordinal);
        Assert.Contains("2 models · 4 benchmark and tuning runs", page.Find("[data-testid=page-stamp]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATuningRun_ShowsEveryCandidatesFiguresAndScore()
    {
        await SeedAsync();
        using var ctx = Context(ObjectLinks.Run("qwen", Tuned));
        var page = Render(ctx);

        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=run-candidates]")));
        var best = page.Find("[data-testid=run-candidate-1]").TextContent;
        Assert.Contains("51.8", best, StringComparison.Ordinal);
        Assert.Contains("648", best, StringComparison.Ordinal);
        Assert.Contains("×1.074", best, StringComparison.Ordinal);
        Assert.Contains("Best", best, StringComparison.Ordinal);
        Assert.Contains("Rejected", page.Find("[data-testid=run-candidate-2]").TextContent, StringComparison.Ordinal);
        Assert.Contains("+7.4%", page.Find($"[data-testid=run-row-{Tuned}]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Delete_NamesTheRunAndItsPublication_DeletesNothingBeforeTheConfirm_AndTheRowGoesAfter()
    {
        await SeedAsync();
        await _store.RecordPublicationAsync($"benchmark\nqwen\n{Newer}", Guid.NewGuid(), DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);
        using var ctx = Context(ObjectLinks.Run("qwen", Newer));
        var page = Render(ctx);
        string file = Path.Combine(_dataPath, "benchmarks", "qwen", Newer + ".json");

        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=run-delete]")));
        page.ClickAt("[data-testid=run-delete]");
        var dialog = page.Find("[data-testid=run-delete-dialog]");
        Assert.Equal("true", dialog.GetAttribute("data-open"));
        Assert.Contains($"Delete the benchmark run of {UiFormat.ShortDate(At(Newer))}?", dialog.TextContent, StringComparison.Ordinal);
        Assert.Contains("Qwen", dialog.TextContent, StringComparison.Ordinal);
        Assert.Contains("its figures, its checks and answers", page.Find("[data-testid=run-delete-goes]").TextContent, StringComparison.Ordinal);
        var published = page.Find("[data-testid=run-delete-published]").TextContent;
        Assert.Contains("stays on Model Almanac", published, StringComparison.Ordinal);
        Assert.Contains("Withdraw it first", published, StringComparison.Ordinal);
        Assert.Contains("Publishing keeps its record", published, StringComparison.Ordinal);

        page.ClickAt("[data-testid=run-delete-dialog-cancel]");
        Assert.True(File.Exists(file));
        Assert.Empty(_audit.Lines);

        page.ClickAt("[data-testid=run-delete]");
        await page.ClickAtAsync("[data-testid=run-delete-dialog-confirm]");

        page.WaitForAssertion(() => Assert.Empty(page.FindAll($"[data-testid=run-row-{Newer}]")));
        Assert.False(File.Exists(file));
        Assert.DoesNotContain("run=", ctx.Services.GetRequiredService<NavigationManager>().Uri, StringComparison.Ordinal);
        Assert.Contains(_toasts.Entries, t => t.Outcome.Text.StartsWith("Deleted the benchmark run of", StringComparison.Ordinal));
        var line = Assert.Single(_audit.Lines);
        Assert.Equal((AuditActions.RunDelete, AuditResults.Succeeded, "qwen", Newer), (line.Action, line.Result, line.ModelId, line.Target));
        Assert.NotNull(await _store.PublicationAsync($"benchmark\nqwen\n{Newer}", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Archive_MovesTheRunUnderArchived_WhereItCannotBeStarted_AndUnarchiveBringsItBack()
    {
        await SeedAsync();
        using var ctx = Context(ObjectLinks.Run("qwen", Newer));
        var page = Render(ctx);
        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=run-open]")));
        Assert.Empty(page.FindAll("[data-testid=saved-runs-archived]"));

        await page.ClickAtAsync("[data-testid=run-archive]");
        page.WaitForAssertion(() => Assert.Empty(page.FindAll($"[data-testid=run-row-{Newer}]")));
        Assert.Equal("All · 2", page.Find("[data-testid=saved-runs-kind-all]").TextContent);

        await page.ClickAtAsync("[data-testid=saved-runs-archived]");
        page.WaitForAssertion(() => Assert.Contains("c-sel", page.Find($"[data-testid=run-row-{Newer}]").ClassName, StringComparison.Ordinal));
        Assert.NotNull(page.Find("[data-testid=run-archived]"));
        Assert.Empty(page.FindAll("[data-testid=run-open]"));
        Assert.Empty(page.FindAll("[data-testid=run-compare]"));
        Assert.NotNull(page.Find($"[data-testid=history-benchmark-{Newer}]")); // its results stay

        await page.ClickAtAsync("[data-testid=run-archive]");
        page.WaitForAssertion(() => Assert.NotNull(page.Find($"[data-testid=run-row-{Older}]")));
        Assert.NotNull(page.Find($"[data-testid=run-row-{Newer}]"));
        Assert.Equal([AuditActions.RunArchive, AuditActions.RunUnarchive], _audit.Lines.Select(l => l.Action));
    }

    [Fact]
    public async Task ALinkToAnArchivedRun_OpensItUnderArchived()
    {
        await SeedAsync();
        await _store.SetRunArchivedAsync("qwen", Tuned, tuning: true, archived: true, TestContext.Current.CancellationToken);
        using var ctx = Context(ObjectLinks.Run("qwen", Tuned));
        var page = Render(ctx);
        page.WaitForAssertion(() => Assert.Equal("true", page.Find("[data-testid=saved-runs-archived]").GetAttribute("aria-pressed")));
        Assert.StartsWith("Tuning · ", Title(page), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AViewer_SeesNoArchiveAndNoDelete()
    {
        await SeedAsync();
        using var ctx = Context(ObjectLinks.Run("qwen", Newer), role: UserRole.Viewer);
        var page = Render(ctx);
        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=run-detail]")));
        Assert.Empty(page.FindAll("button[data-testid=run-archive], button[data-testid=run-delete]"));
    }

    [Fact]
    public async Task Delete_OfAWithdrawnRun_SaysPublishingKeepsTheRecord_AndATuningRunNamesItsCandidates()
    {
        await SeedAsync();
        string source = $"tuning/qwen/{Tuned}";
        var id = Guid.NewGuid();
        await _store.RecordPublicationAsync(source, id, DateTimeOffset.UtcNow.AddDays(-1), TestContext.Current.CancellationToken);
        await _store.RecordWithdrawalAsync(source, id, DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);
        using var ctx = Context(ObjectLinks.Run("qwen", Tuned));
        var page = Render(ctx);

        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=run-delete]")));
        page.ClickAt("[data-testid=run-delete]");
        Assert.Contains("3 candidates", page.Find("[data-testid=run-delete-goes]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Publishing keeps its record of the withdrawn publication", page.Find("[data-testid=run-delete-withdrawn]").TextContent, StringComparison.Ordinal);
        Assert.Empty(page.FindAll("[data-testid=run-delete-published]"));
    }

    [Fact]
    public async Task Delete_OfARunAlreadyGone_IsARefusalInTheDialog()
    {
        await SeedAsync();
        using var ctx = Context(ObjectLinks.Run("qwen", Older));
        var page = Render(ctx);
        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=run-delete]")));
        page.ClickAt("[data-testid=run-delete]");
        Assert.True(_store.DeleteBenchmark("qwen", Older)); // another admin was quicker

        await page.ClickAtAsync("[data-testid=run-delete-dialog-confirm]");

        page.WaitForAssertion(() => Assert.Contains("already gone", page.Find("[data-testid=run-delete-dialog-refusal]").TextContent, StringComparison.Ordinal));
        Assert.Equal(AuditResults.Refused, Assert.Single(_audit.Lines).Result);
    }

    [Fact]
    public async Task Publish_WithoutACredential_IsOffWithItsReason_AndLinksToPublishing()
    {
        await SeedAsync();
        using var ctx = Context(ObjectLinks.Run("qwen", Newer) + "#publish");
        var page = Render(ctx);

        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=run-no-credential]")));
        Assert.True(page.Find("[data-testid=publish-almanac]").HasAttribute("disabled"));
        Assert.Equal("almanac-publisher", page.Find("[data-testid=run-pair]").GetAttribute("href"));
        Assert.Equal("—", page.Find("[data-testid=run-publication-state]").TextContent.Trim());
        Assert.Empty(page.FindAll("[data-testid=run-withdraw-check]"));
        Assert.NotEmpty(page.Find("[data-testid=run-snapshot]").TextContent);
    }

    [Fact]
    public async Task Publish_AsksFirst_SendsExactlyTheSnapshotShown_AndARefusalSaysNothingIsPublic()
    {
        await SeedAsync();
        int calls = 0;
        using var portal = new FakeHttpMessageHandler
        {
            Handler = _ => ++calls == 1
                ? new HttpResponseMessage(HttpStatusCode.BadGateway)
                : new HttpResponseMessage(HttpStatusCode.Created) { Content = System.Net.Http.Json.JsonContent.Create(new { id = "00000000-0000-4000-8000-000000000001" }) },
        };
        using var ctx = Context(ObjectLinks.Run("qwen", Newer) + "#publish", credential: true, portal: portal);
        var page = Render(ctx);

        page.WaitForAssertion(() => Assert.False(page.Find("[data-testid=publish-almanac]").HasAttribute("disabled")), TimeSpan.FromSeconds(5));
        page.Find("[data-testid=run-family]").Input("Qwen Family");
        string shown = page.Find("[data-testid=run-snapshot]").TextContent;
        Assert.Contains("Qwen Family", shown, StringComparison.Ordinal);
        page.ClickAt("[data-testid=publish-almanac]");
        Assert.Contains("Publish the benchmark run of", page.Find("[data-testid=publish-almanac-dialog]").TextContent, StringComparison.Ordinal);
        Assert.Empty(portal.Requests);

        await page.ClickAtAsync("[data-testid=publish-almanac-dialog-confirm]");
        page.WaitForAssertion(() => Assert.Contains("Nothing is public", page.Find("[data-testid=publish-almanac-dialog-refusal]").TextContent, StringComparison.Ordinal));

        await page.ClickAtAsync("[data-testid=publish-almanac-dialog-confirm]");
        page.WaitForAssertion(() => Assert.Equal("Published", page.Find("[data-testid=run-publication-state]").TextContent.Trim()));
        Assert.Equal(shown, portal.RequestBodies[^1].ReplaceLineEndings("\n"));
        Assert.Contains("Published", page.Find($"[data-testid=run-row-{Newer}]").TextContent, StringComparison.Ordinal);
        Assert.NotNull(page.Find("[data-testid=run-withdraw]"));
    }

    [Fact]
    public async Task EvidenceTicks_BelongToOneRun_AndNeverCarryOver()
    {
        var withProtocol = Bench(Newer) with { Result = Results.Make(48.2, 612) with { Protocol = new BenchmarkProtocol(2, "v2", 1, 3, [1, 16], [256], "max_tokens", "mixed", 0, "off", "monotonic", "median", "sum") } };
        await _store.SaveBenchmarkAsync(withProtocol, TestContext.Current.CancellationToken);
        await _store.SaveBenchmarkAsync(Bench(Older) with { Result = withProtocol.Result }, TestContext.Current.CancellationToken);
        using var ctx = Context(ObjectLinks.Run("qwen", Newer) + "#publish");
        var page = Render(ctx);

        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=evidence-protocol]")));
        string before = page.Find("[data-testid=run-snapshot]").TextContent;
        page.Find("[data-testid=evidence-protocol]").Change(true);
        Assert.NotEqual(before, page.Find("[data-testid=run-snapshot]").TextContent);

        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo(ObjectLinks.Run("qwen", Older) + "#publish");
        page.WaitForAssertion(() => Assert.Contains("c-sel", page.Find($"[data-testid=run-row-{Older}]").ClassName, StringComparison.Ordinal));
        Assert.False(page.Find("[data-testid=evidence-protocol]").HasAttribute("checked"));
    }

    [Fact]
    public async Task AModelWhoseRunsCannotBeRead_SaysSo_AndOffersTheNextStep()
    {
        Directory.CreateDirectory(Path.Combine(_dataPath, "benchmarks", "qwen"));
        await File.WriteAllTextAsync(Path.Combine(_dataPath, "benchmarks", "qwen", "broken.json"), "{ not json", TestContext.Current.CancellationToken);
        using var ctx = Context(ObjectLinks.SavedRuns("qwen"));
        var page = Render(ctx);

        page.WaitForAssertion(() => Assert.Contains("No readable runs for Qwen", page.Find("[data-testid=saved-runs-unreadable]").TextContent, StringComparison.Ordinal));
        Assert.Contains(page.FindAll("[data-testid=saved-runs-unreadable] a"), a => a.GetAttribute("href") == ObjectLinks.ModelBenchmark("qwen"));
    }

    [Fact]
    public void NoSavedRunAtAll_IsTheEmptyState_WithItsNextStep()
    {
        using var ctx = Context("benchmark-history");
        var page = Render(ctx, model: null);

        page.WaitForAssertion(() => Assert.Contains("No saved runs yet", page.Find("[data-testid=saved-runs-empty]").TextContent, StringComparison.Ordinal));
        Assert.NotEmpty(page.FindAll("[data-testid=saved-runs-empty] a[href=models]"));
    }
}
