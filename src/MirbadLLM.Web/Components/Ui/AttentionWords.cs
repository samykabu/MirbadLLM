namespace MirbadLLM.Web.Components.Ui;

/// <summary>A button of an attention item: where it leads and what it says.</summary>
/// <param name="Label">The button's words ("Fix", "Logs", "Open job").</param>
/// <param name="Href">The address (<see cref="ObjectLinks"/>).</param>
public sealed record AttentionAction(string Label, string Href);

/// <summary>
/// How an <see cref="AttentionItem"/> is said and what its buttons are, in one place, so the Activity panel and the
/// Overview's "Needs you" card print the same sentence and offer the same way out for the same item (redesign
/// changes.md shell item 2 and Overview item 22; review SH-05).
/// </summary>
public static class AttentionWords
{
    /// <summary>
    /// Failed for a failed model, an offline or incompatible node and a job that needs recovery; Busy for everything
    /// that still works but needs a look (stalled, slow, degraded, draining, waiting for approval).
    /// </summary>
    public static Tone ToneOf(AttentionItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.Kind switch
        {
            AttentionKind.Model => item.Reason == "Failed" ? Tone.Failed : Tone.Busy,
            AttentionKind.Job => Tone.Failed,
            AttentionKind.Image => Tone.Busy,
            _ => item.Reason.StartsWith("Offline", StringComparison.Ordinal) || item.Reason.StartsWith("Incompatible", StringComparison.Ordinal)
                ? Tone.Failed
                : Tone.Busy,
        };
    }

    /// <summary>The icon of the item's tone: the failed sign, or the warning sign.</summary>
    public static string IconOf(AttentionItem item) => ToneOf(item) == Tone.Failed ? "state-failed" : "warning";

    /// <summary>
    /// What is said after the object's name: "failed", "is stalled", "is slow", "needs recovery", "waits for approval",
    /// "is draining", and "is Degraded", "is Offline" and the like for a node state, which keeps its capital as the
    /// state's own word (KIT rule 6).
    /// </summary>
    public static string Phrase(AttentionItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.Kind switch
        {
            AttentionKind.Model => item.Reason switch
            {
                "Failed" => "failed",
                "Stalled" => "is stalled",
                "Slow" => "is slow",
                _ => $"is {item.Reason}",
            },
            AttentionKind.Job => "needs recovery",
            AttentionKind.Image => "needs its recipe image refreshed",
            _ => item.Reason switch
            {
                "Pending approval" => "waits for approval",
                "Draining" => "is draining",
                _ => $"is {item.Reason}",
            },
        };
    }

    /// <summary>The whole sentence: the object's name and <see cref="Phrase"/>.</summary>
    public static string Sentence(AttentionItem item) => $"{item.Name} {Phrase(item)}";

    /// <summary>
    /// The item's buttons, the first one the main way out. A failed model: Fix (its Overview, where the cause and the
    /// fixes are) and Logs. A stalled or slow model: Open model. A node waiting for approval: Review. Any other node:
    /// Open node. A job: Open job (its Evidence Board, where recovery is retried). A changed image: Refresh the recipe image
    /// (the model's Overview, where the refresh is confirmed).
    /// </summary>
    public static IReadOnlyList<AttentionAction> Actions(AttentionItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.Kind switch
        {
            AttentionKind.Model when item.Reason == "Failed" => [new("Fix", item.Href), new("Logs", ObjectLinks.ModelLogs(item.Id))],
            AttentionKind.Model => [new("Open model", item.Href)],
            AttentionKind.Job => [new("Open job", item.Href)],
            AttentionKind.Image => [new(ImageChangeWords.NextStep, item.Href)],
            _ when item.Reason == "Pending approval" => [new("Review", item.Href)],
            _ => [new("Open node", item.Href)],
        };
    }

    /// <summary>The items that concern <paramref name="nodeId"/>: a model placed there, the node itself, a job on it.</summary>
    public static IEnumerable<AttentionItem> On(IEnumerable<AttentionItem> items, string nodeId)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(nodeId);
        return items.Where(i => string.Equals(i.NodeId, nodeId, StringComparison.Ordinal));
    }
}
