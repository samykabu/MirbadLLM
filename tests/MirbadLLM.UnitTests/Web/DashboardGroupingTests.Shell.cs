using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Layout;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// Option C's shell on a fleet of several nodes (redesign changes.md 0.6 and shell items 2 to 5): the top bar's counts
/// and readouts and the second bar read <see cref="FleetStatus"/>, so they agree with every page. These tests took
/// over the promises of the old status bar and rail (one Ready count, the attention list by the owner's rule, one
/// destination per kind of link); what moved elsewhere is said in each test.
/// </summary>
public sealed partial class DashboardGroupingTests
{
    private const LiveNeeds ShellNeeds = LiveNeeds.Models | LiveNeeds.Statuses;

    [Fact]
    public async Task TheCounts_FollowTheAttentionList_ThePendingNodeAndTheJobAreOnIt_AStartingModelIsNot()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("vision", ModelState.Failed));
        runtime.SetStatus(new("planner", ModelState.Starting));
        runtime.SetStatus(new("coder", ModelState.Ready));
        var cache = new FakeNodeStatusCache(Dgx(), Simple("lab", "Lab", NodeState.Degraded));
        var registry = new ListOnlyNodeRegistry(Record("dgx", "DGX Spark"), Record("lab", "Lab"), Record("new", "New box") with { Approved = false });
        var job = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
        await using var ctx = Context([Model("vision", "lab"), Model("planner", "dgx"), Model("coder", "dgx")], runtime, cache, registry);
        ctx.Services.AddScoped<LiveDataService>();
        ctx.Services.AddSingleton(new JobRecoveryWatch(_ => Task.FromResult<IReadOnlyList<ScenarioJob>>([JobNeedingRecovery(job, "coder", "dgx")]), _ => false));

        var top = ctx.Render<TopBarLive>(p => p.Add(x => x.Goal, "operate"));
        var sub = ctx.Render<SubNav>(p => p.Add(x => x.Address, "nodes"));

        // Serve counts the failed model; the model that is only Starting is running, not a problem.
        // (The saved jobs are read off the render thread, so the first numbers arrive a moment after the render.)
        top.WaitForAssertion(() => Assert.NotEmpty(top.FindAll("[data-testid=goal-count-serve]")));
        sub.WaitForAssertion(() => Assert.NotEmpty(sub.FindAll("[data-testid=subnav-count-nodes]")));
        var serve = top.Find("[data-testid=goal-count-serve]");
        Assert.Equal(("1", "c-count c-bad", "1 model failed"), (serve.TextContent, serve.ClassName, serve.GetAttribute("title")));

        // Operate counts the nodes that need the operator: the degraded one and the one that waits for approval.
        var operate = top.Find("[data-testid=goal-count-operate]");
        Assert.Equal(("2", "c-count c-warn", "2 nodes need you"), (operate.TextContent, operate.ClassName, operate.GetAttribute("title")));
        Assert.Equal("Operate, 2 nodes need you", top.Find("[data-testid=goal-operate]").GetAttribute("aria-label"));
        Assert.Equal("page", top.Find("[data-testid=goal-operate]").GetAttribute("aria-current"));
        var nodes = sub.Find("[data-testid=subnav-nodes]");
        Assert.Equal("2", nodes.QuerySelector(".c-count.c-warn")!.TextContent);
        Assert.Equal("Nodes, 2 nodes need you", nodes.GetAttribute("aria-label"));

        // The whole list is the Activity panel's now (it was the status bar's menu). The shell's reading carries it:
        // four items, each with the address of its own page (review XC-02: a model opens its Overview), most harmful first
        // (phase 9): the job, the failed model, the degraded node, the node waiting for approval.
        var status = await ShellStatus.ReadAsync(ctx.Services, await ctx.Services.GetRequiredService<LiveDataService>().GetAsync(ShellNeeds, Xunit.TestContext.Current.CancellationToken));
        Assert.Equal(4, status.Fleet.AttentionCount);
        Assert.Equal([$"jobs?job={job:N}", "models/vision/overview", "nodes/lab", "nodes/new"], status.Fleet.Attention.Select(a => a.Href));
        Assert.Equal(["vision Failed", "Lab Degraded", "New box Pending approval"], status.Fleet.Attention.Skip(1).Select(a => $"{a.Name} {a.Reason}"));
        Assert.StartsWith("Game build suite · ", status.Fleet.Attention[0].Name, StringComparison.Ordinal);
        Assert.Equal("Needs recovery", status.Fleet.Attention[0].Reason);

        // The pending node holds no models: the Nodes readout counts the two that do, and its title names the third.
        Assert.Equal("2 / 2", top.Find("[data-testid=status-nodes] b").TextContent);
        Assert.Equal("2 of 2 nodes online · 1 waits for approval", top.Find("[data-testid=status-nodes]").GetAttribute("title"));
    }

    [Fact]
    public async Task Ready_IsTheReadyState_InTheTopBar_NotAKpiReading()
    {
        // "stopped" still has a KPI reading and "quiet" is Ready with none: the old status bar read 1 / 3 for the wrong
        // model and the rail 2/3 (review D-16). There is one Ready count now.
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("quiet", ModelState.Ready));
        runtime.SetStatus(new("busy", ModelState.Ready));
        runtime.SetStatus(new("stopped", ModelState.Stopped));
        static ModelKpis Kpis(double rate) => new(new ModelMetrics(0, 0, 0, rate, 0), 0, null, null, null, null, null, null, 0, new Dictionary<string, double>(), 0);
        var history = new FakeMetricsHistory { LatestKpis = new Dictionary<string, ModelKpis> { ["stopped"] = Kpis(10) } };
        await using var ctx = Context([Model("quiet", "dgx"), Model("busy", "dgx"), Model("stopped", "dgx")], runtime, history: history);
        ctx.Services.AddScoped<LiveDataService>();

        var top = ctx.Render<TopBarLive>();

        Assert.Equal("2 / 3", top.Find("[data-testid=status-ready] b").TextContent);
        Assert.Equal("2 of 3 models Ready", top.Find("[data-testid=status-ready]").GetAttribute("title"));
        Assert.Empty(top.FindAll("[data-testid=status-generation]")); // a stopped model's last reading is not the fleet's generation
    }

    [Fact]
    public void ThePausedChip_OpensRestoreForARestore_AndTheJobForItsServingRestoration()
    {
        var job = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
        (MaintenanceState Window, string Href, string Words, bool Timed)[] cases =
        [
            // A restore window has no model: the chip built "models//benchmark" (review D-14, SH-11).
            (new MaintenanceState("recovery", MaintenanceJobKinds.Restore, "", Now, Now.AddMinutes(5)), "restore", "API paused", false),
            (new MaintenanceState("job-1", MaintenanceJobKinds.Benchmark, "qwen", Now, Now.AddMinutes(5)), "models/qwen/benchmark", "API paused", true),
            (new MaintenanceState("job-2", MaintenanceJobKinds.Tuning, "qwen", Now, Now.AddMinutes(5)), "models/qwen/tune", "API paused", true),
            (new MaintenanceState($"{ModelJobService.ScenarioRecoveryWindowPrefix}{job:N}", MaintenanceJobKinds.Benchmark, "serving restoration", Now,
                Now.AddMinutes(5), "dgx", ["qwen"]), $"jobs?job={job:N}", "dgx paused", false),
        ];

        foreach (var (window, href, words, timed) in cases)
        {
            using var ctx = Context([Model("qwen", "dgx")]);
            ctx.Services.AddSingleton<IMaintenanceMode>(new OneWindow(window));

            var chip = ctx.Render<TopBarLive>().Find("[data-testid=status-maintenance]");
            Assert.Equal("a", chip.LocalName);
            Assert.Equal(href, chip.GetAttribute("href"));
            // What is paused, then the time left ("API paused · 5 min"); no time for a window whose end is an estimate.
            Assert.Matches(timed ? $"^{words} · (5|4) min$" : $"^{words}$", chip.TextContent.Trim());
            Assert.Contains("c-badge--busy", chip.ClassList);

            // The banner's "View progress" goes to the same place (it has no such button for a restore).
            var view = ctx.Render<MaintenanceBanner>().FindAll("[data-testid=maintenance-view]");
            Assert.Equal(window.JobKind == MaintenanceJobKinds.Restore ? [] : [href], view.Select(a => a.GetAttribute("href")).ToArray());
        }
    }

    [Fact]
    public void SingleNode_TheTopBarShowsReadyAndNodes_FreeMemoryAndGpuUseAreOverviewsTiles()
    {
        using var ctx = Context([Model("a", "dgx"), Model("b", "dgx")], cache: new FakeNodeStatusCache(Dgx()));

        var top = ctx.Render<TopBarLive>();

        Assert.Equal("0 / 2", top.Find("[data-testid=status-ready] b").TextContent);
        Assert.Equal("1 / 1", top.Find("[data-testid=status-nodes] b").TextContent);
        Assert.Equal("1 of 1 node online", top.Find("[data-testid=status-nodes]").GetAttribute("title"));
        // One node's free memory and GPU use left the bar (they are the first tiles of Overview); so did the
        // attention number, which is the Activity button's.
        Assert.Empty(top.FindAll("[data-testid=status-free]"));
        Assert.Empty(top.FindAll("[data-testid=status-gpu]"));
        Assert.Empty(top.FindAll("[data-testid=status-attention]"));
        Assert.Equal(2, top.FindAll(".c-readouts > a.c-readout").Count);
    }

    [Fact]
    public void Generation_SumsOnlyReadyGenerationModels_AndIgnoresNonfiniteReadings()
    {
        var runtime = new FakeModelRuntime();
        foreach (string id in new[] { "chat", "embed", "unknown" })
        {
            runtime.SetStatus(new(id, ModelState.Ready));
        }
        static ModelKpis Kpis(double rate) => new(new ModelMetrics(0, 0, 0, rate, 0), 0, null, null, null, null, null, null, 0, new Dictionary<string, double>(), 0);
        var history = new FakeMetricsHistory
        {
            LatestKpis = new Dictionary<string, ModelKpis>
            {
                ["chat"] = Kpis(12.5), ["embed"] = Kpis(900), ["unknown"] = Kpis(double.NaN), ["stopped"] = Kpis(100),
            },
        };
        using var ctx = Context([Model("chat", "dgx"), Model("embed", "dgx", tags: ["embedding"]), Model("unknown", "dgx"), Model("stopped", "dgx")], runtime, history: history);

        // The fleet's generation was the rail's badge on Overview; it is the optional Gen readout of the top bar now.
        var gen = ctx.Render<TopBarLive>().Find("[data-testid=status-generation]");

        Assert.Equal(("Gen", "12.5 tok/s"), (gen.QuerySelector("span")!.TextContent, gen.QuerySelector("b")!.TextContent));
        Assert.Contains("c-opt", gen.ClassList); // the first thing the bar gives up
    }

    [Fact]
    public async Task TheCounts_AndTheAttentionList_Agree_AndRefreshTogether()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("failed", ModelState.Failed));
        runtime.SetStatus(new("starting", ModelState.Starting));
        runtime.SetStatus(new("stopping", ModelState.Stopping));
        runtime.SetStatus(new("stalled", ModelState.Ready));
        var history = new FakeMetricsHistory();
        var kpis = new ModelKpis(new ModelMetrics(2, 0, 0.1, 0, 0), 0, null, null, null, null, null, null, 0, new Dictionary<string, double>(), 0);
        history.ModelSamplesById["stalled"] = Enumerable.Range(0, 73)
            .Select(i => new ModelSample(DateTimeOffset.UtcNow.AddMinutes(-6).AddSeconds(i * 5), kpis)).ToList();
        var cache = new FakeNodeStatusCache(Dgx(draining: true), Pc(NodeState.Offline), Simple("lab", "Lab", NodeState.Degraded));
        await using var ctx = Context([Model("failed", "dgx"), Model("starting", "dgx"), Model("stopping", "dgx"), Model("stalled", "dgx")], runtime, cache, history: history);
        ctx.Services.AddScoped<LiveDataService>();
        var live = ctx.Services.GetRequiredService<LiveDataService>();
        var ct = Xunit.TestContext.Current.CancellationToken;

        var top = ctx.Render<TopBarLive>();
        var sub = ctx.Render<SubNav>(p => p.Add(x => x.Address, "models"));

        // Owner's rule (11 Dec 2026): the failed and the stalled model and the three node problems; a model that is only
        // Starting or Stopping is running, not an attention item.
        var status = await ShellStatus.ReadAsync(ctx.Services, await live.GetAsync(ShellNeeds, ct));
        Assert.Equal(5, status.Fleet.AttentionCount);
        Assert.Equal(["failed Failed", "stalled Stalled", "DGX Spark Draining", "Lab Degraded", "Office PC Offline"],
            status.Fleet.Attention.Select(a => $"{a.Name} {a.Reason}"));
        Assert.Equal(["models/failed/overview", "models/stalled/overview"], status.Fleet.AttentionOf(AttentionKind.Model).Select(a => a.Href));

        // Serve counts the failed model (the stalled one still serves; it is in Activity); Operate the three nodes.
        Assert.Equal("1", top.Find("[data-testid=goal-count-serve]").TextContent);
        Assert.Equal("1", sub.Find("[data-testid=subnav-count-models]").TextContent);
        Assert.Equal("3", top.Find("[data-testid=goal-count-operate]").TextContent);
        Assert.Equal("3 nodes need you", top.Find("[data-testid=goal-count-operate]").GetAttribute("title"));

        foreach (string id in new[] { "failed", "starting", "stopping", "stalled" })
        {
            runtime.SetStatus(new(id, ModelState.Stopped));
        }
        cache.Set(Dgx(), Pc());
        await live.RefreshAsync(ct);

        // Nothing needs the operator: no count is drawn anywhere, and the links are named by their goal alone.
        top.WaitForAssertion(() => Assert.Empty(top.FindAll(".c-count")));
        sub.WaitForAssertion(() => Assert.Empty(sub.FindAll(".c-count")));
        Assert.Equal("Operate", top.Find("[data-testid=goal-operate]").GetAttribute("aria-label"));
        Assert.Equal(0, (await ShellStatus.ReadAsync(ctx.Services, await live.GetAsync(ShellNeeds, ct))).Fleet.AttentionCount);
    }

    [Fact]
    public async Task OnANodesPage_TheReadoutsUseRealStates_AndTheSecondBarNamesTheNode()
    {
        var (ctx, _, _) = TwoNodes(Pc(NodeState.Offline));
        await using (ctx)
        {
            ctx.Services.AddScoped<LiveDataService>();

            var top = ctx.Render<TopBarLive>(p => p.Add(x => x.Goal, "operate"));
            var sub = ctx.Render<SubNav>(p => p.Add(x => x.Address, "nodes/dgx"));

            // Ready of all models; the nodes that serve of the nodes that hold models (the revoked and the pending one do not).
            Assert.Equal("3 / 5", top.Find("[data-testid=status-ready] b").TextContent);
            Assert.Equal("1 / 2", top.Find("[data-testid=status-nodes] b").TextContent);
            Assert.Equal("1 of 2 nodes online · 1 waits for approval", top.Find("[data-testid=status-nodes]").GetAttribute("title"));

            // The rail's node list went with the rail. The page's node is named at the right end of the second bar,
            // Nodes is the current page, and its count is the offline node and the one that waits for approval.
            Assert.Equal("subnav-nodes", sub.Find("a[aria-current=page]").GetAttribute("data-testid"));
            Assert.Equal("Operate / Nodes / DGX Spark", Words(sub.Find(".c-here").TextContent));
            Assert.Equal("DGX Spark", sub.Find(".c-here b").TextContent);
            Assert.Equal("2", sub.Find("[data-testid=subnav-count-nodes]").TextContent);

            // A node that waits for approval has a page too, and its name.
            sub.Render(p => p.Add(x => x.Address, "nodes/new"));
            Assert.Equal("Operate / Nodes / New box", Words(sub.Find(".c-here").TextContent));
        }
    }

    [Fact]
    public void SeveralNodes_ShowTheNodeCount_AndAProblemNodeIsInTheOperateCount_NotAChip()
    {
        var cache = new FakeNodeStatusCache(
            Dgx(),
            Pc(NodeState.Offline),
            Simple("lab", "Lab", NodeState.Degraded),
            Simple("new", "New", NodeState.PendingApproval));
        using var ctx = Context([Model("a", "dgx"), Model("b", "pc")], cache: cache);

        var top = ctx.Render<TopBarLive>();

        Assert.Equal("0 / 2", top.Find("[data-testid=status-ready] b").TextContent);
        Assert.Equal("2 / 3", top.Find("[data-testid=status-nodes] b").TextContent);
        // One node offline, one degraded and one waiting for approval: three nodes need the operator. The pending node
        // holds no models, so it is not one of the three nodes of the Nodes readout.
        var operate = top.Find("[data-testid=goal-count-operate]");
        Assert.Equal(("3", "3 nodes need you"), (operate.TextContent, operate.GetAttribute("title")));
        Assert.Contains("c-warn", operate.ClassList);

        // The old status bar had a chip for nodes that are down and one for degraded nodes. They folded into the
        // count above and into Activity (redesign coverage rows 5 and 6); the bar has no node chip.
        Assert.Empty(top.FindAll("[data-testid=status-nodes-down]"));
        Assert.Empty(top.FindAll("[data-testid=status-nodes-degraded]"));
        Assert.Empty(top.FindAll(".c-chips a[href^=nodes]"));
        Assert.Empty(top.FindAll("[data-testid=status-free]")); // one node's free memory would mislead
        Assert.Empty(top.FindAll("[data-testid=status-gpu]"));
    }

    [Fact]
    public void AnIncompatibleNode_CountsAsNotServing_AndAHealthyFleetHasNoCount()
    {
        var cache = new FakeNodeStatusCache(Dgx(), Pc(NodeState.Incompatible), Simple("lab", "Lab", NodeState.Offline));
        using var ctx = Context([Model("a", "dgx")], cache: cache);

        var top = ctx.Render<TopBarLive>();
        Assert.Equal("1 / 3", top.Find("[data-testid=status-nodes] b").TextContent);
        Assert.Equal("2 nodes need you", top.Find("[data-testid=goal-count-operate]").GetAttribute("title"));

        using var healthy = Context([Model("a", "dgx")], cache: new FakeNodeStatusCache(Dgx(), Pc()));
        var ok = healthy.Render<TopBarLive>();
        Assert.Equal("2 / 2", ok.Find("[data-testid=status-nodes] b").TextContent);
        Assert.Empty(ok.FindAll("[data-testid=goal-count-operate]"));
        Assert.Equal("Operate", ok.Find("[data-testid=goal-operate]").GetAttribute("aria-label"));
    }
}
