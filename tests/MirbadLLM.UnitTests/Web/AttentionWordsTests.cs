using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// One wording and one set of buttons per attention item (redesign changes.md shell item 2, Overview item 22): the
/// Activity panel and the Overview's "Needs you" card both read them from <see cref="AttentionWords"/>.
/// </summary>
public sealed class AttentionWordsTests
{
    private static AttentionItem Model(string reason) =>
        new(AttentionKind.Model, "vision-12b", "example-vision-12b", reason, ObjectLinks.Model("vision-12b"), "CUDA out of memory on GPU 1", "node-b");

    private static AttentionItem Node(string reason, string id = "node-b") =>
        new(AttentionKind.Node, id, id, reason, ObjectLinks.Node(id), null, id);

    private static AttentionItem Job() =>
        new(AttentionKind.Job, "7c9e66797425", "Game build suite", "Needs recovery", ObjectLinks.Job("7c9e66797425"), "planner-3b did not return to Ready", "node-a");

    [Theory]
    [InlineData("Failed", "example-vision-12b failed", Tone.Failed, "state-failed")]
    [InlineData("Stalled", "example-vision-12b is stalled", Tone.Busy, "warning")]
    [InlineData("Slow", "example-vision-12b is slow", Tone.Busy, "warning")]
    public void AModel_IsSaidByItsReason(string reason, string sentence, Tone tone, string icon)
    {
        var item = Model(reason);
        Assert.Equal(sentence, AttentionWords.Sentence(item));
        Assert.Equal(tone, AttentionWords.ToneOf(item));
        Assert.Equal(icon, AttentionWords.IconOf(item));
    }

    [Theory]
    [InlineData("Degraded", "node-b is Degraded", Tone.Busy)]
    [InlineData("Offline", "node-b is Offline", Tone.Failed)]
    [InlineData("Offline · Draining", "node-b is Offline · Draining", Tone.Failed)]
    [InlineData("Incompatible", "node-b is Incompatible", Tone.Failed)]
    [InlineData("Draining", "node-b is draining", Tone.Busy)]
    [InlineData("Pending takeover", "node-b is Pending takeover", Tone.Busy)]
    [InlineData("Pending approval", "node-b waits for approval", Tone.Busy)]
    public void ANode_IsSaidByItsState(string reason, string sentence, Tone tone)
    {
        var item = Node(reason);
        Assert.Equal(sentence, AttentionWords.Sentence(item));
        Assert.Equal(tone, AttentionWords.ToneOf(item));
    }

    [Fact]
    public void AJob_NeedsRecovery_AndIsAFailure()
    {
        Assert.Equal("Game build suite needs recovery", AttentionWords.Sentence(Job()));
        Assert.Equal(Tone.Failed, AttentionWords.ToneOf(Job()));
    }

    [Fact]
    public void AFailedModel_OffersFixThenLogs()
    {
        var actions = AttentionWords.Actions(Model("Failed"));
        Assert.Equal([new AttentionAction("Fix", "models/vision-12b/overview"), new AttentionAction("Logs", "models/vision-12b/logs")], actions);
    }

    [Fact]
    public void EveryOtherItem_HasOneWayOut_ToItsObject()
    {
        Assert.Equal([new AttentionAction("Open model", "models/vision-12b/overview")], AttentionWords.Actions(Model("Stalled")));
        Assert.Equal([new AttentionAction("Open node", "nodes/node-b")], AttentionWords.Actions(Node("Degraded")));
        Assert.Equal([new AttentionAction("Review", "nodes/node-d")], AttentionWords.Actions(Node("Pending approval", "node-d")));
        Assert.Equal([new AttentionAction("Open job", "jobs?job=7c9e66797425")], AttentionWords.Actions(Job()));
    }

    [Fact]
    public void On_KeepsWhatConcernsOneNode()
    {
        AttentionItem[] all = [Model("Failed"), Node("Degraded"), Node("Pending approval", "node-d"), Job()];
        Assert.Equal(["vision-12b", "node-b"], AttentionWords.On(all, "node-b").Select(i => i.Id));
        Assert.Equal(["7c9e66797425"], AttentionWords.On(all, "node-a").Select(i => i.Id));
        Assert.Empty(AttentionWords.On(all, "node-c"));
    }
}
