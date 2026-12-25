using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.Orchestration.Recovery;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Layout;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The shell's panels as components (redesign changes.md shell items 2, 3, 8 and 9): the Activity button and its count,
/// the Activity panel's three sections with each kind of attention item and its buttons, and Find's groups and
/// addresses. What opens and closes them is the browser's work (js/shell.js; tools/ui-check/keys.py checks it in a
/// browser); these tests check what is drawn and where each link leads.
/// </summary>
public sealed class ShellPanelsTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;
    private static readonly Guid GameBuild = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");

    private sealed class FakeNodeStatusCache(params NodeLiveStatus[] nodes) : INodeStatusCache
    {
        public long Version => 1;

        public IReadOnlyList<NodeLiveStatus> ListNodes() => nodes;

        public NodeLiveStatus? GetNode(string nodeId) => nodes.FirstOrDefault(n => n.NodeId == nodeId);

        public NodeModelRuntime? GetRuntime(string modelId) => null;

        public IReadOnlyList<NodeModelRuntime> ListRuntimes(string? nodeId = null) => [];

        public ServedModelRoute? ResolveServedName(string servedName) => null;

        public Task RefreshModelAsync(string modelId, CancellationToken ct = default) => Task.CompletedTask;

        public Task RefreshNodeAsync(string nodeId, CancellationToken ct = default) => Task.CompletedTask;
    }

    private static ModelDefinition Model(string id, string? node, string? servedName = null) => new()
    {
        Id = id,
        ServedName = servedName ?? id,
        ModelPath = "checkpoint",
        MemoryBudgetGiB = 8,
        Placement = node is null ? null : new ModelPlacement(node, null),
    };

    private static NodeLiveStatus Live(string id, NodeState state, params string[] reasons) => new()
    {
        NodeId = id,
        NodeUid = id + "-uid",
        DisplayName = id,
        State = state,
        Reasons = reasons,
        LastContact = Now,
    };

    private static NodeRecord Record(string id, bool approved = true) => ListOnlyNodeRegistry.Node(id) with { DisplayName = id, Approved = approved };

    private static ScenarioJob JobNeedingRecovery() =>
        new(GameBuild, new ScenarioPlan([Guid.NewGuid()], ["coder-30b"], [8192], 3, PresetProtocol: false), [], Now.AddDays(-1),
            Evaluation: "Failed", Restoration: JobRecovery.RecoveryRequired, NodeId: "node-a",
            Roster: new ScenarioRoster([], [], ["planner-3b"], ["planner-3b"]), RecoveryNote: "planner-3b did not return to Ready within 300 s",
            SuiteName: "Game build suite");

    /// <summary>The design's sample fleet: 3 of 6 Ready, one failed, one starting; node-b Degraded, node-d waiting; one job to recover.</summary>
    private static BunitContext SampleFleet(ActivitySources? sources = null)
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("example-8b", ModelState.Ready));
        runtime.SetStatus(new("coder-30b", ModelState.Ready));
        runtime.SetStatus(new("planner-3b", ModelState.Starting, Since: Now.AddSeconds(-102)));
        runtime.SetStatus(new("embed-small", ModelState.Ready));
        runtime.SetStatus(new("vision-12b", ModelState.Failed, Error: "Cause: CUDA out of memory on GPU 1\nTraceback (most recent call last):\n  File \"serve.py\""));
        runtime.SetStatus(new("chat-4b-mlx", ModelState.Stopped));
        var ctx = Context(
            [
                Model("example-8b", "node-a", "example-8b-instruct"), Model("coder-30b", "node-a", "example-coder-30b"),
                Model("planner-3b", "node-a", "example-planner-3b"), Model("embed-small", "node-b", "example-embed-small"),
                Model("vision-12b", "node-b", "example-vision-12b"), Model("chat-4b-mlx", "node-c", "example-4b-mlx"),
            ],
            runtime,
            new FakeNodeStatusCache(Live("node-a", NodeState.Online), Live("node-b", NodeState.Degraded, "agent outdated (0.9.2, master 0.9.4)"), Live("node-c", NodeState.Online)),
            new ListOnlyNodeRegistry(Record("node-a"), Record("node-b"), Record("node-c"), Record("node-d", approved: false)));
        ctx.Services.AddSingleton(new JobRecoveryWatch(_ => Task.FromResult<IReadOnlyList<ScenarioJob>>([JobNeedingRecovery()]), _ => false));
        ctx.Services.AddSingleton(sources ?? new ActivitySources());
        return ctx;
    }

    private static BunitContext Context(IReadOnlyList<ModelDefinition> models, FakeModelRuntime? runtime = null, INodeStatusCache? cache = null,
        INodeRegistry? registry = null)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelRegistry>(new FakeModelRegistry([.. models]));
        ctx.Services.AddSingleton<IModelRuntime>(runtime ?? new FakeModelRuntime());
        ctx.Services.AddScoped<LiveDataService>();
        if (cache is not null)
        {
            ctx.Services.AddSingleton(cache);
        }

        if (registry is not null)
        {
            ctx.Services.AddSingleton(registry);
        }

        return ctx;
    }

    private static string Words(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    // ---------- The Activity button ----------

    [Fact]
    public async Task TheButton_CarriesTheCount_AndIsTheHookThatOpensThePanel()
    {
        await using var ctx = SampleFleet();

        var cut = ctx.Render<ActivityButton>();

        // The saved jobs are read off the render thread, so the job joins the count a moment after the first render.
        cut.WaitForAssertion(() => Assert.Equal("4", cut.Find("[data-testid=activity-count]").TextContent));
        var button = cut.Find("button");
        Assert.Equal("c-ui c-btn c-btn--ghost c-btn--icon c-actbtn", button.GetAttribute("class"));
        Assert.True(button.HasAttribute("data-activity-open"));
        Assert.Equal("activity", button.GetAttribute("data-tour"));
        Assert.Equal("dialog", button.GetAttribute("aria-haspopup"));
        Assert.Equal("Activity: 4 need you, 1 running", button.GetAttribute("aria-label"));
        Assert.Equal("4 need you", cut.Find(".c-lbl").TextContent);
        Assert.Equal("c-dot c-bad", cut.Find("[data-testid=activity-count]").GetAttribute("class")); // a failed model: the failed colour
        Assert.Equal("true", cut.Find("[data-testid=activity-count]").GetAttribute("aria-hidden")); // the label already says the number
    }

    [Fact]
    public async Task WithNothingToAttendTo_ThereIsNoCount_AndTheLabelSaysSo()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("example-8b", ModelState.Ready));
        await using var ctx = Context([Model("example-8b", null)], runtime);

        var cut = ctx.Render<ActivityButton>();

        cut.WaitForAssertion(() => Assert.Equal("Nothing needs you", cut.Find(".c-lbl").TextContent));
        Assert.Empty(cut.FindAll(".c-dot"));
        Assert.Equal("Activity: nothing needs you, nothing running", cut.Find("button").GetAttribute("aria-label"));
        Assert.Contains("c-calm", cut.Find("button").ClassList);
    }

    [Fact]
    public async Task OneWarning_IsOneNeedsYou_InTheBusyColour()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("example-8b", ModelState.Ready));
        await using var ctx = Context([Model("example-8b", "node-a")], runtime,
            new FakeNodeStatusCache(Live("node-a", NodeState.Degraded, "agent outdated")), new ListOnlyNodeRegistry(Record("node-a")));

        var cut = ctx.Render<ActivityButton>();

        cut.WaitForAssertion(() => Assert.Equal("1 needs you", cut.Find(".c-lbl").TextContent));
        Assert.Equal("c-dot", cut.Find("[data-testid=activity-count]").GetAttribute("class"));
        Assert.Equal("1", cut.Find("[data-testid=activity-count]").TextContent);
        Assert.Contains("c-warn", cut.Find("button").ClassList); // the label follows the count's colour
    }

    // ---------- The Activity panel ----------

    [Fact]
    public async Task ThePanel_IsALabelledDialog_ClosedUntilTheScriptOpensIt()
    {
        await using var ctx = SampleFleet();

        var cut = ctx.Render<ActivityPanel>();

        cut.WaitForElement("#activity-needs");
        var panel = cut.Find("aside[data-activity]");
        Assert.Equal("c-ui c-drawer c-activity", panel.GetAttribute("class"));
        Assert.Equal("activity", panel.GetAttribute("id"));
        Assert.Equal("dialog", panel.GetAttribute("role"));
        Assert.Equal("true", panel.GetAttribute("aria-modal"));
        Assert.Equal("true", panel.GetAttribute("aria-hidden"));
        Assert.Equal("Activity", cut.Find($"#{panel.GetAttribute("aria-labelledby")}").TextContent);
        Assert.Equal("Close Activity", cut.Find("[data-activity-close]").GetAttribute("aria-label"));
        Assert.NotNull(cut.Find("[data-activity-scrim]"));
    }

    [Fact]
    public async Task NeedsYou_NamesEachItemWithItsCauseAndItsButtons()
    {
        await using var ctx = SampleFleet();

        var cut = ctx.Render<ActivityPanel>();

        cut.WaitForAssertion(() => Assert.Equal("Needs you · 4", Words(cut.Find("#activity-needs").TextContent)));
        var items = cut.FindAll("[data-testid=activity-needs] .c-act-item");
        Assert.Equal(4, items.Count);
        // In Needs you's harm order (phase 9): the job, the failed model, the degraded node, the node waiting for approval.
        Assert.Equal([$"activity-item-job-{GameBuild:N}", "activity-item-model-vision-12b", "activity-item-node-node-b", "activity-item-node-node-d"],
            items.Select(i => i.GetAttribute("data-testid")!).ToArray());

        // A failed model: the sentence of AttentionWords, the cause in one line (never the dump), Fix and Logs.
        var model = cut.Find("[data-testid=activity-item-model-vision-12b]");
        Assert.Contains("c-bad", model.ClassList);
        Assert.Equal("example-vision-12b failed", model.QuerySelector(".c-what")!.TextContent);
        Assert.Equal("CUDA out of memory on GPU 1", model.QuerySelector(".c-why")!.TextContent);
        Assert.Equal([("Fix", "models/vision-12b/overview"), ("Logs", "models/vision-12b/logs")],
            model.QuerySelectorAll(".c-btns a").Select(a => (a.TextContent, a.GetAttribute("href")!)).ToArray());

        // A degraded node: a warning, with the node's own reasons.
        var node = cut.Find("[data-testid=activity-item-node-node-b]");
        Assert.Contains("c-warn", node.ClassList);
        Assert.Equal("node-b is Degraded", node.QuerySelector(".c-what")!.TextContent);
        Assert.Equal("agent outdated (0.9.2, master 0.9.4).", node.QuerySelector(".c-why")!.TextContent);
        Assert.Equal([("Open node", "nodes/node-b")], node.QuerySelectorAll(".c-btns a").Select(a => (a.TextContent, a.GetAttribute("href")!)).ToArray());

        // A node waiting for approval.
        var pending = cut.Find("[data-testid=activity-item-node-node-d]");
        Assert.Equal("node-d waits for approval", pending.QuerySelector(".c-what")!.TextContent);
        Assert.Equal([("Review", "nodes/node-d")], pending.QuerySelectorAll(".c-btns a").Select(a => (a.TextContent, a.GetAttribute("href")!)).ToArray());

        // A job that needs recovery opens its Evidence Board.
        var job = cut.Find($"[data-testid=activity-item-job-{GameBuild:N}]");
        Assert.Contains("c-bad", job.ClassList);
        Assert.EndsWith(" needs recovery", job.QuerySelector(".c-what")!.TextContent, StringComparison.Ordinal);
        Assert.Equal("planner-3b did not return to Ready within 300 s", job.QuerySelector(".c-why")!.TextContent);
        Assert.Equal([("Open job", $"jobs?job={GameBuild:N}")], job.QuerySelectorAll(".c-btns a").Select(a => (a.TextContent, a.GetAttribute("href")!)).ToArray());

        // Every item says the same as AttentionWords, which the Overview's "Needs you" card uses too.
        Assert.All(items, i => Assert.NotNull(i.QuerySelector("svg.icon")));
    }

    [Fact]
    public async Task Running_ListsJobsWithProgress_AndTheStartingModelWithItsClock()
    {
        var job = new JobSnapshot("j-b", JobKind.Benchmark, "embed-small", Now.AddMinutes(-6), Now.AddMinutes(9), "Benchmarking: N=8, run 2 of 3",
            7, 15, null, 0, 0, [], null, false, NodeId: "node-b");
        await using var ctx = SampleFleet(new ActivitySources { Jobs = [job] });

        var cut = ctx.Render<ActivityPanel>();

        cut.WaitForAssertion(() => Assert.Equal("Running · 2", Words(cut.Find("#activity-running").TextContent)));
        var line = cut.Find("[data-testid=activity-entry-job-j-b]");
        Assert.Contains("c-run", line.ClassList);
        Assert.Equal("Benchmark of example-embed-small on node-b", Words(line.QuerySelector(".c-what")!.TextContent));
        Assert.StartsWith("Benchmarking: N=8, run 2 of 3 · ", line.QuerySelector(".c-meta")!.TextContent, StringComparison.Ordinal);
        var bar = line.QuerySelector(".c-progress")!;
        Assert.Equal("progressbar", bar.GetAttribute("role"));
        Assert.Equal("47", bar.GetAttribute("aria-valuenow"));
        Assert.Equal("width:47%", bar.QuerySelector("i")!.GetAttribute("style"));
        Assert.Equal("models/embed-small/benchmark", line.QuerySelector(".c-btns a")!.GetAttribute("href"));

        var starting = cut.Find("[data-testid=activity-entry-model-planner-3b]");
        Assert.Equal("example-planner-3b is starting on node-a", Words(starting.QuerySelector(".c-what")!.TextContent));
        Assert.Matches(@"^\d+:\d\d elapsed$", starting.QuerySelector(".c-meta")!.TextContent);
        Assert.Equal("models/planner-3b/logs", starting.QuerySelector(".c-btns a")!.GetAttribute("href"));
    }

    [Fact]
    public async Task FinishedToday_ListsTheBackup_WithItsTimeForTheViewersClock()
    {
        var at = DateTimeOffset.UtcNow;
        var backup = new BackupRunResult(at, true, "mirbadllm-backup-node-a.json", 2_516_582, HasSecrets: false, Pruned: 0, Error: null);
        await using var ctx = SampleFleet(new ActivitySources { LastBackup = backup });

        var cut = ctx.Render<ActivityPanel>();

        var line = cut.WaitForElement("[data-testid=activity-entry-backup]");
        Assert.Contains("c-ok", line.ClassList);
        Assert.StartsWith("Backup succeeded at ", Words(line.QuerySelector(".c-what")!.TextContent), StringComparison.Ordinal);
        var time = line.QuerySelector("time")!;
        Assert.Equal(UiFormat.IsoUtc(at), time.GetAttribute("datetime"));
        Assert.Equal("hm", time.GetAttribute("data-fmt")); // js/shell.js prints it in the viewer's time
        Assert.StartsWith("mirbadllm-backup-node-a.json · ", line.QuerySelector(".c-meta")!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnEmptySection_SaysSoInOneLine()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("example-8b", ModelState.Ready));
        await using var ctx = Context([Model("example-8b", null)], runtime);

        var cut = ctx.Render<ActivityPanel>();

        cut.WaitForAssertion(() => Assert.Equal("Needs you · 0", Words(cut.Find("#activity-needs").TextContent)));
        Assert.Equal("Nothing needs you.", cut.Find("[data-testid=activity-needs] .c-act-none").TextContent);
        Assert.Equal("Nothing is running.", cut.Find("[data-testid=activity-running] .c-act-none").TextContent);
        Assert.Equal("Nothing finished today.", cut.Find("[data-testid=activity-finished] .c-act-none").TextContent);
        Assert.Empty(cut.FindAll(".c-act-item"));
    }

    // ---------- Find ----------

    [Fact]
    public async Task Find_IsAModalDialog_WhoseInputOwnsTheList()
    {
        await using var ctx = SampleFleet();

        var cut = ctx.Render<FindPalette>();

        cut.WaitForElement("[data-find-in=nodes]");
        var root = cut.Find("[data-find]");
        Assert.Equal("c-ui c-palette", root.GetAttribute("class"));
        Assert.Equal("dialog", root.GetAttribute("role"));
        Assert.Equal("true", root.GetAttribute("aria-modal"));
        Assert.Equal("Find", root.GetAttribute("aria-label"));
        var input = cut.Find("[data-find-input]");
        Assert.Equal("combobox", input.GetAttribute("role"));
        Assert.Equal("find-list", input.GetAttribute("aria-controls"));
        Assert.Equal("listbox", cut.Find("#find-list").GetAttribute("role"));
        Assert.All(cut.FindAll("#find-list [role=option]"), o =>
        {
            Assert.False(string.IsNullOrEmpty(o.GetAttribute("id"))); // the input names the current line by id
            Assert.Equal("-1", o.GetAttribute("tabindex")); // the focus stays in the input
            Assert.False(string.IsNullOrEmpty(o.GetAttribute("data-find-words")));
        });
        Assert.Equal(["Go to", "Models", "Nodes", "Actions"], cut.FindAll("#find-list li.c-h").Select(h => h.TextContent).ToArray());
        Assert.True(cut.Find("[data-find-none]").HasAttribute("hidden")); // "no match" shows only when the script finds none
        Assert.Contains("Nothing matches", cut.Find("[data-find-none]").TextContent, StringComparison.Ordinal);
        Assert.Equal(["models", "nodes"], cut.FindAll("[data-find-none] a").Select(a => a.GetAttribute("href")!).ToArray()); // the next step
    }

    [Fact]
    public async Task Find_ListsEveryPageOfTheMenu_SaidAsGoalAndPage()
    {
        await using var ctx = SampleFleet();

        var cut = ctx.Render<FindPalette>();

        cut.WaitForElement("[data-find-in=go]");
        var lines = cut.FindAll("[data-find-in=go] [role=option]").Select(a => (Label: Own(a), Href: a.GetAttribute("href")!)).ToList();
        foreach (var goal in NavMap.Goals.Where(g => g != NavMap.Development)) // the sample of the parts exists in Development only
        {
            foreach (var item in goal.Items)
            {
                Assert.Contains(($"{goal.Label} › {item.Label}", item.Href), lines);
            }
        }

        Assert.Contains(("Serve › Models", "models"), lines);
        Assert.Contains(("Operate › Restore", "restore"), lines);
        Assert.DoesNotContain(lines, l => l.Href == "dev/kit");
        Assert.Equal(lines.Count, lines.Select(l => l.Href).Distinct().Count());
        Assert.All(lines, l => Assert.True(NavMap.Find(l.Href).Found, $"{l.Href} is not a route of the product"));
    }

    [Fact]
    public async Task Find_ListsModelsAndNodes_WithStateAndTheirOwnAddresses()
    {
        await using var ctx = SampleFleet();

        var cut = ctx.Render<FindPalette>();

        cut.WaitForElement("[data-find-in=nodes]");
        var models = cut.FindAll("[data-find-in=models] [role=option]");
        Assert.Equal(6, models.Count);
        var failed = cut.Find("[data-testid=find-model-vision-12b]");
        Assert.Equal("vision-12b · example-vision-12b", Own(failed));
        Assert.Equal("Failed · node-b", failed.QuerySelector(".c-k")!.TextContent);
        Assert.Equal(ObjectLinks.Model("vision-12b"), failed.GetAttribute("href"));
        Assert.Equal("Starting · node-a", cut.Find("[data-testid=find-model-planner-3b] .c-k").TextContent);
        Assert.Contains("example-vision-12b", failed.GetAttribute("data-find-words"), StringComparison.Ordinal);
        Assert.Contains("failed", failed.GetAttribute("data-find-words"), StringComparison.Ordinal);

        // Nodes, the one waiting for approval included, each with its state.
        Assert.Equal(
            [("node-a", "Online", "nodes/node-a"), ("node-b", "Degraded", "nodes/node-b"), ("node-c", "Online", "nodes/node-c"), ("node-d", "Pending approval", "nodes/node-d")],
            cut.FindAll("[data-find-in=nodes] [role=option]").Select(a => (Own(a), a.QuerySelector(".c-k")!.TextContent, a.GetAttribute("href")!)).ToArray());
    }

    [Fact]
    public async Task Find_OffersTheActionsTheProductHas_AndOnAModelsPagesThatModelsOwn()
    {
        await using var ctx = SampleFleet();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("models/example-8b/logs");

        var cut = ctx.Render<FindPalette>();

        cut.WaitForElement("[data-find-in=actions]");
        Assert.Equal(
            [
                ("Add a model", "models/new", "A"),
                ("Install a model from a recipe", "models/install", ""),
                ("Run a scenario suite", "benchmark-jobs", ""),
                ("Create an API key", "access/keys", ""),
                ("Add a user", "access/users", ""),
                ("Back up now", "backup", ""),
                ("Restore from a backup file", "restore", ""),
                ("Benchmark example-8b-instruct", "models/example-8b/benchmark", "B"),
                ("Tune example-8b-instruct", "models/example-8b/tune", "T"),
                ("Chat with example-8b-instruct", "chat?model=example-8b-instruct", ""),
            ],
            cut.FindAll("[data-find-in=actions] [role=option]").Select(a => (Own(a), a.GetAttribute("href")!, a.QuerySelector(".c-k")!.TextContent)).ToArray());

        // On another page the model's actions are gone; the layout keeps the component, so it follows the address.
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("nodes");
        cut.WaitForAssertion(() => Assert.Equal(7, cut.FindAll("[data-find-in=actions] [role=option]").Count));
    }

    [Fact]
    public async Task Find_OffersNoChatWithAModelThatIsNotReady()
    {
        await using var ctx = SampleFleet();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("models/vision-12b/overview");

        var cut = ctx.Render<FindPalette>();

        cut.WaitForElement("[data-find-in=actions]");
        var labels = cut.FindAll("[data-find-in=actions] [role=option]").Select(Own).ToList();
        Assert.Contains("Benchmark example-vision-12b", labels);
        Assert.DoesNotContain(labels, l => l.StartsWith("Chat with", StringComparison.Ordinal)); // the Playground lists Ready models only
    }

    [Fact]
    public void FindIndex_IncludesTheSampleOfThePartsOnlyInDevelopment()
    {
        var snapshot = new LiveSnapshot(Now, LiveNeeds.Models | LiveNeeds.Statuses, [], new Dictionary<string, ModelStatus>(), null,
            new Dictionary<string, ModelKpis>(), null, null, null);

        var production = FindIndex.Build(FleetStatus.Empty, snapshot, NavMap.Find("/"), development: false, _ => true);
        var development = FindIndex.Build(FleetStatus.Empty, snapshot, NavMap.Find("/"), development: true, _ => true);

        Assert.DoesNotContain(production.Single(g => g.Key == "go").Items, i => i.Href == "dev/kit");
        Assert.Contains(development.Single(g => g.Key == "go").Items, i => i.Href == "dev/kit");
        Assert.Equal(["go", "actions"], production.Select(g => g.Key).ToArray()); // no models and no nodes: those groups are left out
    }

    /// <summary>A line's own words, without the note at its right.</summary>
    private static string Own(AngleSharp.Dom.IElement option) =>
        string.Concat(option.ChildNodes.Where(n => n.NodeType == AngleSharp.Dom.NodeType.Text).Select(n => n.TextContent)).Trim();
}
