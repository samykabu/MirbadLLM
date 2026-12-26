using Bunit;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Layout;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;
using MirbadLLM.Web.Components.Widgets;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// Phase 9 (V3 "Load first"), package lists: the attention list in harm order, the plain cause, Needs you with its In
/// progress line and its scoped head, the Models card with its closed Stopped section, its kept order and Sort again, and
/// the Nodes card's one-line node and its "for a new model" bar.
/// </summary>
public sealed class OverviewListsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 19, 30, 0, TimeSpan.Zero);
    private static readonly Guid JobId = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");

    private static BunitContext Context()
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        return ctx;
    }

    private static ModelDefinition Model(string id, string node) => new()
    {
        Id = id, ServedName = id, ModelPath = "checkpoint", MemoryBudgetGiB = 8, Placement = new ModelPlacement(node, null),
    };

    private static Nodes.NodeRow Node(string id, NodeState state, params string[] reasons) => new() { Id = id, Name = id, State = state, Reasons = reasons };

    private static LiveSnapshot Snapshot(IEnumerable<ModelDefinition> models, IEnumerable<ModelStatus> statuses, IReadOnlyList<MaintenanceState>? windows = null) => new(
        Now, LiveNeeds.Models | LiveNeeds.Statuses, [.. models], statuses.ToDictionary(s => s.Id, StringComparer.Ordinal),
        null, new Dictionary<string, ModelKpis>(), null, windows is { Count: > 0 } ? windows[0] : null, null, windows);

    /// <summary>The busy demo's five items, listed in another order than their harm.</summary>
    private static FleetStatus BusyFleet(IReadOnlyList<MaintenanceState>? windows = null)
    {
        var snapshot = Snapshot(
            [Model("fake-vision", "demo-dgx"), Model("pinned", "demo-dgx"), Model("fake-reasoner", "demo-lab")],
            [
                new ModelStatus("fake-vision", ModelState.Failed, Since: Now.AddMinutes(-8),
                    Error: "The fake model server could not listen on 127.0.0.1:18102: Failed to bind to address http://127.0.0.1:18102: address already in use."),
                new ModelStatus("pinned", ModelState.Stopped) { ImageChanged = new ImageChange("sha256:0e1d2c3b4a5968778695", "sha256:9f8e7d6c5b4a39281706") },
                new ModelStatus("fake-reasoner", ModelState.Starting, Since: Now.AddSeconds(-29)),
            ],
            windows);
        Nodes.NodeRow[] nodes =
        [
            Node("demo-new", NodeState.PendingApproval, "Waiting for operator approval."),
            Node("demo-dgx", NodeState.Online),
            Node("demo-old", NodeState.Offline, "Not synchronized since the master started.",
                "Last error: demo-old did not answer. The agent at 127.0.0.1:9447 refused the connection. Check that the agent runs on the node, then try again."),
            Node("demo-lab", NodeState.Online),
        ];
        var job = new JobRecovery(JobId.ToString("N"), "Benchmark job · 23 Dec 19:22", "demo-old",
            "Recovery is waiting for demo-old to reconcile. fake-archive remains paused.");
        return FleetStatus.Build(snapshot, nodes, [job], history: null);
    }

    // ---------- Harm order (common change 10) ----------

    [Fact]
    public void TheAttentionList_IsInHarmOrder_ClientsGettingErrorsFirst_ApprovalLast()
    {
        var status = BusyFleet();

        Assert.Equal(
            [(AttentionKind.Job, JobId.ToString("N")), (AttentionKind.Model, "fake-vision"), (AttentionKind.Node, "demo-old"),
                (AttentionKind.Image, "pinned"), (AttentionKind.Node, "demo-new")],
            status.Attention.Select(a => (a.Kind, a.Id)).ToArray());
    }

    [Fact]
    public void WithinARank_TheListKeepsTheOrderTheObjectsWereListedIn()
    {
        var status = FleetStatus.Build(Snapshot([], []), [Node("b", NodeState.Degraded), Node("a", NodeState.Offline), Node("c", NodeState.PendingApproval)], [], null);

        Assert.Equal(["b", "a", "c"], status.Attention.Select(a => a.Id).ToArray());
    }

    // ---------- The plain cause (round 5, fix 2) ----------

    [Fact]
    public void AnErrorTheProductRecognises_ReadsInItsPlainSentence_AndActivityAddsTheEngineError()
    {
        var item = new AttentionItem(AttentionKind.Model, "m", "m", "Failed", "models/m/overview",
            "System.Net.Http.HttpRequestException: Connection refused (10.0.0.5:9447)");

        Assert.Equal("The agent at 10.0.0.5:9447 refused the connection.", AttentionWords.Cause(item));
        Assert.Equal("The agent at 10.0.0.5:9447 refused the connection. Engine error: Connection refused (10.0.0.5:9447)", AttentionWords.Whole(item));
    }

    [Fact]
    public void AnErrorTheProductDoesNotRecognise_IsTheEnginesFirstSentence_Whole()
    {
        var status = BusyFleet();
        var vision = status.Attention.Single(a => a.Id == "fake-vision");

        // No full stop followed by a capital: the whole line is one sentence, never cut.
        Assert.Equal("The fake model server could not listen on 127.0.0.1:18102: Failed to bind to address http://127.0.0.1:18102: address already in use.",
            AttentionWords.Cause(vision));
        Assert.Equal(AttentionWords.Cause(vision), AttentionWords.Whole(vision));
        Assert.True(AttentionWords.IsLong(vision));
    }

    [Fact]
    public void AModelsCauseLine_IsTheModelPagesPick_AndOnlyItsFirstSentence()
    {
        var item = new AttentionItem(AttentionKind.Model, "m", "m", "Failed", "models/m/overview",
            "Cause: CUDA out of memory. Tried to allocate 2 GiB.\nTraceback (most recent call last):\n  File \"serve.py\"");

        Assert.Equal("CUDA out of memory.", AttentionWords.Cause(item));
        Assert.Equal("CUDA out of memory. Tried to allocate 2 GiB.", AttentionWords.Whole(item));
    }

    [Fact]
    public void ANodesCause_IsTheFirstSentenceOfEachReason_AndActivityHasThemWhole()
    {
        var old = BusyFleet().Attention.Single(a => a.Id == "demo-old");

        Assert.Equal("Not synchronized since the master started. Last error: demo-old did not answer.", AttentionWords.Cause(old));
        Assert.EndsWith("Check that the agent runs on the node, then try again.", AttentionWords.Whole(old), StringComparison.Ordinal);
        Assert.False(AttentionWords.IsLong(old));
    }

    [Fact]
    public void ABlockedStart_SaysTheRefusal_AndActivityAddsBothImages()
    {
        var pinned = BusyFleet().Attention.Single(a => a.Kind == AttentionKind.Image);

        Assert.Equal("A start is refused until the recipe image is refreshed.", AttentionWords.Cause(pinned));
        Assert.StartsWith("Pinned sha256:0e1d2c3b4a59…, now sha256:9f8e7d6c5b4a….", AttentionWords.Whole(pinned), StringComparison.Ordinal);
    }

    // ---------- Needs you ----------

    [Fact]
    public void NeedsYou_PrintsEachItemsTitle_ItsCauseWhole_AndItsButtonsUnderIt_InHarmOrder()
    {
        using var ctx = Context();
        var status = BusyFleet();

        var cut = ctx.Render<NeedsYouCard>(p => p.Add(x => x.Items, status.Attention).Add(x => x.Note, "whole fleet"));

        Assert.Equal("whole fleet · most harmful first", cut.Find("[data-testid=needs-you-note]").TextContent);
        Assert.Equal("5", cut.Find("[data-testid=needs-you-count]").TextContent.Trim());
        var items = cut.FindAll("[data-testid=needs-you-list] > li");
        Assert.Equal(
            [$"needs-you-job-{JobId:N}", "needs-you-model-fake-vision", "needs-you-node-demo-old", "needs-you-image-pinned", "needs-you-node-demo-new"],
            items.Select(i => i.GetAttribute("data-testid")!).ToArray());

        var vision = cut.Find("[data-testid=needs-you-model-fake-vision]");
        Assert.StartsWith("fake-vision failed · since ", vision.QuerySelector(".c-t")!.TextContent.Trim(), StringComparison.Ordinal);
        Assert.NotNull(vision.QuerySelector("time[data-fmt=hm]"));
        var cause = cut.Find("[data-testid=needs-you-cause-model-fake-vision]");
        Assert.EndsWith("address already in use.", cause.TextContent, StringComparison.Ordinal); // whole, never cut with "…"
        Assert.Contains("c-nyc-clamp", cause.ClassList); // longer than two lines: clamped to two, and "more" opens Activity
        var more = cut.Find("[data-testid=needs-you-more-model-fake-vision]");
        Assert.True(more.HasAttribute("data-activity-open"));
        Assert.Equal(["Fix", "Logs"], vision.QuerySelectorAll(".c-btns a").Select(a => a.TextContent).ToArray());

        // Clear error is on the failed model only, and only where the page can clear it.
        Assert.Empty(cut.FindAll("[data-testid^=needs-you-clear-]"));
        string? asked = null;
        cut.Render(p => p.Add(x => x.ClearError, (string id) => asked = id));
        Assert.Single(cut.FindAll("[data-testid^=needs-you-clear-]"));
        cut.Find("[data-testid=needs-you-clear-fake-vision]").Click();
        Assert.Equal("fake-vision", asked);

        // A short cause is not clamped and has no "more".
        Assert.Empty(cut.FindAll("[data-testid=needs-you-more-node-demo-old]"));
        Assert.Equal("Recovery is waiting for demo-old to reconcile.", cut.Find($"[data-testid=needs-you-cause-job-{JobId:N}]").TextContent);
    }

    [Fact]
    public void NeedsYou_UnderAScope_CountsTheNodesItems_AcrossTheFleet_AndMarksThem()
    {
        using var ctx = Context();
        var status = BusyFleet();

        var cut = ctx.Render<NeedsYouCard>(p => p.Add(x => x.Items, status.Attention).Add(x => x.NodeId, "demo-dgx").Add(x => x.NodeName, "demo-dgx"));

        Assert.Equal("2 on demo-dgx · 5 across the fleet", cut.Find("[data-testid=needs-you-scoped]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=needs-you-count]")); // the note says the count; a badge would clip it at 1366 px
        Assert.Equal(5, cut.FindAll("[data-testid=needs-you-list] > li").Count); // the fleet's list stays
        Assert.Equal(["needs-you-model-fake-vision", "needs-you-image-pinned"],
            cut.FindAll("li[data-here=true]").Select(li => li.GetAttribute("data-testid")!).ToArray());
        Assert.Equal("on demo-dgx", cut.Find("[data-testid=needs-you-here-model-fake-vision]").TextContent);
    }

    [Fact]
    public void NeedsYou_Calm_IsOneLine_WithTheActivityButton()
    {
        using var ctx = Context();

        var cut = ctx.Render<NeedsYouCard>(p => p.Add(x => x.Items, []));

        Assert.Equal("Nothing needs you · nothing in progress", cut.Find(".c-note").TextContent.Trim());
        Assert.Empty(cut.FindAll("[data-testid=needs-you-list]"));
        Assert.Empty(cut.FindAll(".c-cb"));
        Assert.Empty(cut.FindAll("[data-testid=needs-you-count]")); // no "0" badge: the words say it
        Assert.True(cut.Find("[data-testid=needs-you-activity]").HasAttribute("data-activity-open"));
    }

    [Fact]
    public void InProgress_IsTheLastLine_StartingModelsWithTheirClock_AndAJobInNeedsYouIsNotRepeated()
    {
        var recover = new MaintenanceState($"{ModelJobService.ScenarioRecoveryWindowPrefix}{JobId:N}", MaintenanceJobKinds.Benchmark,
            "serving restoration", Now.AddHours(-1), Now.AddHours(-1), "demo-old", ["fake-archive"]);
        var status = BusyFleet([recover]);
        var snapshot = Snapshot(
            [Model("fake-reasoner", "demo-lab")], [new ModelStatus("fake-reasoner", ModelState.Starting, Since: Now.AddSeconds(-29))], [recover]);

        var feed = ActivityFeed.Build(status, snapshot, new ActivitySources(), Now, Now.Date);

        // Activity's Running keeps the waiting job; Needs you's In progress leaves it out.
        Assert.Contains(feed.Running, e => e.Key == $"pause-recover-{JobId:N}");
        var line = Assert.Single(feed.InProgress);
        Assert.Equal("model-fake-reasoner", line.Key);

        using var ctx = Context();
        var cut = ctx.Render<NeedsYouCard>(p => p.Add(x => x.Items, status.Attention).Add(x => x.InProgress, feed.InProgress).Add(x => x.Now, Now));

        var items = cut.FindAll("[data-testid=needs-you-list] > li");
        Assert.Equal("needs-you-progress-model-fake-reasoner", items[^1].GetAttribute("data-testid"));
        Assert.Equal("In progress · 1", cut.Find("[data-testid=needs-you-progress]").TextContent);
        Assert.Contains("fake-reasoner is starting on demo-lab · 0:29", items[^1].TextContent, StringComparison.Ordinal);
        Assert.Equal("models/fake-reasoner/logs", items[^1].QuerySelector(".c-btns a")!.GetAttribute("href"));
    }

    [Fact]
    public void InProgress_WithNothingThatNeedsYou_FollowsTheOneLineHead()
    {
        using var ctx = Context();
        ActivityEntry download = new("download-demo-dgx", ActivityTone.Run, "download", "demo-dgx: Downloading org/x · 42%");

        var cut = ctx.Render<NeedsYouCard>(p => p.Add(x => x.Items, []).Add(x => x.InProgress, [download]));

        Assert.Equal("Nothing needs you", cut.Find(".c-note").TextContent.Trim());
        Assert.Equal("In progress · 1", cut.Find("[data-testid=needs-you-progress]").TextContent);
    }

    // ---------- Models ----------

    private static ModelTable.Row Ready(string id, double tps, bool samples = true) => new(
        id, id, "var(--ss-series-1)", "demo-dgx · vLLM", "Ready", "state-ready", "ready", false, tps,
        samples ? [tps, tps] : [], 0, 0, 5, null, 18, 0);

    private static readonly ModelTable.Off[] NotRunning =
    [
        new("stop-a", "stop-a", ModelState.Stopped, "demo-pc · vLLM") { Detail = "starts on request · stops after 30 min idle", StartsOnRequest = true },
        new("vision", "vision", ModelState.Failed, "demo-dgx · vLLM"),
        new("pinned", "pinned", ModelState.Stopped, "demo-dgx · SGLang") { ImageChanged = true },
        new("archive", "archive", ModelState.Stopped, "demo-old · vLLM") { PausedHref = $"jobs?job={JobId:N}" },
        new("reasoner", "reasoner", ModelState.Starting, "demo-lab · vLLM") { Since = Now.AddSeconds(-29) },
        new("stop-b", "stop-b", ModelState.Stopped, "demo-dgx · vLLM") { Detail = "Start policy not reported" },
    ];

    [Fact]
    public void Models_HeadCountsEveryModel_AndHasNoRankNumbers()
    {
        using var ctx = Context();

        var cut = ctx.Render<ModelTable>(p => p.Add(x => x.Rows, [Ready("a", 10), Ready("b", 5)]).Add(x => x.NotRunning, NotRunning).Add(x => x.Note, "every node"));

        Assert.Equal("Models", cut.Find("h2").TextContent);
        Assert.Equal("8 · every node", cut.Find(".c-note").TextContent);
        Assert.Empty(cut.FindAll("[data-testid^=model-rank-]"));
        Assert.Equal("Running · 2", cut.Find("[data-testid=model-table-running]").TextContent);
        Assert.Equal("Not running · 6", cut.Find("[data-testid=model-table-off]").TextContent);
        Assert.Single(cut.FindAll("[data-testid=model-table-all]"));
        Assert.Equal(9, cut.FindAll("[data-testid=model-sort] option").Count);
        Assert.Contains("First token", cut.Find("thead").TextContent, StringComparison.Ordinal);
        Assert.Contains("Running · queued", cut.Find("thead").TextContent, StringComparison.Ordinal);
        Assert.Equal("no latency samples", cut.Find("[data-testid=model-ttft-a]").TextContent.Trim());
    }

    [Fact]
    public void Models_FailedStartingPausedAndBlockedRows_AreAlwaysShown_TheOrdinaryStoppedOnesAreClosedAndCounted()
    {
        using var ctx = Context();

        var cut = ctx.Render<ModelTable>(p => p.Add(x => x.Rows, [Ready("a", 10)]).Add(x => x.NotRunning, NotRunning).Add(x => x.Note, "every node"));

        // Shown, in harm order: failed, on its way, paused, start-blocked.
        var shown = cut.FindAll("tbody:not([data-testid=model-table-stopped]) tr[data-testid^=model-off-]").Select(r => r.GetAttribute("data-testid")).ToArray();
        Assert.Equal(["model-off-vision", "model-off-reasoner", "model-off-archive", "model-off-pinned"], shown);

        var section = cut.Find("[data-testid=model-table-stopped]");
        Assert.True(section.HasAttribute("hidden"));
        Assert.Equal(["model-off-stop-a", "model-off-stop-b"], section.QuerySelectorAll("tr").Select(r => r.GetAttribute("data-testid")).ToArray());
        var toggle = cut.Find("[data-testid=model-table-stopped-toggle]");
        Assert.Equal("button", toggle.TagName.ToLowerInvariant());
        Assert.Equal("false", toggle.GetAttribute("aria-expanded"));
        Assert.Equal(section.Id, toggle.GetAttribute("aria-controls"));
        Assert.Equal("2 stopped · 1 start on request", cut.Find("[data-testid=model-table-stopped-count]").TextContent);
        Assert.Contains("Show", toggle.TextContent, StringComparison.Ordinal);

        toggle.Click();

        Assert.False(cut.Find("[data-testid=model-table-stopped]").HasAttribute("hidden"));
        Assert.Equal("true", cut.Find("[data-testid=model-table-stopped-toggle]").GetAttribute("aria-expanded"));
        Assert.Contains("Hide", cut.Find("[data-testid=model-table-stopped-toggle]").TextContent, StringComparison.Ordinal);
        // Each stopped row keeps its link, its policy and Start (the page opens the fit check).
        Assert.Equal("models/stop-a/overview", cut.Find("[data-testid=model-off-stop-a] a.c-name").GetAttribute("href"));
        Assert.Equal("starts on request · stops after 30 min idle", cut.Find("[data-testid=model-off-why-stop-a]").TextContent);
        Assert.Equal("Start policy not reported", cut.Find("[data-testid=model-off-why-stop-b]").TextContent);
        Assert.Equal("dialog", cut.Find("[data-testid=start-stop-a]").GetAttribute("aria-haspopup"));
    }

    [Fact]
    public void Models_StartOfAStoppedRow_RaisesOnStart_ForThePagesFitCheck()
    {
        using var ctx = Context();
        string? started = null;

        var cut = ctx.Render<ModelTable>(p => p.Add(x => x.Rows, []).Add(x => x.NotRunning, NotRunning)
            .Add(x => x.OnStart, (string id) => started = id));
        cut.Find("[data-testid=model-table-stopped-toggle]").Click();
        cut.Find("[data-testid=start-stop-a]").Click();

        Assert.Equal("stop-a", started);
    }

    [Fact]
    public void Models_APausedRow_OffersOpenJob_ABlockedRowTheRecipeImageRefresh_NeitherABareStart_AndAFailedRowNoCause()
    {
        using var ctx = Context();

        var cut = ctx.Render<ModelTable>(p => p.Add(x => x.Rows, []).Add(x => x.NotRunning, NotRunning));

        var archive = cut.Find("[data-testid=model-off-archive]");
        Assert.Equal("Stopped", cut.Find("[data-testid=model-off-state-archive]").TextContent.Trim());
        Assert.Equal("paused, clients get 503", cut.Find("[data-testid=model-off-why-archive]").TextContent);
        Assert.Equal(("Open job", $"jobs?job={JobId:N}"), (cut.Find("[data-testid=model-off-job-archive]").TextContent, cut.Find("[data-testid=model-off-job-archive]").GetAttribute("href")));
        Assert.Empty(archive.QuerySelectorAll("[data-testid^=start-]"));

        var pinned = cut.Find("[data-testid=model-off-pinned]");
        Assert.Equal("start blocked, image refresh required", cut.Find("[data-testid=model-off-why-pinned]").TextContent);
        var refresh = cut.Find("[data-testid=model-off-refresh-pinned]");
        Assert.Equal(("Refresh the recipe image", "models/pinned/overview"), (refresh.TextContent, refresh.GetAttribute("href"))); // confirmed on the model's page
        Assert.Empty(pinned.QuerySelectorAll("[data-testid^=start-]"));

        // The failed row: its state word and Fix; the cause is told once, in Needs you.
        var vision = cut.Find("[data-testid=model-off-vision]");
        Assert.Empty(vision.QuerySelectorAll("[data-testid=model-off-why-vision]"));
        Assert.Equal("Fix", cut.Find("[data-testid=model-off-fix-vision]").TextContent);
    }

    [Fact]
    public void Models_RowsKeepTheirOrderBetweenRefreshes_UntilSortAgain_ANewOneTakesItsSortedPlace_AGoneOneLeaves()
    {
        using var ctx = Context();
        string[] Order(IRenderedComponent<ModelTable> c) => [.. c.FindAll("tr[data-testid^=model-row-]").Select(r => r.GetAttribute("data-testid")!["model-row-".Length..])];

        var cut = ctx.Render<ModelTable>(p => p.Add(x => x.Rows, [Ready("a", 10), Ready("b", 5)]));
        Assert.Equal(["a", "b"], Order(cut));

        // b got faster: it keeps its place.
        cut.Render(p => p.Add(x => x.Rows, [Ready("a", 10), Ready("b", 20)]));
        Assert.Equal(["a", "b"], Order(cut));

        // A new model takes its sorted place among the kept rows (fastest first: 7 goes before b's old place? b is
        // compared by its speed now, 20, so 7 goes after a and b).
        cut.Render(p => p.Add(x => x.Rows, [Ready("a", 10), Ready("b", 20), Ready("c", 12)]));
        Assert.Equal(["c", "a", "b"], Order(cut));

        // A gone one leaves.
        cut.Render(p => p.Add(x => x.Rows, [Ready("b", 20), Ready("c", 12)]));
        Assert.Equal(["c", "b"], Order(cut));

        // Sort again puts them back in the chosen order.
        cut.Find("[data-testid=model-sort-again]").Click();
        Assert.Equal(["b", "c"], Order(cut));

        // A sort change re-sorts too.
        cut.Find("[data-testid=model-sort]").Change("name");
        Assert.Equal(["b", "c"], Order(cut));
        cut.Find("[data-testid=model-sort]").Change("tps-asc");
        Assert.Equal(["c", "b"], Order(cut));
    }

    [Fact]
    public void Models_AColourDot_OnlyForAModelDrawnInTheChart()
    {
        using var ctx = Context();

        var byDefault = ctx.Render<ModelTable>(p => p.Add(x => x.Rows, [Ready("a", 10), Ready("quiet", 0, samples: false)]).Add(x => x.NotRunning, NotRunning));
        Assert.Equal(["model-dot-a"], byDefault.FindAll("[data-testid^=model-dot-]").Select(d => d.GetAttribute("data-testid")).ToArray());

        var given = ctx.Render<ModelTable>(p => p.Add(x => x.Rows, [Ready("a", 10), Ready("quiet", 0, samples: false)]).Add(x => x.NotRunning, NotRunning)
            .Add(x => x.Charted, ["quiet"]));
        Assert.Equal(["model-dot-quiet"], given.FindAll("[data-testid^=model-dot-]").Select(d => d.GetAttribute("data-testid")).ToArray());
    }

    // ---------- Nodes ----------

    [Fact]
    public void Nodes_ANodeWithNoReading_IsOneLine_NameStateAndItsButton()
    {
        using var ctx = Context();
        NodeTable.Line[] lines =
        [
            new(new NodeGroupView { Id = "demo-old", Name = "demo-old", State = NodeState.Offline, LastContact = Now.AddMinutes(-3), Reasons = ["Not synchronized since the master started."] }),
            new(new NodeGroupView { Id = "demo-new", Name = "demo-new", State = NodeState.PendingApproval }) { Pending = true },
        ];

        var cut = ctx.Render<NodeTable>(p => p.Add(x => x.Lines, lines));

        foreach (var (key, button) in new[] { ("demo-old", "Open node"), ("demo-new", "Review") })
        {
            var row = cut.Find($"[data-testid=node-group-{key}]");
            Assert.Equal("true", row.GetAttribute("data-short"));
            var cell = Assert.Single(row.QuerySelectorAll("td"));
            Assert.Equal("5", cell.GetAttribute("colspan"));
            Assert.Equal(button, cut.Find($"[data-testid=node-group-open-{key}]").TextContent);
            Assert.Equal($"nodes/{key}", cut.Find($"[data-testid=node-group-open-{key}]").GetAttribute("href"));
            Assert.DoesNotContain(UiFormat.Missing, row.TextContent, StringComparison.Ordinal);
            Assert.DoesNotContain("last known", row.TextContent, StringComparison.Ordinal);
            Assert.DoesNotContain("Not synchronized", row.TextContent, StringComparison.Ordinal); // the cause is in Needs you
        }
    }

    [Fact]
    public void Nodes_TheMemoryBar_FillsWithWhatItsNumberSays_FreeForANewModel()
    {
        using var ctx = Context();
        NodeTable.Line[] lines =
        [
            new(new NodeGroupView { Id = "dgx", Name = "dgx", State = NodeState.Online, TotalGiB = 128, AvailableGiB = 56, ModelsGiB = 60, ReserveGiB = 8 }),
            new(new NodeGroupView
            {
                Id = "pc", Name = "pc", State = NodeState.Online, TotalGiB = 64, AvailableGiB = 64,
                Gpus = [new GpuHeadroom(0, "gpu-0", null, 24, 19.5, 4, 8)],
            }),
        ];

        var cut = ctx.Render<NodeTable>(p => p.Add(x => x.Lines, lines));

        // 56 free − 8 reserve = 48 of 128: the bar is 37.5 % full, and the number beside it is 48.0.
        Assert.Equal("48.0", cut.Find("[data-testid=node-dgx-memory-admittable]").TextContent);
        var fill = Assert.Single(cut.FindAll("[data-testid=node-dgx-memory-bar-track] > i"));
        Assert.Equal("width:37.5%", fill.GetAttribute("style"));
        // A GPU: 19.5 − 8 = 11.5 of 24.
        Assert.Equal("11.5", cut.Find("[data-testid=node-pc-memory-gpu-0-admittable]").TextContent);
        Assert.Equal("width:47.92%", Assert.Single(cut.FindAll("[data-testid=node-pc-memory-gpu-0-track] > i")).GetAttribute("style"));
    }
}
