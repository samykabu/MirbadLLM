using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;
using FakeApiKeyStore = MirbadLLM.UnitTests.Router.Fakes.FakeApiKeyStore;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The Overview of redesign option C (changes.md section 1, items 18 to 32): what each request figure counts, the one
/// Scope control every card follows, the Needs you card, the open "Not running" group with its actions, the start that
/// shows the fit check first, the notices of the page (a failed reading that keeps the last one, no monitoring, model
/// added) and its first-run and loading states. The tests the older files hold for the same page check the rest.
/// </summary>
public sealed partial class DashboardGroupingTests
{
    /// <summary>A probe that answers until <see cref="Fail"/> is set; then it throws, as an unreachable host would.</summary>
    private sealed class FlakyProbe(MemorySnapshot snapshot) : IMemoryProbe
    {
        public bool Fail { get; set; }

        public Task<MemorySnapshot> GetAsync(CancellationToken ct = default) =>
            Fail ? throw new TimeoutException("connect ETIMEDOUT 10.0.0.7:9443") : Task.FromResult(snapshot);
    }

    /// <summary>A runtime whose start waits until <see cref="Release"/> is completed (a start queued behind another one).</summary>
    private sealed class GatedRuntime(FakeModelRuntime inner) : IModelRuntime
    {
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<IReadOnlyList<ModelStatus>> ListStatusAsync(CancellationToken ct = default) => inner.ListStatusAsync(ct);

        public Task<ModelStatus> GetStatusAsync(string id, CancellationToken ct = default) => inner.GetStatusAsync(id, ct);

        public async Task<ModelStatus> StartAsync(string id, bool force = false, CancellationToken ct = default)
        {
            await Release.Task;
            return await inner.StartAsync(id, force, ct);
        }

        public Task StopAsync(string id, CancellationToken ct = default) => inner.StopAsync(id, ct);

        public IAsyncEnumerable<string> StreamLogsAsync(string id, int tail = 200, bool follow = true, CancellationToken ct = default) =>
            inner.StreamLogsAsync(id, tail, follow, ct);
    }

    /// <summary>Registers the toasts, so a test can read what the page said (bUnit freezes the services at the first render).</summary>
    private static BunitContext Toasting(BunitContext ctx)
    {
        ctx.Services.AddScoped<Toasts>();
        return ctx;
    }

    private static string[] ToastTexts(BunitContext ctx) =>
        [.. ctx.Services.GetRequiredService<Toasts>().Entries.Select(e => e.Outcome.Text)];

    // ---------- 18, 19: what each request figure counts ----------

    [Fact]
    public void RequestFigures_SayWhatTheyCount_AndTheRoutersShareSinceTheStartIsInFleetTotals()
    {
        var history = new NodeMetricsHistory();
        history.Kpis["qwen"] = Gen(10);
        var (ctx, _, _) = TwoNodes(history: history);
        using (ctx)
        {
            // Since the master started: 10 of 200 failed. In the selected window: 4 of 40.
            ctx.Services.AddSingleton<IRouterStats>(new FakeRouterStats([new RouterModelStats("qwen", 200, 10, 1)], [new RouterModelStats("qwen", 40, 4, 1)]));

            var cut = ctx.Render<Dashboard>();

            // The tile is the window's share: it sits in the "Last 15 min" group, and says its target.
            Assert.Equal("Failed requests", cut.Find("[data-testid=kpi-errors] .c-k").TextContent);
            Assert.NotNull(cut.Find("[data-testid=figures-window] [data-testid=kpi-errors]"));
            Assert.Equal("10", cut.Find("[data-testid=kpi-errors-value]").TextContent);
            Assert.Equal("4 of 40 · target under 2 %", cut.Find("[data-testid=kpi-errors-detail]").TextContent);
            // The router's share since the master started moved to Fleet totals, which never follow the scope.
            Assert.Equal("5", cut.Find("[data-testid=fleet-failed-value]").TextContent);
            Assert.Equal("of 200", cut.Find("[data-testid=fleet-failed-detail]").TextContent);
            Assert.Equal("whole fleet · never scoped", cut.Find("[data-testid=fleet-stats] .c-note").TextContent);
            // The leaderboard's Requests column says "since start".
            Assert.Contains("Requests since start", Words(cut.Find("[data-testid=model-table] thead").TextContent), StringComparison.Ordinal);
            Assert.Contains("5.0 % failed", cut.Find("[data-testid=model-req-qwen]").TextContent, StringComparison.Ordinal);

            // Scoped to the node without that model: the tiles follow, Fleet totals do not.
            OverviewScope.To(cut, "pc");
            cut.WaitForAssertion(() => Assert.Equal("Office PC", OverviewScope.Showing(cut)));
            Assert.Equal("5", cut.Find("[data-testid=fleet-failed-value]").TextContent);
            Assert.Equal("of 200", cut.Find("[data-testid=fleet-failed-detail]").TextContent);
            Assert.Empty(cut.FindAll("[data-testid=model-row-qwen]"));
        }
    }

    // ---------- 21: one scope, and everything follows it ----------

    [Fact]
    public void ScopedToTheNodeThatWaitsForApproval_EveryCardSaysWhatThatMeans()
    {
        var (ctx, _, _) = TwoNodes(history: new NodeMetricsHistory());
        using (ctx)
        {
            var nav = ctx.Services.GetRequiredService<NavigationManager>();
            var cut = ctx.Render<Dashboard>();

            OverviewScope.To(cut, "new");

            Assert.Contains("node=new", nav.Uri, StringComparison.Ordinal);
            cut.WaitForAssertion(() => Assert.Equal("New box", OverviewScope.Showing(cut)));
            Assert.Contains("No model is Ready on New box", cut.Find("[data-testid=kpi-traffic-detail]").TextContent, StringComparison.Ordinal);
            // The leaderboard has nothing to list and says why, with the way out.
            var board = cut.Find("[data-testid=leaderboard-pending]");
            Assert.Contains("No model is placed on New box", board.TextContent, StringComparison.Ordinal);
            Assert.Contains("A pending node cannot take a model", board.TextContent, StringComparison.Ordinal);
            Assert.Equal("nodes/new", board.QuerySelector("a")!.GetAttribute("href"));
            // Needs you is the fleet's list; the head counts the node's items (phase 9, common change 8).
            Assert.Empty(cut.FindAll("[data-testid=needs-you-count]")); // the note says the count; no badge beside it
            Assert.Equal("1 on New box · 1 across the fleet", cut.Find("[data-testid=needs-you] .c-note").TextContent.Trim());
            Assert.Contains("New box waits for approval", Words(cut.Find("[data-testid=needs-you-node-new]").TextContent), StringComparison.Ordinal);
            // Nothing should run there, so no service level is measured.
            Assert.Equal("nothing should run here", cut.Find("[data-testid=service-level] .c-note").TextContent);
            Assert.Equal("not measured", cut.Find("[data-testid=slo-availability-word]").TextContent);
            // The Nodes card is that node, with what it can and cannot show yet.
            Assert.Equal(["node-group-new"], GroupIds(cut));
            Assert.Equal("A pending node cannot take a model", cut.Find("[data-testid=host-ready-here]").TextContent.Trim());
            Assert.Equal("Downloads are not read before approval", cut.Find("[data-testid=host-downloads]").TextContent);
            var collecting = cut.Find("[data-testid=monitoring-collecting]");
            Assert.Contains("New box reports after it is approved", collecting.TextContent, StringComparison.Ordinal);
            Assert.Equal("nodes/new", collecting.QuerySelector("a")!.GetAttribute("href"));
            Assert.Contains("Nothing to plot", cut.Find("[data-testid=signal-empty]").TextContent, StringComparison.Ordinal);

            // All nodes (in the verdict, or the second bar) goes back to every node.
            Assert.NotNull(cut.Find("[data-testid=overview-verdict-all-nodes]"));
            OverviewScope.To(cut, Dashboard.AllScope);
            Assert.DoesNotContain("node=", nav.Uri, StringComparison.Ordinal);
            cut.WaitForAssertion(() => Assert.Null(OverviewScope.Showing(cut)));
        }
    }

