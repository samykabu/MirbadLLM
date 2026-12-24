using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// <see cref="ModelControls"/>: one place says why Start, Stop, Restart, Delete and Chat of a model are off (redesign
/// changes.md 0.5 and 2.12), for the model's header and the Models rows. <see cref="ModelLifecycleWords"/>: a refusal
/// in plain words, never the exception's own text (review XC-06).
/// </summary>
public sealed class ModelControlsTests
{
    private static ModelControlFacts In(ModelState? state) => new() { State = state };

    [Fact]
    public void AStateThatWasNotRead_TurnsEveryActionOff_SoARunningModelIsNeverOfferedStart()
    {
        var facts = In(null);

        Assert.Equal("Needs a state reading", ModelControls.StartOff(facts));
        Assert.Equal("Needs a state reading", ModelControls.StopOff(facts));
        Assert.Equal("Needs a state reading", ModelControls.RestartOff(facts));
        Assert.Equal("Needs a state reading", ModelControls.DeleteOff(facts));
        Assert.Equal("Chat opens once the model is Ready", ModelControls.ChatOff(facts));
    }

    [Theory]
    [InlineData(ModelState.Stopped, null, "It is not running", "It is not running: start it", null, "Chat opens once the model is Ready")]
    [InlineData(ModelState.Failed, null, "It is not running", "It is not running: start it", null, "Chat opens once the model is Ready")]
    [InlineData(ModelState.Starting, "It is already running", null, null, "Stop the model first", "Chat opens once the model is Ready")]
    [InlineData(ModelState.Ready, "It is already running", null, null, "Stop the model first", null)]
    [InlineData(ModelState.Stopping, "Stopping: wait until it reads Stopped", "It is stopping already", "Stopping: wait until it reads Stopped", "Stop the model first",
        "Chat opens once the model is Ready")]
    public void EachState_SaysWhichActionsAreOff(ModelState state, string? start, string? stop, string? restart, string? delete, string? chat)
    {
        var facts = In(state);

        Assert.Equal(start, ModelControls.StartOff(facts));
        Assert.Equal(stop, ModelControls.StopOff(facts));
        Assert.Equal(restart, ModelControls.RestartOff(facts));
        Assert.Equal(delete, ModelControls.DeleteOff(facts));
        Assert.Equal(chat, ModelControls.ChatOff(facts));
    }

    [Theory]
    [InlineData(JobKind.Benchmark, null, "A benchmark is measuring it")]
    [InlineData(JobKind.Tuning, null, "A tuning run is measuring it")]
    [InlineData(null, OwnershipKind.Move, "A move holds it")]
    [InlineData(null, OwnershipKind.Restore, "A restore holds it")]
    [InlineData(null, OwnershipKind.Edit, "A placement change holds it")]
    [InlineData(null, OwnershipKind.Job, "A job holds it")] // a job that waits for recovery measures nothing, and still holds the model
    public void AJobOrAHolder_TurnsStartStopRestartOff_AndIsNamed(JobKind? job, OwnershipKind? holder, string reason)
    {
        var ready = new ModelControlFacts { State = ModelState.Ready, Job = job, HeldBy = holder };
        var stopped = ready with { State = ModelState.Stopped };

        Assert.Equal(reason, ModelControls.StopOff(ready));
        Assert.Equal(reason, ModelControls.RestartOff(ready));
        Assert.Equal(reason, ModelControls.StartOff(stopped));
        Assert.Equal(reason, ModelControls.DeleteOff(stopped));
        Assert.Null(ModelControls.ChatOff(ready)); // the model still answers the Playground
    }

