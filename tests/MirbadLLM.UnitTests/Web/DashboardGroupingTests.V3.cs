using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The Overview laid out as V3 "Load first" (phase 9, package page): the verdict as the page's first line in its three
/// levels, the six figures in two groups with the window heading the windowed one, the Models card's rows that stay in
/// place across a refresh until Sort again, and "For a new model".
/// </summary>
public sealed partial class DashboardGroupingTests
{
    // ---------- the verdict, on the page ----------

    [Fact]
    public void TheVerdict_IsThePagesFirstLine_InItsThreeLevels_WithTheCountSentence()
    {
        // Green: the short line, no count sentence.
        var calm = new FakeModelRuntime();
        calm.SetStatus(new("qwen", ModelState.Ready));
        calm.SetStatus(new("gemma", ModelState.Ready));
        using (var ctx = Context([Model("qwen", "dgx"), Model("gemma", "dgx")], calm, new FakeNodeStatusCache(Dgx()), new ListOnlyNodeRegistry(Record("dgx", "DGX Spark")), new NodeMetricsHistory()))
        {
            var cut = ctx.Render<Dashboard>();
            var verdict = cut.Find("[data-testid=overview-verdict]");
            Assert.Equal("ok", verdict.GetAttribute("data-level"));
            Assert.Equal("All 2 models Ready 1 node online · Nothing needs you", Words(verdict.TextContent));
            Assert.Empty(cut.FindAll("[data-testid=overview-verdict-counts]"));
            // It is the first thing in the page after the one (visually hidden) heading.
            Assert.True(cut.Markup.IndexOf("data-testid=\"overview-verdict\"", StringComparison.Ordinal)
                < cut.Markup.IndexOf("data-testid=\"overview-v3\"", StringComparison.Ordinal));
        }

        // Amber: how many need you, then the count sentence and the node line.
        var amber = new FakeModelRuntime();
        amber.SetStatus(new("qwen", ModelState.Ready));
        amber.SetStatus(new("gemma", ModelState.Failed, Error: "CUDA out of memory"));
        amber.SetStatus(new("coder", ModelState.Stopped));
        using (var ctx = Context([Model("qwen", "dgx"), Model("gemma", "dgx"), Model("coder", "dgx")], amber, new FakeNodeStatusCache(Dgx()), new ListOnlyNodeRegistry(Record("dgx", "DGX Spark")), new NodeMetricsHistory()))
        {
            var cut = ctx.Render<Dashboard>();
            Assert.Equal("warn", cut.Find("[data-testid=overview-verdict]").GetAttribute("data-level"));
            Assert.StartsWith("1 needs you", Words(cut.Find("[data-testid=overview-verdict]").TextContent), StringComparison.Ordinal);
            Assert.Equal("1 Ready · 1 failed · 1 stopped · 1 node online", Words(cut.Find("[data-testid=overview-verdict-counts]").TextContent));
            Assert.Equal("models/gemma/overview", cut.Find("[data-testid=overview-verdict-failed]").GetAttribute("href"));
        }

        // Red: a window interrupts serving; its one sentence (Short), with its buttons.
        var red = new FakeModelRuntime();
        red.SetStatus(new("qwen", ModelState.Ready));
        using (var ctx = Context([Model("qwen", "dgx")], red, new FakeNodeStatusCache(Dgx()), new ListOnlyNodeRegistry(Record("dgx", "DGX Spark")), new NodeMetricsHistory()))
        {
            ctx.Services.AddSingleton<IMaintenanceMode>(new OneWindow(new MaintenanceState("job-1", "benchmark", "qwen", Now, DateTimeOffset.UtcNow.AddMinutes(10))));
            var cut = ctx.Render<Dashboard>();
            Assert.Equal("bad", cut.Find("[data-testid=overview-verdict]").GetAttribute("data-level"));
            var notice = cut.Find("[data-testid=overview-verdict-notice]");
            Assert.Matches(@"^Serving interrupted API paused for benchmarking: about \d+ min left\. Clients get 503 until the job ends\.", Words(notice.TextContent));
            Assert.Equal("1 Ready · 1 node online", Words(cut.Find("[data-testid=overview-verdict-counts]").TextContent));
            Assert.NotNull(notice.QuerySelector("[data-testid=maintenance-view]"));
            Assert.Equal("dialog", notice.QuerySelector("[data-testid=maintenance-stop]")!.GetAttribute("aria-haspopup"));
        }
    }