    // ---------- 22: what needs the operator is a card on the page ----------

    [Fact]
    public async Task NeedsYou_IsTheActivityList_ScopedWithThePage_EachItemWithItsButtons()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("vision", ModelState.Failed, Error: "CUDA out of memory on GPU 1"));
        runtime.SetStatus(new("planner", ModelState.Starting));
        runtime.SetStatus(new("coder", ModelState.Ready));
        var cache = new FakeNodeStatusCache(Dgx(), Simple("lab", "Lab", NodeState.Degraded) with { Reasons = ["The agent is older than the master."] });
        var registry = new ListOnlyNodeRegistry(Record("dgx", "DGX Spark"), Record("lab", "Lab"), Record("new", "New box") with { Approved = false });
        var job = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
        await using var ctx = Context([Model("vision", "lab"), Model("planner", "dgx"), Model("coder", "dgx")], runtime, cache, registry);
        ctx.Services.AddSingleton(new JobRecoveryWatch(_ => Task.FromResult<IReadOnlyList<ScenarioJob>>([JobNeedingRecovery(job, "coder", "dgx")]), _ => false));

        var cut = ctx.Render<Dashboard>();

        // The failed model, the degraded node, the node waiting for approval and the job; a model that is only Starting is not one.
        cut.WaitForAssertion(() => Assert.Equal("4", cut.Find("[data-testid=needs-you-count]").TextContent));
        Assert.Equal("whole fleet · most harmful first", cut.Find("[data-testid=needs-you] .c-note").TextContent.Trim());
        // In harm order (phase 9): the job, the failed model, the degraded node, the node waiting for approval.
        Assert.Equal([$"needs-you-job-{job:N}", "needs-you-model-vision", "needs-you-node-lab", "needs-you-node-new", "needs-you-progress-model-planner"],
            cut.FindAll("[data-testid=needs-you-list] > li").Select(li => li.GetAttribute("data-testid")));
        // The last line is In progress: the model that is starting, with Logs (common change 14).
        Assert.Equal("In progress · 1", cut.Find("[data-testid=needs-you-progress]").TextContent);
        Assert.Equal("models/planner/logs", cut.Find("[data-testid=needs-you-progress-model-planner] .c-btns a").GetAttribute("href"));
        Assert.Empty(cut.FindAll("[data-testid=needs-you-model-planner]"));
        Assert.Empty(cut.FindAll("[data-testid=needs-you-none]"));

        // Each item: the object as a link, what is wrong in the words of AttentionWords, the cause, and its buttons.
        var failed = cut.Find("[data-testid=needs-you-model-vision]");
        Assert.Contains("c-bad", failed.ClassList);
        Assert.StartsWith("vision failed", Words(failed.QuerySelector(".c-t")!.TextContent), StringComparison.Ordinal);
        Assert.Equal("CUDA out of memory on GPU 1", failed.QuerySelector("small")!.TextContent);
        Assert.Equal("models/vision/overview", failed.QuerySelector(".c-t a")!.GetAttribute("href"));
        Assert.Equal([("Fix", "models/vision/overview"), ("Logs", "models/vision/logs")],
            failed.QuerySelectorAll(".c-btns a").Select(a => (a.TextContent.Trim(), a.GetAttribute("href")!)));

        var degraded = cut.Find("[data-testid=needs-you-node-lab]");
        Assert.DoesNotContain("c-bad", degraded.ClassList);
        Assert.StartsWith("Lab is Degraded", Words(degraded.QuerySelector(".c-t")!.TextContent), StringComparison.Ordinal);
        Assert.Equal("The agent is older than the master.", degraded.QuerySelector("small")!.TextContent);
        Assert.Equal([("Open node", "nodes/lab")], degraded.QuerySelectorAll(".c-btns a").Select(a => (a.TextContent.Trim(), a.GetAttribute("href")!)));

        var pending = cut.Find("[data-testid=needs-you-node-new]");
        Assert.StartsWith("New box waits for approval", Words(pending.QuerySelector(".c-t")!.TextContent), StringComparison.Ordinal);
        Assert.Equal([("Review", "nodes/new")], pending.QuerySelectorAll(".c-btns a").Select(a => (a.TextContent.Trim(), a.GetAttribute("href")!)));

        var recover = cut.Find($"[data-testid=needs-you-job-{job:N}]");
        Assert.Contains("c-bad", recover.ClassList);
        Assert.Contains("needs recovery", Words(recover.QuerySelector(".c-t")!.TextContent), StringComparison.Ordinal);
        Assert.Equal("coder did not return to Ready within 300 s", recover.QuerySelector("small")!.TextContent);
        Assert.Equal([("Open job", $"jobs?job={job:N}")], recover.QuerySelectorAll(".c-btns a").Select(a => (a.TextContent.Trim(), a.GetAttribute("href")!)));

        // The card's button opens the Activity panel (the shell gives the hook its behaviour).
        var activity = cut.Find("[data-testid=needs-you-activity]");
        Assert.True(activity.HasAttribute("data-activity-open"));
        Assert.Equal("dialog", activity.GetAttribute("aria-haspopup"));

        // Scoped (phase 9, common change 8): the list stays the fleet's, the head counts the node's items and they are
        // marked: its model and itself on Lab, the job on the DGX.
        OverviewScope.To(cut, "lab");
        cut.WaitForAssertion(() => Assert.Equal("Lab", OverviewScope.Showing(cut)));
        Assert.Empty(cut.FindAll("[data-testid=needs-you-count]")); // the note says the count
        Assert.Equal("2 on Lab · 4 across the fleet", cut.Find("[data-testid=needs-you] .c-note").TextContent.Trim());
        Assert.Equal(4, cut.FindAll("[data-testid=needs-you-list] > li:not(.c-nyc-prog)").Count);
        Assert.Equal(["needs-you-model-vision", "needs-you-node-lab"], cut.FindAll("[data-testid=needs-you-list] li[data-here=true]").Select(li => li.GetAttribute("data-testid")));
        OverviewScope.To(cut, "dgx");
        cut.WaitForAssertion(() => Assert.Equal("DGX Spark", OverviewScope.Showing(cut)));
        Assert.Equal([$"needs-you-job-{job:N}"], cut.FindAll("[data-testid=needs-you-list] li[data-here=true]").Select(li => li.GetAttribute("data-testid")));
    }

    [Fact]
    public void NeedsYou_WithNothingToDo_SaysSo_AndWhatWouldShowThere()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("qwen", ModelState.Ready));
        using var ctx = Context([Model("qwen", "dgx")], runtime, new FakeNodeStatusCache(Dgx()), new ListOnlyNodeRegistry(Record("dgx", "DGX Spark")));

        var cut = ctx.Render<Dashboard>();

        Assert.Empty(cut.FindAll("[data-testid=needs-you-count]")); // "Nothing needs you" says it; a "0" badge would clip the line
        // One line (phase 9): the words and what would show there, as the words' title.
        var none = cut.Find("[data-testid=needs-you-none]");
        Assert.Equal("Nothing needs you", none.TextContent);
        Assert.Equal("Nothing needs you · nothing in progress", Words(cut.Find("[data-testid=needs-you] .c-note").TextContent));
        Assert.Equal("Failed or stalled models, jobs to recover and nodes that are not Online show here.", none.GetAttribute("title"));
        Assert.Empty(cut.FindAll("[data-testid=needs-you-list]"));
    }

    // ---------- 23: models that are not running, each with its action ----------

    [Fact]
    public void ALongServedName_IsShownWhole_AndNeitherItNorTheStateIsCut()
    {
        // phase 5 fixes: "meta/llama-3.1-8b-instruct" is NIM's own name; with a Starting clock beside it the table
        // scrolled sideways at 1366. The name cell (c-mt-nmc) lets the whole name wrap (ModelTable.razor.css; the
        // widths are checked in the browser); nothing in the name or the state is cut with an ellipsis.
        const string nim = "meta/llama-3.1-8b-instruct";
        const string tensorfold = "demo/qwen3-8b-tensorfold";
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("ready", ModelState.Ready));
        runtime.SetStatus(new("loading", ModelState.Starting, Since: DateTimeOffset.UtcNow.AddMinutes(-13)));
        var history = new NodeMetricsHistory();
        history.Kpis["ready"] = Gen(10);
        using var ctx = Context(
            [Model("ready", "dgx") with { ServedName = nim }, Model("loading", "dgx") with { ServedName = tensorfold }],
            runtime, new FakeNodeStatusCache(Dgx()), new ListOnlyNodeRegistry(Record("dgx", "DGX Spark")), history);

        var cut = ctx.Render<Dashboard>();

        foreach (var (row, name) in new[] { ("model-row-ready", nim), ("model-off-loading", tensorfold) })
        {
            var cell = cut.Find($"tr[data-testid={row}] td.c-mt-nmc");
            Assert.Equal(name, cell.QuerySelector(".c-mt-nm > a.c-name")!.TextContent.Trim());
            Assert.Empty(cell.QuerySelectorAll(".c-clip, .c-nowrap"));
        }

        Assert.Equal("vLLM", cut.Find("tr[data-testid=model-row-ready] .c-mt-nm > .c-mt-where").TextContent); // one node: the runtime alone
        Assert.Empty(cut.FindAll("[data-testid=model-off-state-loading] .c-clip, [data-testid=model-row-state-ready] .c-clip"));
        Assert.StartsWith("Starting 13:", Words(cut.Find("[data-testid=model-off-state-loading]").TextContent), StringComparison.Ordinal);
    }

    [Fact]
    public void ModelsThatAreNotRunning_AreListed_FailedFirst_EachWithItsCauseAndItsAction()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("ready", ModelState.Ready));
        runtime.SetStatus(new("broken", ModelState.Failed, Error: "CUDA out of memory", Since: DateTimeOffset.UtcNow.AddMinutes(-4)));
        runtime.SetStatus(new("loading", ModelState.Starting, Since: DateTimeOffset.UtcNow.AddSeconds(-102)));
        runtime.SetStatus(new("leaving", ModelState.Stopping));
        runtime.SetStatus(new("asleep", ModelState.Stopped));
        runtime.SetStatus(new("measured", ModelState.Stopped));
        var history = new NodeMetricsHistory();
        history.Kpis["ready"] = Gen(10);
        // The last sample of a model stays fresh for a minute after it stops or fails: its state decides, not the sample.
        history.Kpis["broken"] = Gen(10);
        history.Kpis["asleep"] = Gen(10);
        using var ctx = Context(
            [Model("asleep", "dgx") with { StartOnRequest = true }, Model("measured", "dgx"), Model("leaving", "dgx"), Model("loading", "dgx"), Model("broken", "dgx"), Model("ready", "dgx")],
            runtime, new FakeNodeStatusCache(Dgx()), new ListOnlyNodeRegistry(Record("dgx", "DGX Spark")), history);
        ctx.Services.AddSingleton<IRouterStats>(new FakeRouterStats([new RouterModelStats("asleep", 2113, 0, 0)]));
        // A global benchmark window (P1) on "measured": the API is paused for every model and the verdict says so once, but
        // no stopped model is a "paused" one (no window lists it): they stay in the closed section, as ordinary rows.
        ctx.Services.AddSingleton<IMaintenanceMode>(new OneWindow(new MaintenanceState("job-1", "benchmark", "measured", Now, Now.AddMinutes(5))));

        var cut = ctx.Render<Dashboard>();

        // The failed one first, then the ones on their way, all shown; the ordinary stopped ones by name behind the closed,
        // counted section (phase 9, the owner's FL-04 revision), opened with one button.
        Assert.Equal("Not running · 5", cut.Find("[data-testid=model-table-off]").TextContent);
        Assert.Equal(["model-row-ready"], cut.FindAll("tr[data-testid^=model-row-]").Select(r => r.GetAttribute("data-testid")));
        Assert.Equal(["model-off-broken", "model-off-loading", "model-off-leaving", "model-off-asleep", "model-off-measured"],
            cut.FindAll("tr[data-testid^=model-off-]").Select(r => r.GetAttribute("data-testid")));
        Assert.Equal(["model-off-asleep", "model-off-measured"],
            cut.FindAll("[data-testid=model-table-stopped] tr").Select(r => r.GetAttribute("data-testid")));
        Assert.Equal("2 stopped · 1 start on request", cut.Find("[data-testid=model-table-stopped-count]").TextContent);
        // The window is told once, by the verdict's first line; the count says "2 stopped" with nothing paused.
        Assert.Single(cut.FindAll("[data-testid=overview-verdict-notice]"));
        var counts = Words(cut.Find("[data-testid=overview-verdict-counts]").TextContent);
        Assert.Contains("2 stopped", counts, StringComparison.Ordinal);
        Assert.DoesNotContain("paused", counts, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid^=model-off-job-]"));
        cut.Find("[data-testid=model-table-stopped-toggle]").Click();
        Assert.False(cut.Find("[data-testid=model-table-stopped]").HasAttribute("hidden"));
        Assert.All(cut.FindAll("tr[data-testid^=model-off-]"), row => Assert.StartsWith("models/", row.QuerySelector("a.c-name")!.GetAttribute("href"), StringComparison.Ordinal));

        // Failed: never drawn as Stopped; Fix opens the model, where the fixes are. The cause and its time are told once,
        // in Needs you (phase 9, common changes 12 and 13).
        var broken = cut.Find("[data-testid=model-off-broken]");
        Assert.Contains("c-bad", broken.ClassList);
        Assert.Contains("Failed", cut.Find("[data-testid=model-off-state-broken]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=model-off-why-broken]"));
        Assert.Equal("CUDA out of memory", cut.Find("[data-testid=needs-you-cause-model-broken]").TextContent);
        Assert.Contains(" · since ", cut.Find("[data-testid=needs-you-model-broken]").TextContent, StringComparison.Ordinal);
        Assert.Equal("models/broken/overview", cut.Find("[data-testid=model-off-fix-broken]").GetAttribute("href"));
        Assert.Equal("Fix broken", cut.Find("[data-testid=model-off-fix-broken]").GetAttribute("aria-label"));

        // Starting and Stopping: the running clock, and Logs.
        Assert.StartsWith("Starting 1:4", Words(cut.Find("[data-testid=model-off-state-loading]").TextContent), StringComparison.Ordinal);
        Assert.Equal("models/loading/logs", cut.Find("[data-testid=model-off-logs-loading]").GetAttribute("href"));
        Assert.Contains("Stopping", cut.Find("[data-testid=model-off-state-leaving]").TextContent, StringComparison.Ordinal);
        Assert.Equal("models/leaving/logs", cut.Find("[data-testid=model-off-logs-leaving]").GetAttribute("href"));

        // Stopped: why it is not running, its router counts, and Start, which opens a dialog.
        Assert.Contains("Stopped", cut.Find("[data-testid=model-off-state-asleep]").TextContent, StringComparison.Ordinal);
        string why = cut.Find("[data-testid=model-off-why-asleep]").TextContent;
        Assert.Contains("starts on request", why, StringComparison.Ordinal);
        Assert.Contains("2,113 requests since start, 0.0 % failed", why, StringComparison.Ordinal);
        var start = cut.Find("[data-testid=start-asleep]");
        Assert.False(start.HasAttribute("disabled"));
        Assert.Equal("dialog", start.GetAttribute("aria-haspopup"));
        Assert.Equal("Start asleep", start.GetAttribute("aria-label"));

        // A model a job is measuring cannot be started, and the reason is printed next to the button (as before phase 9).
        var blocked = cut.Find("[data-testid=start-measured]");
        Assert.True(blocked.HasAttribute("disabled"));
        Assert.Equal("A job is measuring it", cut.Find($"#{blocked.GetAttribute("aria-describedby")}").TextContent);
        Assert.DoesNotContain("paused", cut.Find("[data-testid=model-off-measured]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Start_ShowsTheFitCheckFirst_ThenStartsThroughTheProductsPath_AndSaysWhatHappened()
    {
        var runtime = new FakeModelRuntime();
        using var ctx = Toasting(Context([Model("idle", null, budget: 36)], runtime, history: new NodeMetricsHistory()));
        var cut = ctx.Render<Dashboard>();

        cut.Find("[data-testid=start-idle]").Click();

        // The dialog names the model and shows whether it fits; nothing was sent yet.
        var dialog = cut.Find("[data-testid=start-dialog]");
        Assert.Equal("true", dialog.GetAttribute("data-open"));
        Assert.Equal("Start idle?", dialog.QuerySelector("h2")!.TextContent);
        var fit = cut.Find("[data-testid=start-fit]");
        Assert.Contains("c-ok", fit.ClassList);
        Assert.Equal("Fits: needs 36.0 GiB, 72.5 GiB free after the 8.0 GiB reserve.", fit.TextContent.Trim()); // 80.5 free − 8
        Assert.Empty(runtime.StartCalls);

        cut.Find("[data-testid=start-dialog-confirm]").Click();

        cut.WaitForAssertion(() => Assert.Equal([("idle", false)], runtime.StartCalls));
        cut.WaitForAssertion(() => Assert.Equal("false", cut.Find("[data-testid=start-dialog]").GetAttribute("data-open")));
        Assert.Equal(["Start sent. idle is Starting."], ToastTexts(ctx));
        // The page shows the result after the toast is gone: the row's new state, with Logs in place of Start.
        Assert.Contains("Starting", cut.Find("[data-testid=model-off-state-idle]").TextContent, StringComparison.Ordinal);
        Assert.NotNull(cut.Find("[data-testid=model-off-logs-idle]"));
        Assert.Empty(cut.FindAll("[data-testid=start-error]"));
    }

    [Fact]
    public void Start_OfAModelThatDoesNotFit_SaysSoBeforeAnythingIsSent_AndCancelSendsNothing()
    {
        var runtime = new FakeModelRuntime();
        using var ctx = Toasting(Context([Model("huge", null, budget: 100)], runtime, history: new NodeMetricsHistory()));
        var cut = ctx.Render<Dashboard>();

        cut.Find("[data-testid=start-huge]").Click();

        var fit = cut.Find("[data-testid=start-fit]");
        Assert.Contains("c-bad", fit.ClassList);
        Assert.StartsWith("Does not fit: needs 100.0 GiB, 72.5 GiB free", fit.TextContent.Trim(), StringComparison.Ordinal);
        Assert.Contains("The node checks again with a fresh reading", cut.Find("[data-testid=start-dialog]").TextContent, StringComparison.Ordinal);

        cut.Find("[data-testid=start-dialog-cancel]").Click();

        Assert.Equal("false", cut.Find("[data-testid=start-dialog]").GetAttribute("data-open"));
        Assert.Empty(runtime.StartCalls);
        Assert.Empty(ToastTexts(ctx));
    }

    [Fact]
    public void AStartTheNodeRefuses_KeepsTheRefusalInTheDialog_AndTheMemoryRefusalAsksStartAnyway()
    {
        var runtime = new FakeModelRuntime { Failure = new ModelBusyException("The node is draining.") };
        using var ctx = Toasting(Context([Model("idle", null, budget: 36)], runtime, history: new NodeMetricsHistory()));
        var cut = ctx.Render<Dashboard>();

        cut.Find("[data-testid=start-idle]").Click();
        cut.Find("[data-testid=start-dialog-confirm]").Click();

        // Refused: the dialog stays open with the reason next to what was asked; the model did not change.
        var refusal = cut.WaitForElement("[data-testid=start-dialog-refusal]");
        Assert.Contains("idle", refusal.TextContent, StringComparison.Ordinal);
        Assert.Equal("true", cut.Find("[data-testid=start-dialog]").GetAttribute("data-open"));
        Assert.Contains("Stopped", cut.Find("[data-testid=model-off-state-idle]").TextContent, StringComparison.Ordinal);
        Assert.Empty(ToastTexts(ctx));
        Assert.Empty(cut.FindAll("[data-testid=start-error]"));

        // The node's memory refusal is the product's own question, with its numbers.
        runtime.Failure = null;
        runtime.RefuseUnlessForce = true;
        cut.Find("[data-testid=start-dialog-confirm]").Click();

        cut.WaitForAssertion(() => Assert.Equal("true", cut.Find("[data-testid=force-start-dialog]").GetAttribute("data-open")));
        Assert.Equal("false", cut.Find("[data-testid=start-dialog]").GetAttribute("data-open"));
        Assert.Contains("36.0 GiB", cut.Find("[data-testid=force-start-numbers]").TextContent, StringComparison.Ordinal);
        cut.Find("[data-testid=force-start-dialog-confirm]").Click();
        cut.WaitForAssertion(() => Assert.Contains(("idle", true), runtime.StartCalls));
        cut.WaitForAssertion(() => Assert.Equal(["Start sent. idle is Starting."], ToastTexts(ctx)));
    }

    [Fact]
    public void AStartThatDoesNotAnswerInTime_ClosesTheDialog_AndItsOutcomeFollowsOnThePage()
    {
        var inner = new FakeModelRuntime { Failure = new ModelBusyException("Another start holds the node.") };
        var gated = new GatedRuntime(inner);
        using var ctx = Toasting(Context([Model("idle", null, budget: 36)], history: new NodeMetricsHistory()));
        ctx.Services.AddSingleton<IModelRuntime>(gated);
        var cut = ctx.Render<Dashboard>();
        cut.Instance.StartAnswerWait = TimeSpan.FromMilliseconds(50);

        cut.Find("[data-testid=start-idle]").Click();
        cut.Find("[data-testid=start-dialog-confirm]").Click();

        // No answer yet (the start waits behind another one): the dialog closes and the row says the start was sent.
        cut.WaitForAssertion(() => Assert.Equal("false", cut.Find("[data-testid=start-dialog]").GetAttribute("data-open")));
        Assert.Empty(cut.FindAll("[data-testid=start-idle]"));
        Assert.Contains("Start sent", cut.Find("[data-testid=model-off-idle]").TextContent, StringComparison.Ordinal);

        // The refusal arrives after the dialog is gone: a toast, and a notice that stays on the page until dismissed.
        gated.Release.SetResult();
        var notice = cut.WaitForElement("[data-testid=start-error]");
        Assert.Contains("idle", notice.TextContent, StringComparison.Ordinal);
        Assert.Equal("models", notice.QuerySelector("a")!.GetAttribute("href"));
        Assert.Single(ToastTexts(ctx));
        cut.Find("[data-testid=start-error-dismiss]").Click();
        Assert.Empty(cut.FindAll("[data-testid=start-error]"));
        Assert.NotNull(cut.Find("[data-testid=start-idle]"));
    }

    // ---------- 24: the readout's note stays until the panel is closed ----------

    [Fact]
    public void TheReadoutOfAModelWithoutEngineFigures_StaysOpenOverARefresh_UntilItIsClosed()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("mlx", ModelState.Ready));
        using var ctx = Context([Model("mlx", null) with { Runtime = RuntimeKind.Mlx }], runtime, history: new NodeMetricsHistory());
        ctx.Services.AddSingleton<IRouterStats>(new FakeRouterStats([new RouterModelStats("mlx", 12, 0, 1)]));
        var cut = ctx.Render<Dashboard>();

        cut.Find("[data-testid=model-row-open-mlx]").Click();
        string Note() => cut.Find("[data-testid=readout-no-metrics]").TextContent;

        Assert.Contains("mlx is Ready, but its engine figures are not reported", Note(), StringComparison.Ordinal);
        Assert.Contains("mlx_lm.server has no metrics endpoint.", Note(), StringComparison.Ordinal);
        Assert.Contains("This note stays until you close the panel.", Note(), StringComparison.Ordinal);
        // The router's counters are shown either way.
        Assert.Contains("12", cut.Find("[data-testid=kpi-router-mlx]").TextContent, StringComparison.Ordinal);

        // A recompute (the old page closed the note on the next one) leaves the panel as it is.
        cut.Find("[data-testid=window-5]").Click();
        Assert.Contains("mlx_lm.server has no metrics endpoint.", Note(), StringComparison.Ordinal);
        Assert.Equal("true", cut.Find("[data-testid=model-row-open-mlx]").GetAttribute("aria-expanded"));

        cut.Find("[data-testid=model-readout-close]").Click();
        Assert.Empty(cut.FindAll("[data-testid=readout-no-metrics]"));
    }

    // ---------- 26: a node row names its models' failures ----------

    [Fact]
    public void ANodeRowWithSeveralFailedModels_LinksToThatNodesModels()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("a", ModelState.Failed));
        runtime.SetStatus(new("b", ModelState.Failed));
        var cache = new FakeNodeStatusCache(Dgx(), Pc());
        using var ctx = Context([Model("a", "pc"), Model("b", "pc")], runtime, cache, new ListOnlyNodeRegistry(Record("dgx", "DGX Spark"), Record("pc", "Office PC")));

        var cut = ctx.Render<Dashboard>();

        var failed = cut.Find("[data-testid=node-group-failed-pc]");
        Assert.Equal("2 failed", failed.TextContent);
        Assert.Equal("models?node=pc", failed.GetAttribute("href"));
        Assert.Equal("0 Ready of 2 · 2 failed", Words(cut.Find("[data-testid=node-group-summary-pc]").TextContent));
    }

    // ---------- 28: an empty fleet leads with the next step ----------

    [Fact]
    public void AnEmptyFleet_LeadsWithTheNextStep_BeforeAnyFigure()
    {
        using var ctx = Context([], cache: new FakeNodeStatusCache(Dgx()), registry: new ListOnlyNodeRegistry(Record("dgx", "DGX Spark")), history: new NodeMetricsHistory());
        ctx.Services.AddSingleton<IApiKeyStore>(new FakeApiKeyStore());

        var cut = ctx.Render<Dashboard>();

        // No figure strip, Signal, leaderboard or service level: there is nothing to measure yet.
        Assert.NotNull(cut.Find("[data-testid=overview-first-run]"));
        Assert.Empty(cut.FindAll("[data-testid=kpi-strip], [data-testid=fleet-pulse], [data-testid=model-table], [data-testid=service-level], [data-testid=needs-you]"));
        Assert.Empty(cut.FindAll("[data-testid=scope-row]")); // one node: nothing to scope

        // The three ways to add a model lead the page.
        Assert.Equal(["models/new", "models/new?source=download", "models/install"],
            cut.FindAll("[data-testid=dashboard-empty] a").Select(a => a.GetAttribute("href")));
        // Then what is ready, what is open, and the tour, which starts only when asked.
        Assert.Contains("1 node is ready for a model", cut.Find("[data-testid=first-run-nodes]").TextContent, StringComparison.Ordinal);
        Assert.Contains("DGX Spark", cut.Find("[data-testid=first-run-nodes]").TextContent, StringComparison.Ordinal);
        var keys = cut.Find("[data-testid=first-run-keys]");
        Assert.Contains("/v1 is open: no API key yet", keys.TextContent, StringComparison.Ordinal);
        Assert.Equal("access/keys", keys.QuerySelector("a")!.GetAttribute("href"));
        Assert.True(cut.Find("[data-testid=first-run-tour-start]").HasAttribute("data-tour-start"));

        // The node and the totals are still there, beside the steps: the memory a first model can get.
        Assert.Equal(["node-group-dgx"], GroupIds(cut));
        Assert.Equal("72.5", cut.Find("[data-testid=node-dgx-memory-admittable]").TextContent);
        Assert.Equal("nothing served yet", cut.Find("[data-testid=fleet-stats] .c-note").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=host-history]"));
    }

    [Fact]
    public void AnEmptyFleetOfSeveralNodes_KeepsTheScope_SoANodesHistoryCanStillBeOpened()
    {
        var history = new NodeMetricsHistory();
        history.Hosts["dgx"] = [new HostSample(Now, new MemorySnapshot(119.7, 80), new GpuSnapshot(20, null, null, null))];
        var (ctx, _, _) = TwoNodes(models: [], history: history);
        using (ctx)
        {
            var keys = new FakeApiKeyStore();
            keys.AddActiveKey("sk-test-key", ApiKeyScope.Inference);
            ctx.Services.AddSingleton<IApiKeyStore>(keys);
            var cut = ctx.Render<Dashboard>();

            Assert.NotNull(cut.Find("[data-testid=overview-first-run]"));
            Assert.Empty(cut.FindAll("[data-testid=first-run-keys]")); // a key exists: /v1 is not open
            Assert.Equal(["node-group-new", "node-group-dgx", "node-group-pc"], GroupIds(cut));
            Assert.Contains("1 node waits for approval", cut.Find("[data-testid=first-run-nodes]").TextContent, StringComparison.Ordinal);

            OverviewScope.To(cut, "dgx");

            cut.WaitForAssertion(() => Assert.Equal(["node-group-dgx"], GroupIds(cut)));
            Assert.NotNull(cut.Find("[data-testid=host-history] [data-testid=host-charts]"));
        }
    }

    // ---------- 29: a failed reading keeps the last one ----------

    [Fact]
    public async Task AFailedReading_KeepsTheLastOne_NamesWhatWasNotRead_AndOffersReadAgain()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("qwen", ModelState.Ready));
        var probe = new FlakyProbe(new MemorySnapshot(128, 60));
        await using var ctx = Toasting(Context([Model("qwen", null, budget: 36)], runtime, history: new NodeMetricsHistory()));
        ctx.Services.AddSingleton<IMemoryProbe>(probe);
        ctx.Services.AddScoped<LiveDataService>();
        var cut = ctx.Render<Dashboard>();
        Assert.Empty(cut.FindAll("[data-testid=dashboard-error]"));
        Assert.Equal("52", cut.Find("[data-testid=kpi-memory-value]").TextContent); // 60 free − the 8 GiB reserve

        probe.Fail = true;
        await ctx.Services.GetRequiredService<LiveDataService>().RefreshAsync(Xunit.TestContext.Current.CancellationToken);

        // The notice names what was not read and until when; the exception's text is nowhere on the page.
        var notice = cut.WaitForElement("[data-testid=dashboard-error]");
        Assert.Contains("The fleet was not read in full: the host's memory could not be read.", notice.TextContent, StringComparison.Ordinal);
        Assert.Contains("the reading from ", notice.TextContent, StringComparison.Ordinal);
        Assert.Contains("tries again every 5 s", notice.TextContent, StringComparison.Ordinal);
        Assert.Equal("alert", notice.GetAttribute("role"));
        Assert.DoesNotContain("ETIMEDOUT", cut.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("10.0.0.7", cut.Markup, StringComparison.Ordinal);
        // The last reading stays on screen, and the stamp says how old it is.
        Assert.Equal("52", cut.Find("[data-testid=kpi-memory-value]").TextContent);
        Assert.NotNull(cut.Find("[data-testid=model-row-qwen]"));
        Assert.StartsWith("reading from ", cut.Find("[data-testid=overview-kept]").TextContent, StringComparison.Ordinal);

        // Read again while it still fails says so; once the host answers, the notice goes and the result is said.
        cut.Find("[data-testid=dashboard-read-again]").Click();
        cut.WaitForAssertion(() => Assert.Equal(["Still not read: the host's memory. The page keeps trying."], ToastTexts(ctx)));
        Assert.NotNull(cut.Find("[data-testid=dashboard-error]"));

        probe.Fail = false;
        cut.Find("[data-testid=dashboard-read-again]").Click();
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=dashboard-error]")));
        Assert.Empty(cut.FindAll("[data-testid=overview-kept]"));
        Assert.Contains("Read again: 0 nodes and 1 model read.", ToastTexts(ctx));
    }

    // ---------- 30: the time window stays visible without history ----------

    [Fact]
    public void WithoutMonitoring_TheWindowStaysInPlaceSwitchedOff_AndEveryCardThatNeedsHistorySaysSo()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("qwen", ModelState.Ready));
        using var ctx = Context([Model("qwen", null, budget: 36)], runtime); // no IMetricsHistory

        var cut = ctx.Render<Dashboard>();

        var notice = cut.Find("[data-testid=monitoring-unavailable]");
        Assert.Contains("Monitoring isn't running on this host, so there is no history.", notice.TextContent, StringComparison.Ordinal);
        Assert.Equal("services", notice.QuerySelector("a")!.GetAttribute("href"));
        // The three buttons are there, off, and each points at the sentence that says why.
        var window = cut.Find("[data-testid=window-selector]");
        Assert.Equal("Time window, off without history", window.GetAttribute("aria-label"));
        var buttons = window.QuerySelectorAll("button");
        Assert.Equal(["5 min", "15 min", "60 min"], buttons.Select(b => b.TextContent));
        Assert.All(buttons, b => Assert.True(b.HasAttribute("disabled")));
        string why = buttons[0].GetAttribute("aria-describedby")!;
        Assert.All(buttons, b => Assert.Equal(why, b.GetAttribute("aria-describedby")));
        Assert.Contains("no time window to pick", notice.QuerySelector($"#{why}")!.TextContent, StringComparison.Ordinal);

        // Live state still reads; the cards that need history say what they are drawn from and where to go.
        Assert.StartsWith("1 model Ready", cut.Find("[data-testid=overview-verdict]").TextContent.Trim(), StringComparison.Ordinal);
        var board = cut.Find("[data-testid=leaderboard-no-history]");
        Assert.Contains("No speeds without history", board.TextContent, StringComparison.Ordinal);
        // "All models" once, in the card's head (phase 9); the empty state adds where monitoring is switched on.
        Assert.Equal(["services"], board.QuerySelectorAll("a").Select(a => a.GetAttribute("href")));
        Assert.Equal("models", cut.Find("[data-testid=model-table-all]").GetAttribute("href"));
        Assert.Equal("needs monitoring history", cut.Find("[data-testid=model-table] .c-note").TextContent);
        Assert.Contains("Monitoring isn't running on this host", cut.Find("[data-testid=signal-empty]").TextContent, StringComparison.Ordinal);
        Assert.Contains("No history for this host", cut.Find("[data-testid=host-no-history]").TextContent, StringComparison.Ordinal);
        Assert.NotNull(cut.Find("[data-testid=memory-bar]")); // the node's live memory is still drawn
    }

    // ---------- 31: the "model added" notice can be dismissed ----------

    [Fact]
    public void TheModelAddedNotice_OffersTheNextSteps_AndCanBeDismissed()
    {
        using var ctx = Toasting(Context([Model("planner", null)], history: new NodeMetricsHistory()));
        var nav = ctx.Services.GetRequiredService<NavigationManager>();
        nav.NavigateTo("http://localhost/?added=planner");

        var cut = ctx.Render<Dashboard>();

        var notice = cut.Find("[data-testid=added-suggestion]");
        Assert.Contains("planner was added.", notice.TextContent, StringComparison.Ordinal);
        Assert.Equal("status", notice.GetAttribute("role"));
        Assert.Equal(["models", "models/planner/tune", "models/planner/benchmark"], notice.QuerySelectorAll("a").Select(a => a.GetAttribute("href")));

        cut.Find("[data-testid=added-dismiss]").Click();

        Assert.Empty(cut.FindAll("[data-testid=added-suggestion]"));
        Assert.DoesNotContain("added=", nav.Uri, StringComparison.Ordinal);
        Assert.Equal(["Dismissed. planner is on Models."], ToastTexts(ctx));
        // The button that had the focus is gone with the notice: the page's heading takes it (visually hidden since
        // phase 9, V3), so the next Tab stays on the page.
        Assert.Equal(-1, int.Parse(cut.Find("[data-testid=overview-title]").GetAttribute("tabindex")!, System.Globalization.CultureInfo.InvariantCulture));
        ctx.JSInterop.VerifyFocusAsyncInvoke();
    }

    [Fact]
    public void AnAddedQueryForAModelThatDoesNotExist_ShowsNoNotice()
    {
        using var ctx = Context([Model("planner", null)]);
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("http://localhost/?added=gone");

        var cut = ctx.Render<Dashboard>();

        Assert.Empty(cut.FindAll("[data-testid=added-suggestion]"));
    }

    // ---------- 32: the streaks are figures that already exist ----------

    [Fact]
    public void TheZeroErrorStreak_IsTheNoteOfServiceLevel()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("qwen", ModelState.Ready));
        var clean = Gen(10) with { FinishedByReasonPerMinute = new Dictionary<string, double> { ["stop"] = 6 } };
        var history = new NodeMetricsHistory();
        history.Hosts["dgx"] = [new HostSample(Now, new MemorySnapshot(119.7, 80), null)];
        history.Kpis["qwen"] = clean;
        using var ctx = Context([Model("qwen", "dgx")], runtime, new FakeNodeStatusCache(Dgx()), new ListOnlyNodeRegistry(Record("dgx", "DGX Spark")), history);

        var cut = ctx.Render<Dashboard>();

        Assert.Equal("last 15 min · no failure in the window", cut.Find("[data-testid=service-level] .c-note").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=service-level] .c-chip"));
        Assert.Contains("Availability counts the Ready models of the models that should run", cut.Find("[data-testid=slo-help-panel]").TextContent, StringComparison.Ordinal);
    }

    // ---------- the loading state ----------

    [Fact]
    public void UntilTheFirstReading_ThePageIsItsOwnShape_WithNothingInventedInIt()
    {
        var gate = new TaskCompletionSource<MemorySnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var ctx = Context([Model("qwen", null)]);
        ctx.Services.AddSingleton<IMemoryProbe>(new WaitingProbe(gate.Task));

        var cut = ctx.Render<Dashboard>();

        Assert.Equal("reading…", cut.Find("[data-testid=overview-reading]").TextContent);
        // The V3 shape (phase 9): the six figures of Load, then the cards in their places, each saying it is busy. The
        // markup is in reading order (Needs you first, as on a phone); the CSS places the desktop columns.
        Assert.NotNull(cut.Find("[data-testid=overview-v3] [data-testid=overview-loading]"));
        Assert.Equal(6, cut.FindAll("[data-testid=overview-loading] .c-kpi").Count);
        Assert.All(cut.FindAll("[data-testid=overview-loading] .c-kpi .c-v"), v => Assert.Equal("…", v.TextContent.Trim()));
        Assert.Equal(["Needs you", "Load", "Models", "Nodes", "Service level"], cut.FindAll(".c-card[aria-busy=true] h2").Select(h => h.TextContent));
        // No window is open: nothing is said above the skeleton.
        Assert.Empty(cut.FindAll("[data-testid=overview-verdict]"));
        Assert.Empty(cut.FindAll("[data-testid=kpi-strip], [data-testid=scope-row], [data-testid=dashboard-empty]"));
        // The page's one heading is there from the start (visually hidden: the verdict is the first thing read).
        Assert.Equal("Overview", cut.Find("h1[data-testid=overview-title]").TextContent);
        Assert.Contains("c-sr", cut.Find("h1[data-testid=overview-title]").ClassList);
        Assert.Single(cut.FindAll("h1"));

        gate.SetResult(new MemorySnapshot(128, 60));
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=kpi-strip]")));
        Assert.Empty(cut.FindAll("[data-testid=overview-loading]"));
    }

    [Fact]
    public void WhileThePageLoads_AnOpenWindowIsStillTold_ByTheVerdict()
    {
        // The banner is not drawn on the Overview (its notice is the verdict's first line), so the verdict must show it
        // before the first reading too: a restore in recovery mode keeps its Open Restore.
        var gate = new TaskCompletionSource<MemorySnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var ctx = Context([Model("qwen", null)]);
        ctx.Services.AddSingleton<IMemoryProbe>(new WaitingProbe(gate.Task));
        ctx.Services.AddSingleton<IMaintenanceMode>(new OneWindow(new MaintenanceState("recovery", MaintenanceJobKinds.Restore, "", Now, Now.AddMinutes(5))));

        var cut = ctx.Render<Dashboard>();

        Assert.NotNull(cut.Find("[data-testid=overview-loading]"));
        Assert.Equal("bad", cut.Find("[data-testid=overview-verdict]").GetAttribute("data-level"));
        Assert.Equal("restore", cut.Find("[data-testid=overview-verdict-notice]").GetAttribute("data-kind"));
        Assert.NotNull(cut.Find("[data-testid=maintenance-restore]"));
        // Nothing is read yet: no count and no node line, only the window.
        Assert.Empty(cut.FindAll("[data-testid=overview-verdict-counts]"));

        gate.SetResult(new MemorySnapshot(128, 60));
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=kpi-strip]")));
        Assert.Single(cut.FindAll("[data-testid=overview-verdict-notice]"));
    }

    [Fact]
    public void TheCards_AreInReadingOrder_InTheMarkup_BusyAndCalm()
    {
        // Below 1101 px the page is one column in the markup's order, and Tab follows the markup at every width (phase 9,
        // common change 32): Needs you, Load, Models, Nodes, Service level, Fleet totals.
        string[] order = ["needs-you", "fleet-pulse", "model-table", "node-groups", "service-level", "fleet-stats"];
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("qwen", ModelState.Ready));
        runtime.SetStatus(new("broken", ModelState.Failed, Error: "CUDA out of memory"));
        foreach (bool busy in new[] { true, false })
        {
            using var ctx = Context(busy ? [Model("qwen", "dgx"), Model("broken", "dgx")] : [Model("qwen", "dgx")], runtime,
                new FakeNodeStatusCache(Dgx()), new ListOnlyNodeRegistry(Record("dgx", "DGX Spark")), new NodeMetricsHistory());
            var cut = ctx.Render<Dashboard>();
            Assert.Equal(busy ? "busy" : "calm", cut.Find("[data-testid=overview-v3]").GetAttribute("data-layout"));
            var cells = cut.FindAll("[data-testid=overview-v3] > div");
            Assert.Equal(order, cells.Select(c => order.First(id => c.QuerySelector($"[data-testid={id}]") is not null)));
        }
    }

    // ---------- what the tour and the one-time tip point at (BUILD-PHASE1, contracts) ----------

    [Fact]
    public void TheTourAndTheTip_FindTheirAnchorsOnThePage()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("qwen", ModelState.Ready));
        using var ctx = Context([Model("qwen", "dgx")], runtime, new FakeNodeStatusCache(Dgx()), new ListOnlyNodeRegistry(Record("dgx", "DGX Spark")), new NodeMetricsHistory());

        var cut = ctx.Render<Dashboard>();

        Assert.NotNull(cut.Find("[data-testid=window-selector][data-tip=overview]"));
        Assert.NotNull(cut.Find("[data-testid=kpi-strip][data-tour=kpis]"));
        // Add model and its tour anchor are in the second bar since phase 9 (DashboardGroupingTests.SubNavScope).
        Assert.Empty(cut.FindAll("[data-testid=add-model]"));
        Assert.NotNull(cut.Find("[data-testid=service-level][data-tour=overview-service-level]"));
        Assert.NotNull(cut.Find("[data-testid=node-group-dgx] [data-tour=overview-headroom] [data-testid$=memory-bar]"));
    }

    [Fact]
    public void TheTip_WaitsWhileTheVerdictIsNotGreen()
    {
        // Amber: a failed model needs you. The tip's anchor is not there, so tour.js shows nothing yet.
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("qwen", ModelState.Ready));
        runtime.SetStatus(new("broken", ModelState.Failed, Error: "CUDA out of memory"));
        using var ctx = Context([Model("qwen", "dgx"), Model("broken", "dgx")], runtime, new FakeNodeStatusCache(Dgx()), new ListOnlyNodeRegistry(Record("dgx", "DGX Spark")), new NodeMetricsHistory());

        var cut = ctx.Render<Dashboard>();

        Assert.Equal("warn", cut.Find("[data-testid=overview-verdict]").GetAttribute("data-level"));
        Assert.NotNull(cut.Find("[data-testid=window-selector]"));
        Assert.Empty(cut.FindAll("[data-tip]"));
        // On a green verdict the anchor is there (TheTourAndTheTip_FindTheirAnchorsOnThePage); tour.js keeps "seen".
    }

    [Fact]
    public void TheTip_WaitsWhileAWindowInterruptsTheFleet()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("qwen", ModelState.Ready));
        using var ctx = Context([Model("qwen", "dgx")], runtime, new FakeNodeStatusCache(Dgx()), new ListOnlyNodeRegistry(Record("dgx", "DGX Spark")), new NodeMetricsHistory());
        ctx.Services.AddSingleton<IMaintenanceMode>(new OneWindow(new MaintenanceState("job-1", "benchmark", "qwen", Now, Now.AddMinutes(5))));

        var cut = ctx.Render<Dashboard>();

        Assert.Equal("bad", cut.Find("[data-testid=overview-verdict]").GetAttribute("data-level"));
        Assert.Empty(cut.FindAll("[data-tip]"));
    }

    private sealed class WaitingProbe(Task<MemorySnapshot> answer) : IMemoryProbe
    {
        public Task<MemorySnapshot> GetAsync(CancellationToken ct = default) => answer.WaitAsync(ct);
    }
}
