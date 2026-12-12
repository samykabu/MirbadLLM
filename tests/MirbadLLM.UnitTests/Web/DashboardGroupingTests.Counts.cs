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
/// The pages on <see cref="FleetStatus"/> and <see cref="ObjectLinks"/> (redesign phase 0, items 5 and 6): a Failed
/// model never under "stopped". The shell's part (one Ready count, the attention list by the owner's rule, one
/// destination per kind of link) is in <c>DashboardGroupingTests.Shell.cs</c>, which uses the helpers kept here.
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
    public void ANodePanel_NamesFailedModelsApart_NeverAsStopped()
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
}