    [Fact]
    public void TheVerdict_TellsARestorationInOneSentence_TheLongTextStaysOnTheJobPage()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("qwen", ModelState.Ready));
        runtime.SetStatus(new("gemma", ModelState.Stopped));
        using var ctx = Context([Model("qwen", "dgx"), Model("gemma", "dgx")], runtime, new FakeNodeStatusCache(Dgx()), new ListOnlyNodeRegistry(Record("dgx", "DGX Spark")), new NodeMetricsHistory());
        var window = new MaintenanceState(ModelJobService.ScenarioRecoveryWindowPrefix + "7c9e", "benchmark", "gemma", Now, Now.AddMinutes(5), NodeId: "dgx", PausedModelIds: ["gemma"]);
        ctx.Services.AddSingleton<IMaintenanceMode>(new OneWindow(window));

        var cut = ctx.Render<Dashboard>();

        var notice = cut.Find("[data-testid=overview-verdict-notice]");
        Assert.Equal("restoration", notice.GetAttribute("data-kind"));
        Assert.StartsWith("Serving interrupted gemma is paused. Its clients get 503 until the benchmark job restores it.", Words(notice.TextContent), StringComparison.Ordinal);
        Assert.Equal("Open job", notice.QuerySelector("[data-testid=maintenance-view]")!.TextContent);
        Assert.DoesNotContain("Retry serving restoration", notice.TextContent, StringComparison.Ordinal);
        Assert.Equal("models/gemma/overview", notice.QuerySelector("[data-testid=maintenance-paused] a")!.GetAttribute("href"));
        // One paused rule: the verdict's count and the Models card's flag say the same model.
        Assert.Contains("1 stopped (1 paused)", Words(cut.Find("[data-testid=overview-verdict-counts]").TextContent), StringComparison.Ordinal);
        Assert.Equal("paused, clients get 503", cut.Find("[data-testid=model-off-why-gemma]").TextContent);
    }

    [Fact]
    public void OnePausedRule_TheVerdictCountsWhatTheModelsCardFlags()
    {
        // "Paused" is a model a job paused: the one its window lists (PausedModelIds), here a restoration on the DGX that
        // has not put "held" back. The other stopped models stay ordinary stopped ones, in the verdict and in the card.
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("ready", ModelState.Ready));
        runtime.SetStatus(new("held", ModelState.Stopped));
        runtime.SetStatus(new("exempt", ModelState.Stopped));
        runtime.SetStatus(new("elsewhere", ModelState.Stopped));
        ModelDefinition[] models =
        [
            Model("ready", "dgx"), Model("held", "dgx"), Model("exempt", "dgx") with { KeepServingDuringJobs = true }, Model("elsewhere", "pc"),
        ];
        var cache = new FakeNodeStatusCache(Dgx(), Pc());
        using var ctx = Context(models, runtime, cache, new ListOnlyNodeRegistry(Record("dgx", "DGX Spark"), Record("pc", "Office PC")), new NodeMetricsHistory());
        var window = new MaintenanceState(ModelJobService.ScenarioRecoveryWindowPrefix + "t", "benchmark", "ready", Now, DateTimeOffset.UtcNow.AddMinutes(20),
            NodeId: "dgx", PausedModelIds: ["held"]);
        ctx.Services.AddSingleton<IMaintenanceMode>(new OneWindow(window));

        var cut = ctx.Render<Dashboard>();

        var flagged = models.Where(m => cut.FindAll($"[data-testid=model-off-why-{m.Id}]").Any(e => e.TextContent == "paused, clients get 503")).Select(m => m.Id).ToArray();
        Assert.Equal(["held"], flagged);
        var statuses = models.ToDictionary(m => m.Id, m => new ModelStatus(m.Id, m.Id == "ready" ? ModelState.Ready : ModelState.Stopped), StringComparer.Ordinal);
        var snapshot = new LiveSnapshot(Now, default, models, statuses, null, new Dictionary<string, ModelKpis>(), null, window, null, [window]);
        Assert.Equal((1, 0), VerdictWords.StoppedHeld(snapshot));
        Assert.Contains("3 stopped (1 paused)", Words(cut.Find("[data-testid=overview-verdict-counts]").TextContent), StringComparison.Ordinal);
        Assert.Equal(["model-off-elsewhere", "model-off-exempt"], cut.FindAll("[data-testid=model-table-stopped] tr").Select(r => r.GetAttribute("data-testid")));

        // A node window that lists nothing (a tuning run on the DGX) pauses the API there, which the verdict's first line
        // says; it makes no stopped model "paused": both say "3 stopped" and nothing flagged.
        var tuning = new MaintenanceState("job-t", "tuning", "ready", Now, DateTimeOffset.UtcNow.AddMinutes(20), NodeId: "dgx");
        Assert.Equal((0, 0), VerdictWords.StoppedHeld(snapshot with { Maintenance = tuning, MaintenanceWindows = [tuning] }));
        Assert.Null(VerdictWords.PausedBy([tuning], models[1]));
        Assert.Equal(window, VerdictWords.PausedBy([tuning, window], models[1]));
    }

    // ---------- the figures and the window ----------

    [Fact]
    public void TheWindow_ChangesTheWindowedFiguresOnly_TheNowGroupStays()
    {
        var history = new NodeMetricsHistory();
        history.Hosts["dgx"] = [new HostSample(Now, new MemorySnapshot(119.7, 80), new GpuSnapshot(20, null, null, null))];
        history.Kpis["qwen"] = Gen(10);
        var (ctx, _, _) = TwoNodes(history: history);
        using (ctx)
        {
            ctx.Services.AddSingleton<IRouterStats>(new WindowedRouter());
            var cut = ctx.Render<Dashboard>();

            string NowFigures() => string.Join(" | ", cut.FindAll("[data-testid=figures-now] .c-kpi").Select(k =>
                $"{k.QuerySelector(".c-k")!.TextContent} {k.QuerySelector(".c-v")!.TextContent} {k.QuerySelector(".c-d")?.TextContent}"));

            Assert.Equal(["Generation", "Requests", "Busiest GPU", "For a new model"], cut.FindAll("[data-testid=figures-now] .c-k").Select(k => k.TextContent));
            Assert.Equal(["Failed requests", "First token p95"], cut.FindAll("[data-testid=figures-window] .c-k").Select(k => k.TextContent));
            string before = NowFigures();
            Assert.Equal("4 of 40 · target under 2 %", cut.Find("[data-testid=kpi-errors-detail]").TextContent);

            cut.Find("[data-testid=window-5]").Click();

            cut.WaitForAssertion(() => Assert.Equal("1 of 10 · target under 2 %", cut.Find("[data-testid=kpi-errors-detail]").TextContent));
            Assert.Equal("Last 5 min", cut.Find("[data-testid=figures-window] .c-ov-grph .c-h3").TextContent);
            Assert.Equal(before, NowFigures());
            // The Models card's figures count since start: the window does not name them.
            Assert.Contains("Requests since start", Words(cut.Find("[data-testid=model-table] thead").TextContent), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ForANewModel_IsTheLargestPlaceAfterItsReserve_SkippingNodesThatAreNotLive()
    {
        NodeGroupView Unified(string name, double total, double free, double reserve, NodeState state = NodeState.Online) =>
            new() { Id = name, Name = name, State = state, MemoryModel = MemoryModel.Unified, TotalGiB = total, AvailableGiB = free, ReserveGiB = reserve };
        NodeGroupView Discrete(string name, params GpuHeadroom[] gpus) =>
            new() { Id = name, Name = name, State = NodeState.Online, MemoryModel = MemoryModel.Discrete, TotalGiB = 64, AvailableGiB = 60, Gpus = gpus };

        // Each GPU on its own (a model sits on one), its reserve taken off; the host RAM of a discrete node does not count.
        var best = Dashboard.LargestForNewModel(
        [
            Unified("mac", 192, 179, 8),
            Discrete("pc", new GpuHeadroom(0, "a", null, 16, 6, 10, 1), new GpuHeadroom(1, "b", null, 24, 23, 1, 2)),
            Unified("gone", 512, 500, 0, NodeState.Offline), // not live: its last figure is no place for a model
        ]);
        Assert.Equal((171.0, "mac"), best);

        Assert.Equal((21.0, "pc GPU 1"), Dashboard.LargestForNewModel([Discrete("pc", new GpuHeadroom(0, "a", null, 16, 6, 10, 1), new GpuHeadroom(1, "b", null, 24, 23, 1, 2))]));
        // Free above the total is capped at the total; a reserve larger than the free memory leaves 0, never less.
        Assert.Equal((0.0, "tight"), Dashboard.LargestForNewModel([Unified("tight", 64, 4, 8)]));
        Assert.Equal((56.0, "odd"), Dashboard.LargestForNewModel([Unified("odd", 64, 70, 8)]));
        // No reading at all: no figure.
        Assert.Null(Dashboard.LargestForNewModel([new NodeGroupView { Id = "new", Name = "new", State = NodeState.Online }]));
    }

    [Fact]
    public void ServiceLevel_SaysACleanWindow_FromTheRouter_WhenNoEngineReportsFinishReasons()
    {
        var history = new NodeMetricsHistory();
        history.Kpis["qwen"] = Gen(10); // no finish reasons: the failed-requests trend is empty
        var (ctx, _, _) = TwoNodes(history: history);
        using (ctx)
        {
            ctx.Services.AddSingleton<IRouterStats>(new FakeRouterStats([new RouterModelStats("qwen", 40, 0, 0)], [new RouterModelStats("qwen", 40, 0, 0)]));
            var cut = ctx.Render<Dashboard>();

            Assert.Equal("0 of 40 · target under 2 %", cut.Find("[data-testid=kpi-errors-detail]").TextContent);
            Assert.Equal("last 15 min · no failure in the window", cut.Find("[data-testid=service-level] .c-note").TextContent);
        }
    }

    // ---------- the Models card: rows stay in place until Sort again ----------

    [Fact]
    public async Task TheModelsCard_KeepsItsRowsInPlaceAcrossARefresh_UntilSortAgain()
    {
        var history = new NodeMetricsHistory();
        history.Kpis["qwen"] = Gen(10);
        history.Kpis["small"] = Gen(20);
        history.Kpis["coder"] = Gen(30);
        var (ctx, _, _) = TwoNodes(history: history);
        await using (ctx)
        {
            ctx.Services.AddScoped<LiveDataService>();
            var cut = ctx.Render<Dashboard>();
            string[] Rows() => [.. cut.FindAll("tr[data-testid^=model-row-]").Select(r => r.GetAttribute("data-testid")!)];
            Assert.Equal(["model-row-coder", "model-row-small", "model-row-qwen"], Rows()); // speed, fastest first

            // qwen is now the fastest: its number changes in place, its row does not jump.
            history.Kpis["qwen"] = Gen(50);
            await ctx.Services.GetRequiredService<LiveDataService>().RefreshAsync(Xunit.TestContext.Current.CancellationToken);
            cut.WaitForAssertion(() => Assert.Equal("50", cut.Find("[data-testid=model-tps-qwen]").TextContent.Trim()));
            Assert.Equal(["model-row-coder", "model-row-small", "model-row-qwen"], Rows());

            cut.Find("[data-testid=model-sort-again]").Click();
            Assert.Equal(["model-row-qwen", "model-row-coder", "model-row-small"], Rows());
        }
    }

    /// <summary>The router's finished requests per window: 4 of 40 in 15 min, 1 of 10 in 5 min.</summary>
    private sealed class WindowedRouter : IRouterStats
    {
        public IReadOnlyList<RouterModelStats> Snapshot() => [new RouterModelStats("qwen", 200, 10, 0)];

        public IReadOnlyList<RouterModelStats> FinishedIn(TimeSpan window) =>
            window == TimeSpan.FromMinutes(5) ? [new RouterModelStats("qwen", 10, 1, 0)] : [new RouterModelStats("qwen", 40, 4, 0)];
    }
}
