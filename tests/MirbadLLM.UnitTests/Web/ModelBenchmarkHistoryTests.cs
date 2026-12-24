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
using FakeModelRegistry = MirbadLLM.UnitTests.Orchestration.Fakes.FakeModelRegistry;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// bUnit tests for the Benchmark page's History part (option C): the workload and the settings summary render as a
/// small, muted second line under the "When" cell instead of their own column, every column carries its unit, and the
/// history is paged. Also Saved runs' publication of a benchmark run (option C since phase 4; SavedRunsPageTests has the rest).
/// </summary>
public sealed class ModelBenchmarkHistoryTests : IDisposable
{
    private readonly string _dataPath = Path.Combine(Path.GetTempPath(), "mirbadllm-bench-history-" + Guid.NewGuid().ToString("N"));

    private static readonly ModelDefinition Model = new() { Id = "qwen", ServedName = "Qwen", ModelPath = "Qwen", MemoryBudgetGiB = 44 };

    public void Dispose()
    {
        if (Directory.Exists(_dataPath))
        {
            Directory.Delete(_dataPath, recursive: true);
        }
    }

    private static BenchmarkRun MakeRun(string id, ModelDefinition settings, BenchmarkResult? result = null) => new(
        id, "qwen", BenchmarkOrigin.OnDemand, DateTimeOffset.UtcNow.AddMinutes(-10), DateTimeOffset.UtcNow,
        settings, FakeCluster.Hash(settings), result ?? Results.Make(15.7, 159), Error: null, Cancelled: false);

