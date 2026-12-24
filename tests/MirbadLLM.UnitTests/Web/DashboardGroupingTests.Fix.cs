using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Core;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Layout;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The phase 9 review fixes (package fix, phase9/fix.md): the stale "Updated" stamp, the node words and reasons where
/// the page has no Needs you, the Now group read from the latest reading only, For a new model on a discrete node, models
/// with no reported state, the last-known figures of an offline node, and the focus after a confirmed start.
/// </summary>
public sealed partial class DashboardGroupingTests
{
    /// <summary>A clock the test moves, so two readings carry different times.</summary>
    private sealed class StepClock(DateTimeOffset start) : TimeProvider
    {
        public DateTimeOffset At { get; set; } = start;

        public override DateTimeOffset GetUtcNow() => At;
    }

    /// <summary>A history that keeps samples at given times and answers a window with the ones inside it.</summary>
    private sealed class WindowedHistory : IMetricsHistory
    {
        public List<HostSample> Host { get; } = [];

        public Dictionary<string, List<ModelSample>> Models { get; } = new(StringComparer.Ordinal);

        public IReadOnlyList<HostSample> GetHost(TimeSpan window) => [.. Host.Where(h => h.At >= Now - window)];

        public IReadOnlyList<HostSample> GetHost(string nodeId, TimeSpan window) => GetHost(window);

        public IReadOnlyList<ModelSample> GetModel(string modelId, TimeSpan window) =>
            Models.TryGetValue(modelId, out var samples) ? [.. samples.Where(s => s.At >= Now - window)] : [];

        public IReadOnlyDictionary<string, ModelKpis> Latest() =>
            Models.ToDictionary(kv => kv.Key, kv => kv.Value[^1].Kpis, StringComparer.Ordinal);
    }

    // ---------- item 3: Updated keeps the time of the last whole reading ----------

