using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>One publication vocabulary on the library and the job pages (changes.md 5.5, review BT-06).</summary>
public sealed class PublicationWordsTests
{
    [Theory]
    [InlineData(PublicationState.Checking, "Checking")]
    [InlineData(PublicationState.Published, "Published")]
    [InlineData(PublicationState.NotPublishedHere, "Not published here")]
    [InlineData(PublicationState.Withdrawn, "Withdrawn")]
    [InlineData(PublicationState.NotChecked, "Not checked")]
    [InlineData(PublicationState.NoCredential, "—")]
    public void EachState_HasOneWord(PublicationState state, string word) => Assert.Equal(word, PublicationWords.Of(state).Word);

    [Fact]
    public void OnlyTheTwoStatesWithoutAStatus_SayWhy()
    {
        Assert.Contains("did not answer", PublicationWords.Reason(PublicationState.NotChecked), StringComparison.Ordinal);
        Assert.Contains("Publishing", PublicationWords.Reason(PublicationState.NoCredential), StringComparison.Ordinal);
        Assert.All(new[] { PublicationState.Checking, PublicationState.Published, PublicationState.NotPublishedHere, PublicationState.Withdrawn },
            s => Assert.Null(PublicationWords.Reason(s)));
    }
}
