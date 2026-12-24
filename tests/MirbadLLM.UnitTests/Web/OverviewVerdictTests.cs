using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Layout;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The Overview's verdict (phase 9 common changes 2 to 5 and 8, r4 fix 1): its three levels and their words, the count
/// sentence, the one node sentence, the telemetry label, the scoped "Showing …" line, and the maintenance notice that
/// is the verdict's first line on the Overview while the banner is drawn on every other page.
/// </summary>
public sealed class OverviewVerdictTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);

    // ---------- the busy fleet of the design (r3-fable.md section 3), cut to what the verdict reads ----------

    /// <summary>18 models: 4 Ready, 1 failed, 1 starting, 12 stopped, of them fake-archive paused and pinned blocked.</summary>
    private static (LiveSnapshot Snapshot, FleetStatus Fleet) Busy(bool paused = true)
    {
        List<ModelDefinition> models = [];
        List<ModelStatus> statuses = [];
        void Add(string id, string node, ModelState state, ImageChange? image = null)
        {
            models.Add(Model(id, node));
            statuses.Add(new ModelStatus(id, state) { ImageChanged = image });
        }

        Add("fake-coder", "dgx", ModelState.Ready);
        Add("fake-chat-small", "pc", ModelState.Ready);
        Add("fake-assistant", "pc", ModelState.Ready);
        Add("fake-chat-large", "dgx", ModelState.Ready);
        Add("fake-vision", "dgx", ModelState.Failed);
        Add("fake-reasoner", "lab", ModelState.Starting);
        Add("fake-archive", "old", ModelState.Stopped);
        Add("qwen3-8b-pinned", "dgx", ModelState.Stopped, new ImageChange("sha256:0e1d", "sha256:9f8e"));
        for (int i = 0; i < 9; i++)
        {
            Add($"stopped-{i}", i < 5 ? "pc" : "dgx", ModelState.Stopped);
        }

        Add("stopped-mac", "mac", ModelState.Stopped);

        IReadOnlyList<MaintenanceState> windows = paused
            ? [new MaintenanceState(ModelJobService.ScenarioRecoveryWindowPrefix + "job", MaintenanceJobKinds.Benchmark, "fake-archive", Now.AddMinutes(-30), Now.AddMinutes(30), "old", ["fake-archive"])]
            : [];
        var snapshot = new LiveSnapshot(Now, LiveNeeds.Models | LiveNeeds.Statuses, models, statuses.ToDictionary(s => s.Id, StringComparer.Ordinal), null,
            new Dictionary<string, ModelKpis>(), null, windows.Count > 0 ? windows[0] : null, null, windows);
        List<Nodes.NodeRow> nodes = [Node("dgx", NodeState.Online), Node("lab", NodeState.Online), Node("mac", NodeState.Online), Node("pc", NodeState.Online),
            Node("old", NodeState.Offline), Node("new", NodeState.PendingApproval)];

        return (snapshot, FleetStatus.Build(snapshot, nodes, [], null));
    }

    /// <summary>The calm fleet: two nodes online, four models Ready, nothing else.</summary>
    private static (LiveSnapshot Snapshot, FleetStatus Fleet) Calm()
    {
        ModelDefinition[] models = [Model("a", "dgx"), Model("b", "dgx"), Model("c", "pc"), Model("d", "pc")];
        var snapshot = new LiveSnapshot(Now, LiveNeeds.Models | LiveNeeds.Statuses, models,
            models.ToDictionary(m => m.Id, m => new ModelStatus(m.Id, ModelState.Ready), StringComparer.Ordinal), null,
            new Dictionary<string, ModelKpis>(), null, null, null);
        return (snapshot, FleetStatus.Build(snapshot, [Node("dgx", NodeState.Online), Node("pc", NodeState.Online)], [], null));
    }

    private static ModelDefinition Model(string id, string node) => new()
    {
        Id = id, ServedName = id, ModelPath = "checkpoint", MemoryBudgetGiB = 8, Placement = new ModelPlacement(node, null),
    };

    private static Nodes.NodeRow Node(string id, NodeState state) => new() { Id = id, Name = $"demo-{id}", State = state, Reasons = [] };

    private static string Words(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    // ---------- the words ----------

    [Fact]
    public void TheLevel_IsRedWhileAWindowIsOpen_AmberWhileSomethingNeedsYou_GreenOtherwise()
    {
        var (busy, busyFleet) = Busy();
        Assert.Equal(VerdictLevel.Interrupted, VerdictWords.Level(busyFleet, busy.Windows));
        Assert.Equal("Serving interrupted", VerdictWords.Heading(VerdictLevel.Interrupted, busyFleet));

        var (open, openFleet) = Busy(paused: false);
        Assert.Equal(VerdictLevel.NeedsYou, VerdictWords.Level(openFleet, open.Windows));
        // The failed model, the blocked start, the offline node and the node that waits for approval.
        Assert.Equal("4 need you", VerdictWords.Heading(VerdictLevel.NeedsYou, openFleet));

        var (calm, calmFleet) = Calm();
        Assert.Equal(VerdictLevel.Calm, VerdictWords.Level(calmFleet, calm.Windows));
        Assert.Equal("All 4 models Ready", VerdictWords.Heading(VerdictLevel.Calm, calmFleet));

        // Not read: the counts say nothing, so the verdict does not say green.
        Assert.Equal(VerdictLevel.Unknown, VerdictWords.Level(FleetStatus.Empty, []));
    }

    [Theory]
    [InlineData(4, 0, 0, "All 4 models Ready")]
    [InlineData(1, 0, 0, "1 model Ready")]
    [InlineData(3, 1, 0, "3 of 4 models Ready")]
    [InlineData(0, 0, 5, "No model is running")]
    [InlineData(0, 0, 0, "No models yet")]
    [InlineData(4, 0, 12, "All 4 models Ready")]
    public void GreensWords_CountTheModelsThatShouldRun(int ready, int starting, int stopped, string words) =>
        Assert.Equal(words, VerdictWords.CalmHeading(new ModelCounts(ready, starting, 0, 0, stopped, 0)));

    [Fact]
    public void TheCountSentence_NamesEachState_AndPausedAndBlockedInsideTheStoppedCount()
    {
        var (snapshot, fleet) = Busy();

        var (paused, blocked) = VerdictWords.StoppedHeld(snapshot);

        Assert.Equal((1, 1), (paused, blocked));
        Assert.Equal("4 Ready · 1 failed · 1 starting · 12 stopped (1 paused, 1 start blocked)", VerdictWords.CountSentence(fleet.Models, paused, blocked));
        // The parts add up to the top bar's "Ready 4 / 18".
        Assert.Equal(18, fleet.Models.Total);
        Assert.Equal("2 Ready · 3 stopped", VerdictWords.CountSentence(new ModelCounts(2, 0, 0, 0, 3, 0), 0, 0));
        Assert.Equal("0 Ready · 1 not reported", VerdictWords.CountSentence(new ModelCounts(0, 0, 0, 0, 0, 1), 0, 0));
    }

    [Fact]
    public void TheNodeSentence_IsOneSentence_AndTelemetryCoverageIsALabelOfItsOwn()
    {
        var (_, busy) = Busy();
        Assert.Equal("4 online · 1 offline · 1 awaiting approval", VerdictWords.NodeSentence(busy));
        Assert.Equal("Nodes: 4 online · 1 offline · 1 awaiting approval", VerdictWords.NodeLine(busy));

        var (_, calm) = Calm();
        Assert.Equal("2 online", VerdictWords.NodeSentence(calm));
        Assert.Equal("2 nodes online", VerdictWords.NodeLine(calm));
        Assert.Equal("Nodes not read", VerdictWords.NodeSentence(FleetStatus.Empty));

        Assert.Equal("4 of 5 nodes report memory", VerdictWords.MemoryCoverage(4, 5));
        Assert.Equal("1 of 1 node reports memory", VerdictWords.MemoryCoverage(1, 1));
        Assert.Equal("no node reports memory", VerdictWords.MemoryCoverage(0, 5));
    }

    // ---------- the verdict row ----------

    private static BunitContext Context()
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose; // the stop confirmation opens through its script
        return ctx;
    }

    [Fact]
    public void Red_LeadsWithTheMaintenanceNotice_ItsOpenJob_ThenTheCountsAndTheNodes()
    {
        using var ctx = Context();
        var (snapshot, fleet) = Busy();

        var cut = ctx.Render<OverviewVerdict>(p => p.Add(x => x.Fleet, fleet).Add(x => x.Snapshot, snapshot));

        var verdict = cut.Find("[data-testid=overview-verdict]");
        Assert.Equal("bad", verdict.GetAttribute("data-level"));
        Assert.Equal("status", verdict.GetAttribute("role"));
        Assert.Contains("c-ui", verdict.ClassList);
        // The first line is the banner's own sentence, led by the level: the facts of the product, once.
        var notice = cut.Find("[data-testid=overview-verdict-notice]");
        Assert.Equal("restoration", notice.GetAttribute("data-kind"));
        Assert.StartsWith("Serving interrupted old: a benchmark job has not restored its models yet. fake-archive is paused until the job has put back what old served.",
            Words(notice.QuerySelector(":scope > span")!.TextContent), StringComparison.Ordinal);
        Assert.Equal("Open job", cut.Find("[data-testid=maintenance-view]").TextContent);
        Assert.Equal("models/fake-archive/overview", cut.Find("[data-testid=maintenance-paused] a").GetAttribute("href"));
        // The second line: the count sentence, then the node sentence.
        Assert.Equal("4 Ready · 1 failed · 1 starting · 12 stopped (1 paused, 1 start blocked) · Nodes: 4 online · 1 offline · 1 awaiting approval",
            Words(cut.Find("[data-testid=overview-verdict-counts]").TextContent));
        Assert.Equal("models/fake-vision/overview", cut.Find("[data-testid=overview-verdict-failed]").GetAttribute("href"));
        Assert.Empty(cut.FindAll("[data-testid=overview-verdict-scope]"));
    }

    [Fact]
    public void Red_ForARunningJob_KeepsViewProgressAndStop_WhichAsksFirst()
    {
        using var ctx = Context();
        var (snapshot, fleet) = Busy(paused: false);
        var window = new MaintenanceState("job-7", MaintenanceJobKinds.Benchmark, "fake-coder", Now, DateTimeOffset.UtcNow.AddMinutes(5), "dgx");
        snapshot = snapshot with { Maintenance = window, MaintenanceWindows = [window] };

        var cut = ctx.Render<OverviewVerdict>(p => p.Add(x => x.Fleet, fleet).Add(x => x.Snapshot, snapshot));

        Assert.Equal("Serving interrupted", cut.Find("[data-testid=overview-verdict-heading]").TextContent);
        Assert.Equal("View progress", cut.Find("[data-testid=maintenance-view]").TextContent);
        Assert.Equal("false", cut.Find("[data-testid=maintenance-stop-dialog]").GetAttribute("data-open"));
        cut.Find("[data-testid=maintenance-stop]").Click();
        Assert.Equal("true", cut.Find("[data-testid=maintenance-stop-dialog]").GetAttribute("data-open"));
        // The dialog is outside the status region, so opening it is not read out as a change of the verdict.
        Assert.Empty(cut.Find("[data-testid=overview-verdict]").QuerySelectorAll("dialog"));
    }

    [Fact]
    public void Amber_SaysHowManyNeedYou_WithTheCountsAndTheNodes()
    {
        using var ctx = Context();
        var (snapshot, fleet) = Busy(paused: false);

        var cut = ctx.Render<OverviewVerdict>(p => p.Add(x => x.Fleet, fleet).Add(x => x.Snapshot, snapshot));

        Assert.Equal("warn", cut.Find("[data-testid=overview-verdict]").GetAttribute("data-level"));
        Assert.Equal("4 need you", cut.Find("[data-testid=overview-verdict-heading]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=overview-verdict-notice]"));
        Assert.Equal("4 Ready · 1 failed · 1 starting · 12 stopped (1 start blocked) · Nodes: 4 online · 1 offline · 1 awaiting approval",
            Words(cut.Find("[data-testid=overview-verdict-counts]").TextContent));
    }

    [Fact]
    public void Green_IsOneLine_InTheCalmFleetsExactWords()
    {
        using var ctx = Context();
        var (snapshot, fleet) = Calm();

        var cut = ctx.Render<OverviewVerdict>(p => p.Add(x => x.Fleet, fleet).Add(x => x.Snapshot, snapshot));

        Assert.Equal("ok", cut.Find("[data-testid=overview-verdict]").GetAttribute("data-level"));
        Assert.Equal("All 4 models Ready", cut.Find("[data-testid=overview-verdict-heading]").TextContent);
        Assert.Equal("2 nodes online · Nothing needs you", cut.Find("[data-testid=overview-verdict-calm]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=overview-verdict-counts]"));
    }

    [Fact]
    public void UnderAScope_TheVerdictStaysTheFleets_AndSaysWhatIsShown_WithAllNodes()
    {
        using var ctx = Context();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("?node=dgx&model=fake-coder");
        var (snapshot, fleet) = Busy();

        var cut = ctx.Render<OverviewVerdict>(p => p.Add(x => x.Fleet, fleet).Add(x => x.Snapshot, snapshot).Add(x => x.ScopeName, "demo-dgx"));

        var scope = cut.Find("[data-testid=overview-verdict-scope]");
        Assert.Equal("Showing demo-dgx All nodes", Words(scope.TextContent));
        // All nodes drops ?node= and keeps the rest of the address.
        Assert.Equal("?model=fake-coder", cut.Find("[data-testid=overview-verdict-all-nodes]").GetAttribute("href"));
        // The fleet's verdict, marked as the whole fleet's.
        Assert.Equal("Serving interrupted", cut.Find("[data-testid=overview-verdict-heading]").TextContent);
        Assert.StartsWith("whole fleet 4 Ready · 1 failed", Words(cut.Find("[data-testid=overview-verdict-counts]").TextContent), StringComparison.Ordinal);
    }

    // ---------- the banner: not on the Overview, on every other page ----------

    [Theory]
    [InlineData("", false)]
    [InlineData("?node=dgx", false)]
    [InlineData("monitoring", false)]
    [InlineData("models", true)]
    [InlineData("nodes/dgx", true)]
    [InlineData("backup?tab=restore", true)]
    public void TheMaintenanceBanner_IsTheVerdictsFirstLineOnTheOverview_AndABannerEverywhereElse(string address, bool shown)
    {
        using var ctx = Context();
        var maintenance = new MaintenanceModeService();
        maintenance.Enter(new MaintenanceState("job-1", MaintenanceJobKinds.Tuning, "qwen", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(5)));
        ctx.Services.AddSingleton<IMaintenanceMode>(maintenance);

        var cut = ctx.Render<MaintenanceBanner>(p => p.Add(x => x.Address, address));

        Assert.Equal(shown, cut.FindAll("[data-testid=maintenance-banner]").Count == 1);
        // A banner shown elsewhere keeps its sentence and Stop.
        if (shown)
        {
            Assert.Equal("Stop tuning…", cut.Find("[data-testid=maintenance-stop]").TextContent.Trim());
        }

        // The page moves on: the banner follows the address the layout gives it.
        cut.Render(p => p.Add(x => x.Address, shown ? "" : "models"));
        Assert.Equal(!shown, cut.FindAll("[data-testid=maintenance-banner]").Count == 1);
    }
}
