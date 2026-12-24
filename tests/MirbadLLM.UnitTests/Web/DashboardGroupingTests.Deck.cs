using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.UnitTests.Downloads.Fakes;
using MirbadLLM.UnitTests.Web.Fakes;
using FakeApiKeyStore = MirbadLLM.UnitTests.Router.Fakes.FakeApiKeyStore;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Pages;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The Overview as one "Command Deck" (Overview and Monitoring merged): node scope, the node panels' extra facts, the fleet
/// counters, the service levels and the old /monitoring links.
/// </summary>
public sealed partial class DashboardGroupingTests
{
    private static ModelKpis Gen(double tokensPerSecond) =>
        new(new ModelMetrics(0, 0, 0.2, tokensPerSecond, 0), 6, null, null, null, null, null, null, 0, new Dictionary<string, double>(), 0);

    [Fact]
    public void Deck_ScopingToANode_NarrowsTheKpis_TheSignal_AndTheLeaderboard()
    {
        var history = new NodeMetricsHistory();
        history.Hosts["dgx"] = [new HostSample(Now, new MemorySnapshot(119.7, 80), new GpuSnapshot(20, null, null, null))];
        history.Hosts["pc"] = [new HostSample(Now, new MemorySnapshot(64, 40), null) { Gpus = [new HostGpuSample(0, "GPU-a", 60, 10, 16), new HostGpuSample(1, "GPU-b", 90, 1, 16)] }];
        history.Kpis["qwen"] = Gen(10);
        history.Kpis["small"] = Gen(20);
        history.Kpis["coder"] = Gen(30);
        var (ctx, _, _) = TwoNodes(history: history);
        using (ctx)
        {
            var nav = ctx.Services.GetRequiredService<NavigationManager>();
            var cut = ctx.Render<Dashboard>();

            Assert.Equal("60", cut.Find("[data-testid=kpi-gen-value]").TextContent);
            Assert.Equal("Figures now, the fleet", cut.Find("[data-testid=figures-now]").GetAttribute("aria-label"));
            Assert.Equal("Figures, last 15 min, the fleet", cut.Find("[data-testid=figures-window]").GetAttribute("aria-label"));
            // One heat row per node, per GPU on the discrete PC.
            var heat = cut.FindAll("[data-testid=signal-table] tbody th").Select(th => th.TextContent).ToList();
            Assert.Contains("DGX Spark, GPU %", heat);
            Assert.Contains("Office PC · GPU 1, GPU %", heat);
            Assert.Equal(3, cut.FindAll("tr[data-testid^=model-row-]").Count);
            Assert.Empty(cut.FindAll("[data-testid=host-history]")); // every node: no single node's history
            // Ready is counted once, in the verdict (phase 9, V3), and the verdict is always the fleet's.
            Assert.StartsWith("3 Ready", cut.Find("[data-testid=overview-verdict-counts]").TextContent.Trim(), StringComparison.Ordinal);
            Assert.Equal("3 / 3", cut.Find("[data-testid=slo-availability-value]").TextContent);

            OverviewScope.To(cut, "pc");
            cut.WaitForAssertion(() => Assert.Equal("Office PC", OverviewScope.Showing(cut)));

            Assert.Equal("50", cut.Find("[data-testid=kpi-gen-value]").TextContent);
            Assert.Equal("Figures now, Office PC", cut.Find("[data-testid=figures-now]").GetAttribute("aria-label"));
            Assert.Equal("90", cut.Find("[data-testid=kpi-gpu-value]").TextContent);
            Assert.StartsWith("on Office PC GPU 1, after reserve · 21 GiB free of 32", cut.Find("[data-testid=kpi-memory-detail]").TextContent, StringComparison.Ordinal);
            // Every count follows the scope (review FL-20) but the verdict's: the Models card's note, the service level,
            // Needs you; the verdict keeps the fleet's count and says "whole fleet".
            Assert.StartsWith("whole fleet 3 Ready", Words(cut.Find("[data-testid=overview-verdict-counts]").TextContent), StringComparison.Ordinal);
            Assert.Equal("2 · Office PC", cut.Find("[data-testid=model-table] .c-note").TextContent);
            Assert.Equal("2 / 2", cut.Find("[data-testid=slo-availability-value]").TextContent);
            Assert.Equal("0 on Office PC · 1 across the fleet", cut.Find("[data-testid=needs-you] .c-note").TextContent.Trim());
            string legend = cut.Find("[data-testid=signal-legend]").TextContent;
            Assert.Contains("coder", legend, StringComparison.Ordinal);
            Assert.DoesNotContain("qwen", legend, StringComparison.Ordinal);
            Assert.Equal(["model-row-coder", "model-row-small"], cut.FindAll("tr[data-testid^=model-row-]").Select(r => r.GetAttribute("data-testid")));
            Assert.Equal(["node-group-pc"], GroupIds(cut));
            // The scoped node's history is open in the Nodes card, under its row, with its Ready models.
            var nodeHistory = cut.Find("[data-testid=node-groups] [data-testid=host-history]");
            Assert.Equal(["models/small/overview", "models/coder/overview"], nodeHistory.QuerySelectorAll("[data-testid=host-ready-here] a").Select(a => a.GetAttribute("href")));
            Assert.NotNull(nodeHistory.QuerySelector("[data-testid=host-tiles-discrete]"));
            Assert.Contains("node=pc", nav.Uri, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Deck_NodePanels_ShowPeakMemory_ModelDisk_AndDownloads()
    {
        var history = new NodeMetricsHistory();
        history.Hosts["dgx"] =
        [
            new HostSample(Now.AddSeconds(-10), new MemorySnapshot(119.7, 80), new GpuSnapshot(20, 61, 52, null)),
            new HostSample(Now, new MemorySnapshot(119.7, 90), new GpuSnapshot(25, 64, 54, null)),
        ];
        var dgx = Dgx() with { Capabilities = Dgx().Capabilities! with { ModelRoots = [new ModelRootInfo("models", 1_288_490_188_800, 2_000_000_000_000, 7)] } };
        var runtime = new FakeModelRuntime();
        var cache = new FakeNodeStatusCache(dgx, Pc());
        using var ctx = Context([Model("qwen", "dgx")], runtime, cache, new ListOnlyNodeRegistry(Record("dgx", "DGX Spark"), Record("pc", "Office PC")), history);
        var downloads = new FakeHuggingFaceDownloader();
        downloads.Seed(new DownloadStatus("Qwen3-Coder", "org/Qwen3-Coder", null, DownloadState.Downloading, 50, 100, 2 * 1_048_576, null));
        ctx.Services.AddSingleton<IHuggingFaceDownloader>(downloads);

        var cut = ctx.Render<Dashboard>();

        // The units are in the column heads: GiB used, GiB free, temp · power.
        Assert.Equal("39.7", cut.Find("[data-testid=node-peak-dgx]").TextContent.Trim()); // 119.7 − 80, the window's peak
        var disk = cut.Find("[data-testid=node-disk-dgx]");
        Assert.StartsWith("1,200", disk.TextContent.Trim(), StringComparison.Ordinal);
        Assert.Equal("of 1,863 · 7 folders", disk.QuerySelector(".c-sub")!.TextContent);
        Assert.Contains("25 %", cut.Find("[data-testid=node-facts-dgx]").TextContent, StringComparison.Ordinal);
        Assert.Contains("54 °C · 64 W", cut.Find("[data-testid=node-facts-dgx]").TextContent, StringComparison.Ordinal);
        var download = cut.Find("[data-testid=node-downloads-dgx]");
        Assert.Contains("Downloading org/Qwen3-Coder · 50% · 2.0 MiB/s", download.TextContent, StringComparison.Ordinal);
        Assert.Equal("nodes/dgx", download.GetAttribute("href"));
        // The PC reports no disk and its downloads cannot be read here: a dash, and the words for it.
        Assert.Equal("—not reported", cut.Find("[data-testid=node-disk-pc]").TextContent.Trim());
        Assert.Equal("downloads not read", cut.Find("[data-testid=node-downloads-pc]").TextContent);
        Assert.Equal("—no samples", cut.Find("[data-testid=node-peak-pc]").TextContent.Trim());
    }

    [Fact]
    public void Deck_ShowsTheFleetCounters_AndServiceLevels_WithoutAnyGameLayer()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("qwen", ModelState.Ready, HostPort: 8101));
        runtime.SetStatus(new ModelStatus("broken", ModelState.Failed, Error: "boom"));
        var history = new NodeMetricsHistory();
        history.Kpis["qwen"] = Gen(10);
        using var ctx = Context([Model("qwen", "dgx"), Model("broken", "dgx")], runtime, new FakeNodeStatusCache(Dgx()), history: history);
        var store = new FleetStatsStore(Options.Create(new MirbadLLMOptions { DataPath = "" }));
        store.AddRequests(150);
        store.AddTokens(50_000, DateTimeOffset.UtcNow);
        ctx.Services.AddSingleton(store);
        ctx.Services.AddSingleton<IApiKeyStore>(new FakeApiKeyStore());

        var cut = ctx.Render<Dashboard>();

        // "Fleet today" is Fleet totals: only Tokens is of today.
        var totals = cut.Find("[data-testid=fleet-stats]");
        Assert.Equal("Fleet totals", totals.QuerySelector("h2")!.TextContent);
        Assert.Equal("150", cut.Find("[data-testid=fleet-requests-value]").TextContent);
        Assert.Equal("req", cut.Find("[data-testid=fleet-requests-unit]").TextContent);
        Assert.StartsWith("since ", cut.Find("[data-testid=fleet-requests-detail]").TextContent, StringComparison.Ordinal);
        Assert.Equal("50", cut.Find("[data-testid=fleet-tokens-today-value]").TextContent);
        Assert.Equal("k", cut.Find("[data-testid=fleet-tokens-today-unit]").TextContent);
        Assert.Equal("today", cut.Find("[data-testid=fleet-tokens-today-detail]").TextContent);
        Assert.Equal("no crash yet", cut.Find("[data-testid=fleet-crash-free-detail]").TextContent);
        // The router's failed share since the master started is here; the error budget shows once, in Service level.
        Assert.Equal("none routed", cut.Find("[data-testid=fleet-failed-detail]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=fleet-error-budget]"));
        Assert.Contains("Error budget", cut.Find("[data-testid=slo-errors]").TextContent, StringComparison.Ordinal);
        // 1 of 2 models that should run is Ready: the bar is half full, says what it divides by, and where it stands in a word.
        Assert.Equal("1 / 2", cut.Find("[data-testid=slo-availability-value]").TextContent);
        Assert.Contains("Ready of not Stopped", cut.Find("[data-testid=slo-availability]").TextContent, StringComparison.Ordinal);
        Assert.Equal("watch", cut.Find("[data-testid=slo-availability-word]").TextContent);
        Assert.Equal("width:50%", cut.Find("[data-testid=slo-availability-bar] i").GetAttribute("style"));
        Assert.Equal("Availability: 1 / 2, watch", cut.Find("[data-testid=slo-availability-bar]").GetAttribute("aria-label"));
        // The streak chips are figures that already exist: Ready is in the verdict, crash-free is in Fleet totals.
        Assert.DoesNotContain("Ready · 1/2", cut.Find("[data-testid=service-level]").TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("Crash-free", cut.Find("[data-testid=service-level]").TextContent, StringComparison.Ordinal);
        Assert.Equal("1 Ready · 1 failed", string.Join(" · ", Words(cut.Find("[data-testid=overview-verdict-counts]").TextContent).Split(" · ").Take(2)));
        // No health ring, level, XP or quests anywhere on the page.
        Assert.Empty(cut.FindAll("[data-testid=health-ring], [data-testid=fleet-level], [data-testid=attention], [data-testid=next-level]"));
        Assert.Empty(cut.FindAll("[data-testid^=model-level-], [data-testid^=quest-]"));
        Assert.DoesNotContain("XP", cut.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("Quest", cut.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("Lv ", cut.Markup, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("http://localhost/monitoring", "/")]
    [InlineData("http://localhost/monitoring?node=pc", "/?node=pc")]
    [InlineData("http://localhost/monitoring?model=qwen&node=pc&x=1", "/?node=pc&model=qwen")]
    public void Monitoring_RedirectsToTheOverview_KeepingNodeAndModel(string from, string to) =>
        Assert.Equal(to, Monitoring.Target(from));
}
