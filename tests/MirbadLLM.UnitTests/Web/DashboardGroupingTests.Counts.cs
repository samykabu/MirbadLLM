using Bunit;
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
/// The old shell and pages on <see cref="FleetStatus"/> and <see cref="ObjectLinks"/> (redesign phase 0, items 5 and 6):
/// one Ready count, the attention list by the owner's rule, a Failed model never under "stopped", and one destination
/// per kind of link.
/// </summary>
public sealed partial class DashboardGroupingTests
{
    private sealed class OneWindow(MaintenanceState window) : IMaintenanceMode
    {
        public MaintenanceState? Current { get; } = window;
    }

    private static ScenarioJob JobNeedingRecovery(Guid id, string model, string node) =>
        new(id, new ScenarioPlan([Guid.NewGuid()], [model], [8192], 3, PresetProtocol: false), [], Now.AddHours(-1),
            Evaluation: "Failed", Restoration: JobRecovery.RecoveryRequired, NodeId: node,
            Roster: new ScenarioRoster([], [], [model], [model]), RecoveryNote: $"{model} did not return to Ready within 300 s",
            SuiteName: "Game build suite");

    [Fact]
    public async Task Attention_CountsThePendingNodeAndTheJob_NotAStartingModel_AndEachItemOpensItsOwnPage()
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

        var rail = ctx.Render<RailCounts>(p => p.Add(x => x.Kind, "overview"));
        var status = ctx.Render<StatusReadout>();

        // The failed model, the degraded node, the node waiting for approval and the job: the same number in both places.
        // (The saved jobs are read off the render thread, so the first numbers arrive a moment after the render.)
        rail.WaitForAssertion(() => Assert.Equal("4", rail.Find("[data-testid=rail-attention]").TextContent));
        status.WaitForAssertion(() => Assert.Equal("4", status.Find("[data-testid=status-attention] summary").TextContent.Trim()));
        Assert.Equal(["Models (1)", "Nodes (2)", "Jobs (1)"], status.FindAll(".issue-list strong").Select(s => s.TextContent).ToArray());

        // A model's name opens its Overview, which shows the failure (review XC-02: the menu opened Settings).
        var model = status.Find("[data-testid=status-issue-models-vision]");
        Assert.Equal("models/vision/overview", model.GetAttribute("href"));
        Assert.Equal("vision Failed", Words(model.TextContent));
        Assert.Empty(status.FindAll("[data-testid=status-issue-models-planner]")); // only Starting: running, not attention

        Assert.Equal("nodes/lab", status.Find("[data-testid=status-issue-nodes-lab]").GetAttribute("href"));
        var pending = status.Find("[data-testid=status-issue-nodes-new]");
        Assert.Equal("nodes/new", pending.GetAttribute("href"));
        Assert.Equal("New box Pending approval", Words(pending.TextContent));

        // A job opens its Evidence Board.
        var jobLink = status.Find($"[data-testid=status-issue-jobs-{job:N}]");
        Assert.Equal($"jobs?job={job:N}", jobLink.GetAttribute("href"));
        Assert.StartsWith("Game build suite · ", Words(jobLink.TextContent), StringComparison.Ordinal);
        Assert.EndsWith("Needs recovery", Words(jobLink.TextContent), StringComparison.Ordinal);
        Assert.Equal("small", jobLink.QuerySelector("small")!.LocalName); // the reason keeps the menu's markup

