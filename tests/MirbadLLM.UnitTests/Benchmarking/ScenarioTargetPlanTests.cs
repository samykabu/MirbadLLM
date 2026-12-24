using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;

#pragma warning disable CA1707 // underscore test names

namespace MirbadLLM.UnitTests.Benchmarking;

/// <summary>
/// <see cref="ModelJobService.PlanScenarioTarget"/>: what a job will do with one deployment, told before it runs by the
/// rules the job runs with (the windows it skips and why, the trials and baselines it plans, whether it relaunches).
/// </summary>
public sealed class ScenarioTargetPlanTests
{
    private static readonly ModelDefinition Model = new()
    {
        Id = "alpha", ServedName = "Alpha 8B", ModelPath = "Alpha", MemoryBudgetGiB = 20, MaxModelLen = 4096, AdvertisedContext = 8192,
        Placement = new ModelPlacement("node-a"),
    };

    private static readonly ScenarioRevision Custom = new(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, "Summarize", "Summarize a memo", "Summarize this.");

    // The built-in game scenario: 4,096 output tokens, so a window of 4,096 or less leaves no room for its answer.
    private static readonly ScenarioRevision Game = new(new("f9548a1d-407f-4cae-8504-f1931eed4404"), Guid.NewGuid(), DateTimeOffset.UtcNow,
        "Build a playable reaction game", "Game", "Make a game.");

    [Fact]
    public void A_window_over_the_advertised_context_or_without_room_for_the_output_is_skipped_as_the_job_skips_it()
    {
        var plan = new ScenarioPlan([Custom.Revision, Game.Revision], [Model.Id], [4096, 16384], 2, PresetProtocol: false, IncludeBaseline: true);

        var result = ModelJobService.PlanScenarioTarget(Model, plan, [Custom, Game]);

        Assert.Equal([4096], result.Runs);
        Assert.Equal(2, result.Trials); // the custom scenario at 4K, twice
        Assert.Equal(1, result.Baselines); // the baseline at 4K; 16K is over the context
        Assert.Equal(
            [new(16384, "Summarize", true), new(4096, "Build a playable reaction game", false), new(16384, "Build a playable reaction game", true), new ScenarioWindowSkip(16384, null, true)],
            result.Skips);
        Assert.True(result.KeepsSettings); // 4K is the deployment's own context: it is tested as it runs
    }

    [Fact]
    public void The_suite_protocol_gives_a_built_in_scenario_its_own_windows_and_three_trials()
    {
        var plan = new ScenarioPlan([Game.Revision], [Model.Id], [4096], 1, PresetProtocol: true);

        var result = ModelJobService.PlanScenarioTarget(Model, plan, [Game]);

        Assert.Equal([8192], result.Runs);
        Assert.Equal(3, result.Trials);
        Assert.Empty(result.Skips);
        Assert.False(result.KeepsSettings); // 8K is not its context: the job relaunches it and puts it back
        Assert.Equal(0, result.Baselines);
    }

    [Fact]
    public void A_deployment_with_no_advertised_context_runs_every_window_a_scenario_has_room_for()
    {
        var open = Model with { AdvertisedContext = null };
        var plan = new ScenarioPlan([], [open.Id], [4096, 65536], 1, PresetProtocol: false, IncludeBaseline: true);

        var result = ModelJobService.PlanScenarioTarget(open, plan, []);

        Assert.Equal([4096, 65536], result.Runs);
        Assert.Equal((0, 2), (result.Trials, result.Baselines));
        Assert.Empty(result.Skips);
    }
}
