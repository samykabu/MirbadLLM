using System.Globalization;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Multinode;

namespace MirbadLLM.Web;

/// <summary>Where a step of an install stands.</summary>
public enum InstallStepState
{
    /// <summary>The plan, or a step the install has not come to yet.</summary>
    Todo,

    /// <summary>The install is at this step.</summary>
    Current,

    /// <summary>Passed.</summary>
    Done,

    /// <summary>The install stopped at this step.</summary>
    Failed,

    /// <summary>The install stopped before this step was done.</summary>
    NotDone,
}

/// <summary>One step of an install as the Install from recipe page lists it.</summary>
/// <param name="Key">One of <see cref="InstallProgress"/>'s step keys.</param>
/// <param name="Label">The step in words.</param>
/// <param name="State">Where it stands.</param>
/// <param name="Sub">A second line (the size to download), or null.</param>
public sealed record InstallStep(string Key, string Label, InstallStepState State, string? Sub = null);

/// <summary>
/// The steps of an install from a recipe, read from the placement operation that carries it out (the move record of
/// <see cref="MoveService.InstallRecipeAsync"/>). The product reports one stage, <c>downloading</c>, for the checkpoints
/// and the engine image together; the two are told apart by the order the stage works in
/// (<c>MoveService.DownloadStageAsync</c>: every folder first, then the image), so the image step is the current one
/// once every folder of the record is complete. Nothing here is measured by the page: sizes are the recipe's, bytes and
/// speed are the node's.
/// </summary>
public static class InstallProgress
{
    /// <summary>The model is added to the registry, stopped and on no node.</summary>
    public const string Add = "add";

    /// <summary>The checkpoints are downloaded and verified on the node.</summary>
    public const string Download = "download";

    /// <summary>The engine image is built (or verified) on the node.</summary>
    public const string Image = "image";

    /// <summary>The placement is written; the model stays stopped.</summary>
    public const string Place = "place";

    /// <summary>The step an open record is at.</summary>
    public static string CurrentStep(OwnershipRecord record, InstallRecipe recipe)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(recipe);
        if (record.Stage != MoveStages.Downloading)
        {
            return Place;
        }

