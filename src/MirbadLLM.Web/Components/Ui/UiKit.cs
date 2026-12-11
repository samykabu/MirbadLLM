namespace MirbadLLM.Web.Components.Ui;

/// <summary>
/// Which look a shared part draws. A page that is not rebuilt yet has no cascading value, so its parts keep the
/// look of app.css (<see cref="Classic"/>). <c>CPage</c> and <c>CScope</c> cascade <see cref="C"/>, and inside them the
/// same parts draw option C's markup with the <c>c-</c> classes of <c>wwwroot/c.css</c>. Phase 8 removes Classic.
/// </summary>
public enum UiKit
{
    /// <summary>The look of the console before the redesign (Bootstrap and app.css).</summary>
    Classic,

    /// <summary>Option C "Workbench".</summary>
    C,
}

/// <summary>The four tones a state or an outcome is shown in (KIT rule 6); never colour alone, always with a word.</summary>
public enum Tone
{
    /// <summary>Not running, not applicable, unknown.</summary>
    Idle,

    /// <summary>Works, done, fits.</summary>
    Ready,

    /// <summary>In progress, or needs a look but still works.</summary>
    Busy,

    /// <summary>Failed, refused, does not fit.</summary>
    Failed,
}

/// <summary>Class names of option C that are picked from a value.</summary>
public static class CClass
{
    /// <summary>"ready", "busy", "failed" or "idle": the suffix of <c>c-st--</c>, <c>c-badge--</c>.</summary>
    public static string Slug(Tone tone) => tone switch
    {
        Tone.Ready => "ready",
        Tone.Busy => "busy",
        Tone.Failed => "failed",
        _ => "idle",
    };

    /// <summary>The short tone class used by figures, result lines, toasts and fit checks: c-ok, c-warn, c-bad, or none.</summary>
    public static string? ToneClass(Tone tone) => tone switch
    {
        Tone.Ready => "c-ok",
        Tone.Busy => "c-warn",
        Tone.Failed => "c-bad",
        _ => null,
    };

    /// <summary>The grid span class of a card or a column: <c>c-s4</c>, plus <c>c-w3</c> for windows of 1700 px and wider.</summary>
    public static string? Span(int span, int? wide = null)
    {
        if (span is not (0 or 2 or 3 or 4 or 5 or 6 or 7 or 8 or 9 or 10 or 12))
        {
            throw new ArgumentOutOfRangeException(nameof(span), span, "A grid cell spans 2 to 10 or 12 of the 12 columns (0: no span class).");
        }

        if (wide is not (null or >= 2 and <= 9))
        {
            throw new ArgumentOutOfRangeException(nameof(wide), wide, "The wide-window span is 2 to 9.");
        }

        string? s = span == 0 ? null : $"c-s{span}";
        return wide is null ? s : $"{s} c-w{wide}".Trim();
    }

    /// <summary>Joins class names, skipping the empty ones.</summary>
    public static string Join(params string?[] names) => string.Join(' ', names.Where(n => !string.IsNullOrWhiteSpace(n)));
}
