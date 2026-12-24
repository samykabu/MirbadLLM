using MirbadLLM.Core;

namespace MirbadLLM.Web.Components.Ui;

/// <summary>
/// How a changed image (<see cref="ImageChange"/>) is said on every screen that shows it: the model page, the Models
/// list and the attention list (phase 8). The start refusal's own words come from the backend
/// (<c>LaunchSpecBuilder.RequirePinnedImage</c>); this only names the ids and the next step.
/// </summary>
public static class ImageChangeWords
{
    /// <summary>The next step, the same words as the start refusal's.</summary>
    public const string NextStep = "Refresh the recipe image";

    /// <summary>What the start refusal means for the operator, in one sentence (the cause Needs you prints).</summary>
    public const string Refusal = "A start is refused until the recipe image is refreshed.";

    /// <summary>An image id cut to its first 12 hex digits ("sha256:0123456789ab…"); an id that is already short stays whole.</summary>
    public static string ShortId(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        int start = id.StartsWith("sha256:", StringComparison.Ordinal) ? 7 : 0;
        return id.Length - start > 12 ? string.Concat(id.AsSpan(0, start + 12), "…") : id;
    }

    /// <summary>"Pinned sha256:0123456789ab…, now sha256:ba9876543210…. A start is refused until then."</summary>
    public static string Detail(ImageChange change)
    {
        ArgumentNullException.ThrowIfNull(change);
        return $"Pinned {ShortId(change.Pinned)}, now {ShortId(change.Current)}. {Refusal}";
    }
}
