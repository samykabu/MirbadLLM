using System.Text.RegularExpressions;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Benchmarking;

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
public static partial class AttentionWords
{
    /// <summary>
    /// A cause longer than this (characters) is more than the two lines Needs you gives it at its narrowest; the card then
    /// clamps it to two lines and adds "more", which opens Activity, where the whole text is.
    /// shortcut: a character count stands in for measuring the lines, upgrade if a narrower card shows a third line.
    /// </summary>
    public const int TwoLines = 110;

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

    /// <summary>
    /// The harm rank of an item, lowest first (phase 9, common change 10): clients getting errors (a job that needs
    /// recovery: its serving restoration did not finish, so the models it paused are not back), a failed model, a Ready
    /// model that is stalled or slow, a node that cannot serve (not Online, or draining), a blocked start (image changed),
    /// a node waiting for approval.
    /// </summary>
    public static int Harm(AttentionItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.Kind switch
        {
            AttentionKind.Job => 0,
            AttentionKind.Model => item.Reason == "Failed" ? 1 : 2,
            AttentionKind.Node when item.Reason == "Pending approval" => 5,
            AttentionKind.Node => 3,
            _ => 4,
        };
    }

    /// <summary>
    /// The cause as Needs you prints it (round 5, fix 2): the first sentence of what the product already says, whole. A
    /// failed model's error goes through the product's existing explanations: the model page's pick of the cause line
    /// (<see cref="UiFormat.FailureSummary"/>) and <see cref="FailureText.Show"/>, which puts the errors it recognises in
    /// plain words; any other error is the engine's own first sentence. A node gives the first sentence of each of its
    /// reasons (<see cref="AttentionItem.Cause"/>). Null when the product knows no cause.
    /// </summary>
    public static string? Cause(AttentionItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Cause is { Length: > 0 } cause)
        {
            return cause;
        }

        if (string.IsNullOrWhiteSpace(item.Detail))
        {
            return null;
        }

        return item.Kind == AttentionKind.Model && item.Reason == "Failed"
            ? FirstSentence(FailureText.Show(EngineLine(item.Detail)) ?? EngineLine(item.Detail))
            : FirstSentence(item.Detail);
    }

    /// <summary>
    /// The whole cause, as Activity prints it: the sentence Needs you shows and then the rest. For a failed model, the
    /// engine's error line follows ("Engine error: …") when the sentence above it is not already that line's start; for
    /// any other item, the whole text the product holds.
    /// </summary>
    public static string? Whole(AttentionItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        string? cause = Cause(item);
        if (string.IsNullOrWhiteSpace(item.Detail))
        {
            return cause;
        }

        if (item.Kind != AttentionKind.Model || item.Reason != "Failed")
        {
            return item.Detail;
        }

        string engine = EngineLine(item.Detail);
        return cause is null || engine.StartsWith(cause, StringComparison.Ordinal) ? engine : $"{cause} Engine error: {engine}";
    }

    /// <summary>True when <see cref="Cause"/> is longer than Needs you's two lines.</summary>
    public static bool IsLong(AttentionItem item) => Cause(item) is { Length: > TwoLines };

    /// <summary>
    /// The first sentence of <paramref name="text"/>, whole: its first line, up to a full stop, "!" or "?" that a space and
    /// a letter or a digit follow (model names start in lower case). A text with no such end is one sentence ("could not listen on 127.0.0.1:18102: …").
    /// </summary>
    public static string FirstSentence(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        string line = text.Trim();
        int newline = line.IndexOf('\n', StringComparison.Ordinal);
        line = newline < 0 ? line : line[..newline].TrimEnd();
        var end = SentenceEnd().Match(line);
        return end.Success ? line[..end.Index] : line;
    }

    /// <summary>A model's error as one line: the model page's pick (the runtime's "Cause:" line, else the line naming the error), without exception text.</summary>
    private static string EngineLine(string error) => BenchmarkJobResults.PlainReason(UiFormat.FailureSummary(error, int.MaxValue)) ?? error.Trim();

    [GeneratedRegex(@"(?<=[.!?])\s+(?=[\p{L}\p{N}])", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex SentenceEnd();
}