        return HasImage(recipe) && FoldersDone(record) ? Image : Download;
    }

    /// <summary>
    /// The steps. <paramref name="view"/> null is the plan. A failed record marks the download step when a folder is
    /// incomplete. With every folder complete the install stopped after its downloads, and the record does not say at
    /// which step: <paramref name="failedAt"/>, the step the page last saw the open record at, names it when it is one
    /// of those steps; when the page was opened later, or last looked while the downloads still ran, they are left as
    /// not done. <paramref name="imagePresent"/>: the node already has the image, so the node verifies it.
    /// </summary>
    public static IReadOnlyList<InstallStep> Steps(InstallRecipe recipe, string? nodeId, MoveStatusView? view, string? failedAt = null, bool imagePresent = false)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        string node = nodeId is { Length: > 0 } ? nodeId : "the node";
        string[] keys = HasImage(recipe) ? [Add, Download, Image, Place] : [Add, Download, Place];
        var record = view?.Record;

        int at = -1;
        bool failed = record?.Stage == MoveStages.Failed;
        bool known = true;
        if (failed)
        {
            string? step = !FoldersDone(record!) ? Download : failedAt is Image or Place ? failedAt : null;
            known = step is not null;
            at = Array.IndexOf(keys, step ?? keys[2]);
        }
        else if (record is not null && record.Stage != MoveStages.Done)
        {
            at = Array.IndexOf(keys, CurrentStep(record, recipe));
        }

        return [.. keys.Select((key, i) =>
        {
            var state = record is null ? InstallStepState.Todo
                : record.Stage == MoveStages.Done || i < at ? InstallStepState.Done
                : !failed ? (i == at ? InstallStepState.Current : InstallStepState.Todo)
                : i == at && known ? InstallStepState.Failed : InstallStepState.NotDone;
            return new InstallStep(key, Label(key, state, recipe, node, imagePresent),
                state, key == Download && state == InstallStepState.Todo ? UiFormat.Bytes(recipe.DownloadBytes.Values.Sum()) : null);
        })];
    }

    /// <summary>One checkpoint download in a line: "folder · 21.40 GiB of 56.07 GiB · 135.4 MiB/s · about 5 min left".</summary>
    public static string DownloadLine(MoveDownloadView download)
    {
        ArgumentNullException.ThrowIfNull(download);
        string line = $"{download.Folder} · {UiFormat.Bytes(download.BytesDownloaded)} of " +
            (download.TotalBytes > 0 ? UiFormat.Bytes(download.TotalBytes) : "unknown size");
        switch (download.State)
        {
            case DownloadState.Downloading:
                if (download.BytesPerSecond is > 0 and var speed)
                {
                    line += $" · {UiFormat.Bytes((long)speed)}/s";
                    if (download.TotalBytes > download.BytesDownloaded)
                    {
                        line += $" · about {Left((download.TotalBytes - download.BytesDownloaded) / speed)} left";
                    }
                }

                break;
            case DownloadState.Completed:
                line += " · done";
                break;
            case DownloadState.Queued:
                line += " · queued";
                break;
            case DownloadState.Failed or DownloadState.Cancelled:
                line += $" · {download.State.ToString()!.ToLowerInvariant()}" + (download.Error is { Length: > 0 } error ? ": " + error.Trim() : "");
                break;
            default:
                line += " · waiting for the node";
                break;
        }

        return line;
    }

    private static string Left(double seconds)
    {
        int minutes = Math.Max(1, (int)Math.Ceiling(seconds / 60));
        return minutes < 90
            ? string.Create(CultureInfo.InvariantCulture, $"{minutes} min")
            : string.Create(CultureInfo.InvariantCulture, $"{minutes / 60} h {minutes % 60} min");
    }

    private static bool HasImage(InstallRecipe recipe) => recipe.LocalImage is { Length: > 0 };

    // The record's own durable folder list; a record without one has not started on its folders.
    private static bool FoldersDone(OwnershipRecord record) =>
        record.Move?.Folders is { Count: > 0 } folders && folders.All(folder => folder.State == DownloadState.Completed);

    private static string Label(string key, InstallStepState state, InstallRecipe recipe, string node, bool imagePresent)
    {
        int count = recipe.Model.Sources.Count;
        string checkpoints = count == 1 ? "1 checkpoint" : $"{count} checkpoints";
        bool done = state == InstallStepState.Done;
        bool current = state == InstallStepState.Current;
        return key switch
        {
            Add => state == InstallStepState.Todo ? "Add the model, stopped and on no node" : $"Added {recipe.Model.Id}, stopped",
            Download => done ? $"Downloaded and verified {checkpoints} on {node}"
                : current ? $"Downloading and verifying {checkpoints} on {node}"
                : $"Download and verify {checkpoints} on {node}",
            Image when recipe.Id == Agent.Contracts.NemoChonkRecipe.Id => done
                ? $"TensorFold image and runtime volume verified on {node}"
                : $"{(current ? "Preparing" : "Prepare")} the TensorFold image and runtime volume on {node}",
            Image when recipe.BuildScript.Length == 0 => done ? $"Verified {recipe.LocalImage} on {node}"
                : $"{(current ? "Preparing" : "Prepare")} the pinned image {recipe.LocalImage} on {node}",
            Image => done ? $"Engine image {recipe.LocalImage} is ready on {node}"
                : current ? $"{(imagePresent ? "Verifying" : "Building")} the engine image {recipe.LocalImage} on {node}"
                : $"{(imagePresent ? "Verify" : "Build")} the engine image on {node}",
            _ => done ? $"Placed on {node}, stopped"
                : current ? $"Placing it on {node}"
                : $"Place the model on {node}, leave it stopped",
        };
    }
}
