namespace MirbadLLM.Web.Components.Ui;

/// <summary>
/// The result of an action, said where the user is (changes.md 0.4): what happened, in one sentence that names the
/// object ("example-8b-instruct stopped. 24.0 GiB freed on node-a."). Show it beside the control with
/// <c>ResultLine</c>, or at the edge of the page with <c>Toasts</c> when the control is gone (a dialog closed, a row
/// removed, the page changed). Ready: done. Busy: done with a caveat, or refused for now. Failed: not done, with the cause.
/// </summary>
public sealed record Outcome(Tone Tone, string Text)
{
    /// <summary>The action did what was asked.</summary>
    public static Outcome Ok(string text) => new(Tone.Ready, text);

    /// <summary>The action went through with a caveat the user should read.</summary>
    public static Outcome Warn(string text) => new(Tone.Busy, text);

    /// <summary>The action did not happen; the text gives the cause in plain words.</summary>
    public static Outcome Fail(string text) => new(Tone.Failed, text);

    /// <summary>Failures interrupt a screen reader (role="alert"); the rest wait their turn (role="status").</summary>
    public string Role => Tone == Tone.Failed ? "alert" : "status";

    /// <summary>The icon that goes with the tone, so the tone is never colour alone.</summary>
    public string Icon => Tone switch
    {
        Tone.Failed => "state-failed",
        Tone.Busy => "warning",
        _ => "check",
    };
}

/// <summary>
/// The toasts of one browser tab (one circuit): outcomes reported at the edge of the page. Register as scoped. A page
/// calls <see cref="Show"/>; the <c>ToastHost</c> inside every <c>CPage</c> draws them and removes each after
/// <see cref="Lifetime"/>. A toast survives a navigation, so "deleted" can be said on the list the user lands on.
/// </summary>
public sealed class Toasts
{
    private readonly List<Entry> _entries = [];
    private readonly Lock _gate = new();
    private long _nextId;

    /// <summary>One toast on screen.</summary>
    public sealed record Entry(long Id, Outcome Outcome, DateTimeOffset At);

    /// <summary>How long a toast stays (the design's 4.2 s); a failure stays twice as long.</summary>
    public TimeSpan Lifetime { get; set; } = TimeSpan.FromMilliseconds(4200);

    /// <summary>At most this many are shown; an older one makes room.</summary>
    public const int Limit = 4;

    /// <summary>Raised after the list changed.</summary>
    public event Action? Changed;

    /// <summary>The toasts on screen, oldest first.</summary>
    public IReadOnlyList<Entry> Entries
    {
        get
        {
            lock (_gate)
            {
                return [.. _entries];
            }
        }
    }

    /// <summary>Reports an outcome and returns its entry.</summary>
    public Entry Show(Outcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        Entry entry;
        lock (_gate)
        {
            entry = new Entry(++_nextId, outcome, DateTimeOffset.UtcNow);
            _entries.Add(entry);
            while (_entries.Count > Limit)
            {
                _entries.RemoveAt(0);
            }
        }

        Changed?.Invoke();
        return entry;
    }

    /// <summary>Reports that the action did what was asked.</summary>
    public Entry Ok(string text) => Show(Outcome.Ok(text));

    /// <summary>Reports a caveat.</summary>
    public Entry Warn(string text) => Show(Outcome.Warn(text));

    /// <summary>Reports that the action did not happen.</summary>
    public Entry Fail(string text) => Show(Outcome.Fail(text));

    /// <summary>How long this entry stays on screen.</summary>
    public TimeSpan LifetimeOf(Entry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.Outcome.Tone == Tone.Failed ? Lifetime * 2 : Lifetime;
    }

    /// <summary>Takes a toast off the screen (its time is up, or the user closed it).</summary>
    public void Dismiss(long id)
    {
        bool removed;
        lock (_gate)
        {
            removed = _entries.RemoveAll(e => e.Id == id) > 0;
        }

        if (removed)
        {
            Changed?.Invoke();
        }
    }
}