    [Fact]
    public async Task TheSecondBarsUpdated_KeepsTheLastWholeReading_WhileAReadingFails()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("qwen", ModelState.Ready));
        var probe = new FlakyProbe(new MemorySnapshot(128, 60));
        var clock = new StepClock(new DateTimeOffset(2026, 12, 24, 10, 0, 0, TimeSpan.Zero));
        await using var ctx = Context([Model("qwen", null, budget: 36)], runtime, history: new NodeMetricsHistory());
        ctx.Services.AddSingleton<IMemoryProbe>(probe);
        ctx.Services.AddScoped(sp => new LiveDataService(sp, clock));
        var page = ctx.Render<Dashboard>();
        var bar = ctx.Render<SubNav>(p => p.Add(x => x.Address, ""));
        string Stamp() => bar.Find("[data-testid=subnav-updated]").GetAttribute("data-live-at")!;
        Assert.Equal("2026-12-24T10:00:00Z", Stamp());

        // A reading that fails: the page keeps the last one and says so; the stamp keeps its time, so it ages and turns
        // stale on the viewer's clock (common change 33), instead of "Updated 0s ago" over figures from before.
        probe.Fail = true;
        clock.At = clock.At.AddSeconds(10);
        await ctx.Services.GetRequiredService<LiveDataService>().RefreshAsync(Xunit.TestContext.Current.CancellationToken);
        page.WaitForElement("[data-testid=dashboard-error]");
        Assert.Equal("2026-12-24T10:00:00Z", Stamp());

        // A whole reading again: the stamp follows it.
        probe.Fail = false;
        clock.At = clock.At.AddSeconds(10);
        await ctx.Services.GetRequiredService<LiveDataService>().RefreshAsync(Xunit.TestContext.Current.CancellationToken);
        bar.WaitForAssertion(() => Assert.Equal("2026-12-24T10:00:20Z", Stamp()));
    }

    // ---------- item 5: an offline node that still has figures ----------

    [Fact]
    public void AnOfflineNode_WithLastKnownFigures_KeepsItsRow_AndSaysWhenItWasLastSeen()
    {
        var (ctx, _, _) = TwoNodes(Pc(NodeState.Offline, ["No contact for 15 s (3 missed heartbeats)."], Now.AddSeconds(-75)));
        using (ctx)
        {
            var cut = ctx.Render<Dashboard>();

            // Its memory reading is the last one the master holds: a full row, which says the figures are not live.
            var pc = cut.Find("[data-testid=node-group-pc]");
            Assert.Equal("true", pc.GetAttribute("data-stale"));
            Assert.Null(pc.GetAttribute("data-short"));
            string seen = cut.Find("[data-testid=node-group-seen-pc]").TextContent;
            Assert.StartsWith("Last seen 1m ", seen, StringComparison.Ordinal);
            Assert.EndsWith(" ago · figures are the last known, not live", seen, StringComparison.Ordinal);
            Assert.NotEmpty(cut.FindAll("[data-testid^=node-pc-memory-gpu-]"));
            // Its cause is told once, in Needs you.
            Assert.Empty(cut.FindAll("[data-testid=node-group-reasons-pc]"));
            Assert.StartsWith("No contact for 15 s", cut.Find("[data-testid=needs-you-cause-node-pc]").TextContent, StringComparison.Ordinal);
        }
    }

    // ---------- item 6: the first run has no Needs you, so the node rows tell the causes ----------

    [Fact]
    public void TheFirstRun_HasNoNeedsYou_SoTheNodeRowsTellWhyANodeCannotServe()
    {
        var (ctx, _, _) = TwoNodes(Pc(NodeState.Offline, ["No contact for 15 s (3 missed heartbeats)."], Now.AddSeconds(-75)) with { Memory = null }, models: []);
        using (ctx)
        {
            var cut = ctx.Render<Dashboard>();

            Assert.NotNull(cut.Find("[data-testid=overview-first-run]"));
            Assert.Empty(cut.FindAll("[data-testid=needs-you]"));
            // The one-line row (no reading) carries its cause.
            Assert.Equal("true", cut.Find("[data-testid=node-group-pc]").GetAttribute("data-short"));
            Assert.StartsWith("No contact for 15 s", cut.Find("[data-testid=node-group-reasons-pc]").TextContent, StringComparison.Ordinal);
        }

        // A full row of a degraded node too.
        var (ctx2, _, _) = TwoNodes(Pc(NodeState.Degraded, ["Docker is unreachable."]), models: []);
        using (ctx2)
        {
            var cut = ctx2.Render<Dashboard>();
            Assert.Null(cut.Find("[data-testid=node-group-pc]").GetAttribute("data-short"));
            Assert.Equal("Docker is unreachable.", cut.Find("[data-testid=node-group-reasons-pc]").TextContent);
        }
    }

    // ---------- item 7: the Now group reads the latest reading only ----------

    [Fact]
    public void TheNowGroup_ReadsTheLatestReading_SoNoWindowSwapsItsTiles()
    {
        // Traffic ten minutes ago, none at the latest reading: the Now group says "No requests" in every window, and only
        // the window's group changes with 5, 15 and 60 min.
        var history = new WindowedHistory();
        history.Host.Add(new HostSample(Now.AddMinutes(-10), new MemorySnapshot(119.7, 80), null));
        history.Host.Add(new HostSample(Now, new MemorySnapshot(119.7, 80), null));
        history.Models["qwen"] = [new ModelSample(Now.AddMinutes(-10), Gen(50)), new ModelSample(Now, Gen(0) with { RequestsPerMinute = 0 })];
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("qwen", ModelState.Ready));
        using var ctx = Context([Model("qwen", "dgx")], runtime, new FakeNodeStatusCache(Dgx()), new ListOnlyNodeRegistry(Record("dgx", "DGX Spark")), history);

        var cut = ctx.Render<Dashboard>();

        foreach (int minutes in new[] { 15, 5, 60 })
        {
            cut.Find($"[data-testid=window-{minutes}]").Click();
            Assert.NotNull(cut.Find("[data-testid=figures-now] [data-testid=kpi-traffic]"));
            Assert.Empty(cut.FindAll("[data-testid=kpi-gen], [data-testid=kpi-req]"));
            Assert.Contains("served nothing at the latest reading", cut.Find("[data-testid=kpi-traffic-detail]").TextContent, StringComparison.Ordinal);
        }
    }

    // ---------- item 8: For a new model never offers a discrete node's host RAM ----------

    [Fact]
    public void ForANewModel_LeavesOutADiscreteNodeWithNoGpuReported()
    {
        NodeGroupView discrete = new()
        {
            Id = "pc", Name = "pc", State = NodeState.Online, MemoryModel = MemoryModel.Discrete, TotalGiB = 64, AvailableGiB = 60, ReserveGiB = 4,
        };
        NodeGroupView unified = new()
        {
            Id = "dgx", Name = "dgx", State = NodeState.Online, MemoryModel = MemoryModel.Unified, TotalGiB = 128, AvailableGiB = 20, ReserveGiB = 8,
        };

        // Host RAM is where no model of a discrete node lives: 60 − 4 would be a place that does not exist.
        Assert.Null(Dashboard.LargestForNewModel([discrete]));
        Assert.Equal((12.0, "dgx"), Dashboard.LargestForNewModel([discrete, unified]));
        // With a GPU reported, the GPU is the place.
        var withGpu = discrete with { Gpus = [new GpuHeadroom(0, "gpu-0", null, 24, 19.5, 4, 8)] };
        Assert.Equal((11.5, "pc GPU 0"), Dashboard.LargestForNewModel([withGpu]));
    }

    // ---------- item 9: a single-box install has no node to name ----------

    [Fact]
    public void ASingleBoxInstall_TheVerdictNamesNoNode()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("qwen", ModelState.Ready));
        runtime.SetStatus(new("broken", ModelState.Failed, Error: "CUDA out of memory"));
        using var ctx = Context([Model("qwen", null), Model("broken", null)], runtime, history: new NodeMetricsHistory()); // no node services

        var cut = ctx.Render<Dashboard>();

        Assert.Equal("warn", cut.Find("[data-testid=overview-verdict]").GetAttribute("data-level"));
        Assert.Equal("1 Ready · 1 failed", Words(cut.Find("[data-testid=overview-verdict-counts]").TextContent));
        Assert.Empty(cut.FindAll("[data-testid=overview-verdict-nodes]"));
        Assert.DoesNotContain("no node yet", cut.Find("[data-testid=overview-verdict]").TextContent, StringComparison.Ordinal);
    }

    // ---------- item 10: a model with no reported state ----------

    [Fact]
    public void AModelWithNoReportedState_IsShownWithItsWords_AndTheCountsAgree()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("qwen", ModelState.Ready));
        runtime.SetStatus(new("asleep", ModelState.Stopped));
        // "ghost" is registered, but the runtime lists no state for it.
        using var ctx = Context([Model("qwen", "dgx"), Model("asleep", "dgx"), Model("ghost", "dgx")], runtime,
            new FakeNodeStatusCache(Dgx()), new ListOnlyNodeRegistry(Record("dgx", "DGX Spark")), new NodeMetricsHistory());
        ctx.Services.AddSingleton<IMaintenanceMode>(new OneWindow(new MaintenanceState("job-1", "benchmark", "qwen", Now, Now.AddMinutes(5))));

        var cut = ctx.Render<Dashboard>();

        // The verdict counts it apart; the Models card shows it apart, outside the closed section, with its words and Start.
        Assert.Contains("1 not reported · 1 stopped", Words(cut.Find("[data-testid=overview-verdict-counts]").TextContent), StringComparison.Ordinal);
        Assert.Equal("1 stopped · 0 start on request", cut.Find("[data-testid=model-table-stopped-count]").TextContent);
        Assert.Equal(["model-off-asleep"], cut.FindAll("[data-testid=model-table-stopped] tr").Select(r => r.GetAttribute("data-testid")));
        Assert.Null(cut.Find("[data-testid=model-off-ghost]").Closest("[data-testid=model-table-stopped]"));
        Assert.StartsWith("no state reported", cut.Find("[data-testid=model-off-why-ghost]").TextContent, StringComparison.Ordinal);
        Assert.NotNull(cut.Find("[data-testid=start-ghost]"));
    }

    // ---------- item 13: after a confirmed start the focus follows the row ----------

    [Fact]
    public void AfterAConfirmedStart_TheFocusGoesToTheRowWhereItIsNow()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("idle", ModelState.Stopped));
        using var ctx = Toasting(Context([Model("idle", null, budget: 36)], runtime, history: new NodeMetricsHistory()));
        var cut = ctx.Render<Dashboard>();
        Assert.NotNull(cut.Find("[data-testid=model-table-stopped] [data-testid=start-idle]"));

        cut.Find("[data-testid=start-idle]").Click();
        cut.Find("[data-testid=start-dialog-confirm]").Click();

        cut.WaitForAssertion(() => Assert.Equal("false", cut.Find("[data-testid=start-dialog]").GetAttribute("data-open")));
        // The row left the closed section (the Start button that had the focus is gone); its action cell, which now has
        // Logs, takes the focus once the dialog is closed.
        Assert.Null(cut.Find("[data-testid=model-off-idle]").Closest("[data-testid=model-table-stopped]"));
        var cell = cut.Find("[data-testid=model-off-act-idle]");
        Assert.Equal("-1", cell.GetAttribute("tabindex"));
        cut.WaitForAssertion(() =>
        {
            var focus = ctx.JSInterop.Invocations.Where(i => i.Identifier.EndsWith("focus", StringComparison.Ordinal)).ToList();
            var target = Assert.IsType<ElementReference>(Assert.Single(focus).Arguments[0]);
            // bUnit's markup leaves reference ids blank, so the test reads the table's own reference for that cell.
            var refs = (Dictionary<string, ElementReference>)typeof(MirbadLLM.Web.Components.Widgets.ModelTable)
                .GetField("_offActions", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .GetValue(cut.FindComponent<MirbadLLM.Web.Components.Widgets.ModelTable>().Instance)!;
            Assert.Equal(refs["idle"].Id, target.Id);
        });
    }
}
