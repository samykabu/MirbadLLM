namespace MirbadLLM.Web.Components.Ui;

/// <summary>Where a saved result stands with Model Almanac, as far as this installation can tell.</summary>
public enum PublicationState
{
    /// <summary>The status is being read.</summary>
    Checking,

    /// <summary>The portal has it and shows it.</summary>
    Published,

    /// <summary>This installation has no publication of it (the ledger holds none and the portal knows none).</summary>
    NotPublishedHere,

    /// <summary>It was published and then withdrawn.</summary>
    Withdrawn,

    /// <summary>Model Almanac did not answer, so the status is not known.</summary>
    NotChecked,

    /// <summary>No publisher credential is saved, so no status is asked.</summary>
    NoCredential,
}

/// <summary>
/// The one vocabulary of publication on every screen of the library and the job pages (changes.md 5.5, review BT-06):
/// Published, Not published here, Withdrawn, Checking, and the two owner additions "Not checked" (Model Almanac did
/// not answer) and a dash (no publisher credential), each of the last two with the line that says why.
/// </summary>
public static class PublicationWords
{
    /// <summary>The word, tone and icon of a state.</summary>
    public static StateWord Of(PublicationState state) => state switch
    {
        PublicationState.Checking => new("Checking", Tone.Busy, "state-starting"),
        PublicationState.Published => new("Published", Tone.Ready, "state-ready"),
        PublicationState.NotPublishedHere => new("Not published here", Tone.Idle, "state-stopped"),
        PublicationState.Withdrawn => new("Withdrawn", Tone.Idle, "archive"),
        PublicationState.NotChecked => new("Not checked", Tone.Busy, "warning"),
        PublicationState.NoCredential => new("—", Tone.Idle, "state-stopped"),
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, null),
    };

    /// <summary>The line that says why, for the two states that need one; <c>null</c> for the others.</summary>
    public static string? Reason(PublicationState state) => state switch
    {
        PublicationState.NotChecked => "Model Almanac did not answer. Check again.",
        PublicationState.NoCredential => "No publisher credential is saved. Pair in Publishing.",
        _ => null,
    };
}