    [Fact]
    public async Task Publication_requires_explicit_click_and_sends_exactly_the_preview()
    {
        const string id = "00000000-0000-4000-8000-000000000001";
        var (ctx, _) = MakeContext(MakeRun("publish-test", Model));
        using var context = ctx;
        using var handler = new MirbadLLM.UnitTests.Orchestration.Fakes.FakeHttpMessageHandler
        {
            Handler = _ => new HttpResponseMessage(System.Net.HttpStatusCode.Created)
            {
                Content = System.Net.Http.Json.JsonContent.Create(new { id }),
            },
        };
        ctx.Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["MirbadLLM:Almanac:PublisherToken"] = "test-only" }).Build());
        ctx.Services.AddHttpClient(AlmanacPublisher.ClientName).ConfigurePrimaryHttpMessageHandler(() => handler);
        ctx.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().NavigateTo("benchmark-history/qwen?run=publish-test#publish");
        var page = ctx.Render<SavedRuns>(p => p.Add(c => c.ModelId, "qwen"));
        // Option C: the snapshot is on the Publish tab at once; Publish asks first, and only the confirm sends it.
        page.WaitForAssertion(() => Assert.False(page.Find("[data-testid=publish-almanac]").HasAttribute("disabled")), TimeSpan.FromSeconds(5));
        var preview = page.Find("[data-testid=run-snapshot]").TextContent;
        page.ClickAt("[data-testid=publish-almanac]");
        Assert.Empty(handler.Requests);
        await page.ClickAtAsync("[data-testid=publish-almanac-dialog-confirm]");
        page.WaitForAssertion(() => Assert.Contains($"/benchmarks/?result={id}", page.Markup));
        Assert.Equal(preview, Assert.Single(handler.RequestBodies).ReplaceLineEndings("\n"));
        Assert.Equal("Bearer", Assert.Single(handler.Requests).Headers.Authorization?.Scheme);
        Assert.DoesNotContain("test-only", page.Markup);
    }

    [Fact]
    public async Task Saved_runs_discovers_archived_history_and_exports_only_measurements()
    {
        var snapshot = Model with { ModelPath = "private-folder", Sources = [new("org/checkpoint", "private-folder", "v2")] };
        var run = MakeRun("archived-run", snapshot);
        var (ctx, store) = MakeContext(run, Model with { Id = "different-model" });
        using var context = ctx;
        var now = DateTimeOffset.UtcNow;
        var tuning = new TuningRun("tune-only", "other-history", TuningGoal.Balanced, now, now,
            TuningRunStatus.Completed, Model, [], null, null, null, []);
        await store.SaveTuningAsync(tuning, Xunit.TestContext.Current.CancellationToken);

        ctx.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().NavigateTo("benchmark-history/qwen#publish");
        var page = ctx.Render<SavedRuns>(p => p.Add(c => c.ModelId, "qwen"));
        // "Archived" reads "Removed model" (changes.md 5.29); the history of a model no longer registered stays readable.
        page.WaitForAssertion(() => Assert.Contains("removed model", page.Find("[data-testid=saved-runs-model]").TextContent));
        Assert.Contains("other-history", page.Markup);
        Assert.Contains("no longer registered", page.Find("[data-testid=saved-runs-runs]").TextContent);
        var json = page.Find("[data-testid=run-snapshot]").TextContent;
        using var document = System.Text.Json.JsonDocument.Parse(json);
        Assert.Equal("org/checkpoint", document.RootElement.GetProperty("repository").GetString());
        Assert.Equal(1, document.RootElement.GetProperty("schemaVersion").GetInt32());
        Assert.NotEmpty(document.RootElement.GetProperty("generation").EnumerateArray());
        Assert.DoesNotContain("private-folder", json);
        Assert.DoesNotContain("configHash", json);
        Assert.Single(page.FindAll("a[download]"));
    }

    private (Bunit.BunitContext Ctx, BenchmarkStore Store) MakeContext(BenchmarkRun run, ModelDefinition? model = null)
    {
        var registry = new FakeModelRegistry().Add(model ?? Model);
        var cluster = new FakeCluster().Running(model ?? Model);
        var suite = new FakeSuite(cluster);
        var options = Options.Create(new MirbadLLMOptions { DataPath = _dataPath, VllmImage = "default-image" });
        var maintenance = new MaintenanceModeService(options);
        var store = new BenchmarkStore(options);
        store.SaveBenchmarkAsync(run).GetAwaiter().GetResult();

        var jobs = new ModelJobService(registry, cluster, cluster, suite, store, maintenance, new FakeMetricsHistory(), new FakeGpu(0),
            new StartupTimeTracker(), options, new ModelJobOptions(), NullLogger<ModelJobService>.Instance, new ContainerNetworkTargets());

        var ctx = new Bunit.BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelRegistry>(registry);
        ctx.Services.AddSingleton<IModelRuntime>(cluster);
        ctx.Services.AddSingleton<IModelLauncher>(cluster);
        ctx.Services.AddSingleton(jobs);
        ctx.Services.AddSingleton(store);
        ctx.Services.AddSingleton<Microsoft.Extensions.Configuration.IConfiguration>(
            new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());
        ctx.Services.AddHttpClient();
        ctx.Services.AddSingleton<AlmanacPublisher>();
        ctx.Services.AddSingleton<IMaintenanceMode>(maintenance);
        ctx.Services.AddSingleton<MirbadLLM.Web.Components.Ui.Toasts>();
        return (ctx, store);
    }

    private static Bunit.IRenderedComponent<ModelBenchmark> RenderReady(Bunit.BunitContext ctx, string id, string part = "history")
    {
        var cut = ctx.Render<ModelBenchmark>(p => p.Add(x => x.Id, id));
        cut.WaitForState(() => cut.FindAll("[data-testid=benchmark-runs]").Count > 0, TimeSpan.FromSeconds(10)); // MN-090: the 1 s default flakes under CI load
        if (part != "result")
        {
            cut.ClickAt($"[data-testid=benchmark-parts-tab-{part}]");
            cut.WaitForState(() => cut.FindAll($"[data-testid=benchmark-part-{part}]").Count > 0, TimeSpan.FromSeconds(10));
        }

        return cut;
    }

    [Fact]
    public void HistoryRow_ShowsWorkloadAndSettingsAsAMutedSecondLine_UnderWhen_NotItsOwnColumn()
    {
        var tuned = Model with { Speculative = new SpeculativeDecoding("mtp", 2), MaxNumSeqs = 16 };
        var run = MakeRun("run-1", tuned);
        var (ctx, _) = MakeContext(run);
        using var _ = ctx;

        var cut = RenderReady(ctx, "qwen");

        var table = cut.Find("[data-testid=benchmark-history]");

        // No standalone "Settings" column: the settings measured are the second line of When (option C: with the workload).
        var headerLabels = table.QuerySelectorAll("thead th").Select(s => s.TextContent).ToList();
        Assert.DoesNotContain(headerLabels, h => h.StartsWith("Settings", StringComparison.Ordinal));

        var row = cut.Find("[data-testid=history-row-run-1]");
        var whenCell = row.QuerySelectorAll("td")[1];

        Assert.Equal(UiFormat.ShortDate(run.StartedAt), whenCell.QuerySelector("a.c-name")!.TextContent);
        Assert.Equal(UiFormat.RunTime(run.StartedAt), whenCell.QuerySelector("a.c-name")!.GetAttribute("title")); // the full time stays in the tooltip

        var settingsLine = whenCell.QuerySelector(".c-sub")!;
        Assert.Equal("Classic suite · " + SettingChanges.Summary(tuned), settingsLine.TextContent);
        Assert.Contains("MTP", settingsLine.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void HistoryTable_PutsTheUnitUnderEachColumnName_InPlaceOfHelpPopups()
    {
        // Option C (cov 22): the unit and the meaning sit under each column name and in the footer, so no pop-up is needed.
        var run = MakeRun("run-1", Model);
        var (ctx, _) = MakeContext(run);
        using var _ = ctx;

        var cut = RenderReady(ctx, "qwen");

        var headers = cut.FindAll("[data-testid=benchmark-history] thead th small").Select(s => s.TextContent).ToList();
        Assert.Equal(["workload · settings measured", "tok/s", "total tok/s", "p95 s, N = 16", "correct", "and noise"], headers);
        Assert.Empty(cut.FindAll("[data-testid^=colhelp-]"));
        // First token p95 is a column at every desktop width (MB-02): no class hides it below 1500 px any more.
        Assert.DoesNotContain("col-wide", cut.Find("[data-testid=benchmark-history]").OuterHtml, StringComparison.Ordinal);
    }

    [Fact]
    public async Task History_IsPaged_AndTheComparePickSurvivesAPageChange()
    {
        var (ctx, store) = MakeContext(MakeRun("run-00", Model));
        using var _ = ctx;
        for (int i = 1; i < 30; i++)
        {
            await store.SaveBenchmarkAsync(MakeRun($"run-{i:00}", Model), Xunit.TestContext.Current.CancellationToken);
        }

        var cut = RenderReady(ctx, "qwen");

        // Six rows keep the page one window high (the design's pager offers 6, 12 and 25).
        Assert.Equal(6, cut.FindAll("[data-testid=benchmark-history] tbody tr").Count);
        Assert.Equal("1–6 of 30 runs", cut.Find("[data-testid=benchmark-history-pager-range]").TextContent);
        Assert.Equal("Pagination", cut.Find("[data-testid=benchmark-history-pager]").GetAttribute("aria-label"));

        var first = cut.Find("[data-testid=benchmark-history] tbody tr input[type=checkbox]");
        string firstId = first.GetAttribute("data-testid")!;
        cut.ChangeAt($"[data-testid={firstId}]", true);
        cut.ClickAt("[data-testid=benchmark-history-pager-next]");
        cut.WaitForAssertion(() => Assert.DoesNotContain(cut.FindAll("[data-testid=benchmark-history] tbody tr input[type=checkbox]"),
            box => box.GetAttribute("data-testid") == firstId), TimeSpan.FromSeconds(5));
        cut.ClickAt("[data-testid=benchmark-history-pager-prev]");
        cut.WaitForAssertion(() => Assert.True(cut.Find($"[data-testid={firstId}]").HasAttribute("checked")), TimeSpan.FromSeconds(5));
        Assert.Equal("1", cut.Find("[data-testid=benchmark-parts-tab-compare-count]").TextContent);
    }

    [Fact]
    public void EmbeddingModel_HistoryShowsInputTokS_LatencyAndVectors_NotGenerationColumns()
    {
        var embedder = Model with { ExtraArgs = ["--runner", "pooling"], ToolCallParser = null, ReasoningParser = null };
        var run = MakeRun("run-1", embedder, Results.Embeddings(in1: 1234, in16: 5678, p95At16: 0.25));
        var (ctx, _) = MakeContext(run, embedder);
        using var _ = ctx;

        var cut = RenderReady(ctx, "qwen");

        var headers = cut.FindAll("[data-testid=benchmark-history] thead th").Select(th => th.TextContent).ToList();
        Assert.Contains(headers, h => h.Contains("input tok/s", StringComparison.Ordinal));
        Assert.Contains(headers, h => h.Contains("Latencyp95 ms, N = 16", StringComparison.Ordinal));
        Assert.Contains(headers, h => h.Contains("Vectors", StringComparison.Ordinal));
        Assert.DoesNotContain(headers, h => h.Contains("First token", StringComparison.Ordinal) || h.Contains("Answers", StringComparison.Ordinal));

        var row = cut.Find("[data-testid=history-row-run-1]").TextContent;
        Assert.Contains("1,234", row, StringComparison.Ordinal);
        Assert.Contains("5,678", row, StringComparison.Ordinal);
        Assert.Contains("250", row, StringComparison.Ordinal);
        Assert.Contains("Valid", row, StringComparison.Ordinal);

        cut.ClickAt("[data-testid=benchmark-parts-tab-result]");
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=benchmark-result-embeddings]")), TimeSpan.FromSeconds(5));
        Assert.NotNull(cut.Find("[data-testid=benchmark-embedding-intro]"));
        Assert.Empty(cut.FindAll("[data-testid=benchmark-result-levels]"));
        Assert.Empty(cut.FindAll("[data-testid=benchmark-result-tool]"));
        Assert.Contains("Valid", cut.Find("[data-testid=benchmark-result-vectors]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void PresetPicker_OffersTheGenerationPresets_PlusTheClassicSuite()
    {
        var (ctx, _) = MakeContext(MakeRun("run-1", Model));
        using var _ = ctx;
        var cut = RenderReady(ctx, "qwen", part: "result");

        var options = cut.FindAll("[data-testid=benchmark-preset] option").Select(o => o.GetAttribute("value")).ToList();
        Assert.Equal(["InteractiveChat", "AgentsTools", "Throughput", "LongDocuments", "classic"], options);
        Assert.Contains("One person chatting", cut.Find("[data-testid=benchmark-start] .c-hint").TextContent, StringComparison.Ordinal);
        // The plan names what this workload leaves out (changes.md 4.10).
        Assert.Contains("shared prefix and tool calls", cut.Find("[data-testid=benchmark-workload-intro]").TextContent, StringComparison.Ordinal);

        cut.ChangeAt("[data-testid=benchmark-preset]", "AgentsTools");
        // The plan re-renders after the change event; wait for it instead of reading the previous markup.
        cut.WaitForAssertion(() => Assert.Contains("JSON schema", cut.Find("[data-testid=benchmark-workload-intro]").TextContent, StringComparison.Ordinal),
            TimeSpan.FromSeconds(10));
        Assert.Contains("shared ~8K-token system prompt", cut.Find("[data-testid=benchmark-workload-intro]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void PresetPicker_ForAnEmbeddingModel_OffersEmbeddingsAndClassic()
    {
        var embedder = Model with { ExtraArgs = ["--runner", "pooling"], ToolCallParser = null, ReasoningParser = null };
        var (ctx, _) = MakeContext(MakeRun("run-1", embedder, Results.Embeddings(1000, 4000)), embedder);
        using var _ = ctx;
        var cut = RenderReady(ctx, "qwen", part: "result");

        var options = cut.FindAll("[data-testid=benchmark-preset] option").Select(o => o.GetAttribute("value")).ToList();
        Assert.Equal(["Embeddings", "classic"], options);
    }
}