    [Fact]
    public void AQueuedStart_NamesTheModelItWaitsFor_AndAModelOnNoNodeSaysToPlaceIt()
    {
        var stopped = In(ModelState.Stopped);

        Assert.Equal("Starts when planner-3b is Ready", ModelControls.StartOff(stopped with { Queued = true, QueuedBehind = "planner-3b" }));
        Assert.Equal("Queued behind another start on its node", ModelControls.StartOff(stopped with { Queued = true }));
        Assert.Equal("Cancel its start first", ModelControls.DeleteOff(stopped with { Queued = true }));
        Assert.Equal("Its start is sent", ModelControls.StartOff(stopped with { Busy = true }));
        Assert.Equal("Place it on a node to start it", ModelControls.StartOff(stopped with { NotPlaced = true }));
        Assert.Null(ModelControls.DeleteOff(stopped with { NotPlaced = true })); // a model on no node can be deleted
    }

    [Fact]
    public void StartingBefore_IsAnotherModelStartingOnTheSameNode()
    {
        var mine = Model("mine", "node-a");
        var sameNode = Model("planner", "node-a");
        var otherNode = Model("far", "node-b");
        var statuses = new Dictionary<string, ModelStatus>
        {
            ["mine"] = new("mine", ModelState.Stopped),
            ["planner"] = new("planner", ModelState.Starting),
            ["far"] = new("far", ModelState.Starting),
        };

        Assert.Equal("planner", ModelControls.StartingBefore(mine, [mine, otherNode, sameNode], statuses));
        Assert.Null(ModelControls.StartingBefore(mine, [mine, otherNode], statuses));
        Assert.Null(ModelControls.StartingBefore(mine, [mine, sameNode], null)); // states not read: nothing is claimed
    }

    [Fact]
    public void ARefusal_IsSaidInPlainWords_AndNeverCarriesATransportErrorsText()
    {
        string noAnswer = "Couldn't start qwen: its node did not answer. Check the node under Operate, then try again.";
        Assert.Equal(noAnswer, ModelLifecycleWords.Refusal(new HttpRequestException("Connection refused (10.0.0.7:7443)"), "qwen", "start"));
        Assert.Equal(noAnswer, ModelLifecycleWords.Refusal(new TimeoutException("The operation has timed out."), "qwen", "start"));
        Assert.Equal(noAnswer, ModelLifecycleWords.Refusal(new IOException("Unable to read data from the transport connection"), "qwen", "start"));
        Assert.Equal(noAnswer, ModelLifecycleWords.Refusal(new MirbadLLM.Agent.Contracts.AgentUnreachableException("pc", "The agent of node pc is unreachable: The HTTP/2 server reset the stream.", null), "qwen", "start"));
        Assert.Equal("Couldn't stop qwen: the request failed before its node answered. Try again.",
            ModelLifecycleWords.Refusal(new NotSupportedException("Specified method is not supported."), "qwen", "stop"));
        Assert.Equal("Couldn't restart qwen: it no longer exists. Go back to Models.",
            ModelLifecycleWords.Refusal(new KeyNotFoundException("Unknown model 'qwen'."), "qwen", "restart"));
        Assert.Equal(
            "Couldn't start qwen: planner is still starting on its node, and two models loading together can both fail. Try again once it is Ready.",
            ModelLifecycleWords.Refusal(new ModelStartConflictException("Model 'planner' is still starting.") { StartingModelId = "planner" }, "qwen", "start"));

        // The product's own refusal sentences (a node that is offline or draining, the agent's reason) are kept as written.
        Assert.Equal("Couldn't start qwen: Node pc-office is offline, so qwen cannot start there.",
            ModelLifecycleWords.Refusal(new InvalidOperationException("Node pc-office is offline, so qwen cannot start there."), "qwen", "start"));
    }

    [Fact]
    public void StartTime_ComesFromTheLastMeasuredStart_OrSaysThereIsNone()
    {
        Assert.Equal("about 3 min (the last start took 2m 48s)", ModelLifecycleWords.StartTime(TimeSpan.FromSeconds(168)));
        Assert.Equal("not measured yet for this model", ModelLifecycleWords.StartTime(null));
    }

    private static ModelDefinition Model(string id, string node) => new()
    {
        Id = id, ServedName = id, ModelPath = id, MemoryBudgetGiB = 10, Placement = new ModelPlacement(node),
    };
}