        // The pending node holds no models: the node readouts still count the two that do.
        Assert.Equal("2 / 2 online", Words(status.Find("[data-testid=status-nodes]").TextContent));
    }

    [Fact]
    public async Task Ready_IsTheReadyState_InTheStatusBarAndTheRail_NotAKpiReading()
    {
        // "stopped" still has a KPI reading and "quiet" is Ready with none: the old status bar read 1 / 3 for the wrong
        // model and the rail 2/3 (review D-16).
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("quiet", ModelState.Ready));
        runtime.SetStatus(new("busy", ModelState.Ready));
        runtime.SetStatus(new("stopped", ModelState.Stopped));
        static ModelKpis Kpis(double rate) => new(new ModelMetrics(0, 0, 0, rate, 0), 0, null, null, null, null, null, null, 0, new Dictionary<string, double>(), 0);
        var history = new FakeMetricsHistory { LatestKpis = new Dictionary<string, ModelKpis> { ["stopped"] = Kpis(10) } };
        await using var ctx = Context([Model("quiet", "dgx"), Model("busy", "dgx"), Model("stopped", "dgx")], runtime, history: history);
        ctx.Services.AddScoped<LiveDataService>();

        var rail = ctx.Render<RailCounts>(p => p.Add(x => x.Kind, "models"));
        var status = ctx.Render<StatusReadout>();

        Assert.Equal("2/3", rail.Find("[data-testid=rail-models]").TextContent);
        Assert.Equal("2 / 3", Words(status.Find("[data-testid=status-ready]").TextContent));
    }

    [Fact]
    public void ANodeRow_NamesFailedModelsApart_NeverAsStopped_AndLinksTheFailedOne()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("qwen", ModelState.Ready, HostPort: 8101));
        runtime.SetStatus(new ModelStatus("gemma", ModelState.Failed, Error: "CUDA out of memory"));
        runtime.SetStatus(new ModelStatus("coder", ModelState.Starting));
        var cache = new FakeNodeStatusCache(Dgx(), Pc());
        var registry = new ListOnlyNodeRegistry(Record("dgx", "DGX Spark"), Record("pc", "Office PC"));
        using var ctx = Context(
            [Model("qwen", "dgx"), Model("gemma", "dgx"), Model("idle", "dgx"), Model("coder", "pc"), Model("spare", "pc"), Model("extra", "pc")],
            runtime, cache, registry);

        var cut = ctx.Render<Dashboard>();

        // The old page read "2 stopped models" on dgx (review D-05, FL-22) and "3 stopped models" on pc.
        Assert.Equal("1 Ready of 3 · 1 failed · 1 stopped", Words(cut.Find("[data-testid=node-group-summary-dgx]").TextContent));
        Assert.Equal("0 Ready of 3 · 1 starting · 2 stopped", Words(cut.Find("[data-testid=node-group-summary-pc]").TextContent));
        // The failed model is a link to it; a node without one has no such link.
        Assert.Equal("models/gemma/overview", cut.Find("[data-testid=node-group-failed-dgx]").GetAttribute("href"));
        Assert.Empty(cut.FindAll("[data-testid=node-group-failed-pc]"));
    }

    [Fact]
    public void ThePausedChip_OpensRestoreForARestore_AndTheJobForItsServingRestoration()
    {
        var job = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
        (MaintenanceState Window, string Href)[] cases =
        [
            // A restore window has no model: the chip built "models//benchmark" (review D-14, SH-11).
            (new MaintenanceState("recovery", MaintenanceJobKinds.Restore, "", Now, Now.AddMinutes(5)), "backup?tab=restore"),
            (new MaintenanceState("job-1", MaintenanceJobKinds.Benchmark, "qwen", Now, Now.AddMinutes(5)), "models/qwen/benchmark"),
            (new MaintenanceState("job-2", MaintenanceJobKinds.Tuning, "qwen", Now, Now.AddMinutes(5)), "models/qwen/tune"),
            (new MaintenanceState($"{ModelJobService.ScenarioRecoveryWindowPrefix}{job:N}", MaintenanceJobKinds.Benchmark, "serving restoration", Now,
                Now.AddMinutes(5), "dgx", ["qwen"]), $"jobs?job={job:N}"),
        ];

        foreach (var (window, href) in cases)
        {
            using var ctx = Context([Model("qwen", "dgx")]);
            ctx.Services.AddSingleton<IMaintenanceMode>(new OneWindow(window));

            var chip = ctx.Render<StatusReadout>().Find("[data-testid=status-maintenance]");
            Assert.Equal(href, chip.GetAttribute("href"));

            // The banner's "View progress" goes to the same place (it has no such button for a restore).
            var view = ctx.Render<MaintenanceBanner>().FindAll("[data-testid=maintenance-view]");
            Assert.Equal(window.JobKind == MaintenanceJobKinds.Restore ? [] : [href], view.Select(a => a.GetAttribute("href")).ToArray());
        }
    }
}
