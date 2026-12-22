namespace MirbadLLM.Orchestration.Recovery;

/// <summary>
/// A restore's result in words, from its own rows (changes.md 7.18): the models by outcome, and what a cancel or a failure
/// left in place. The state words are the product's (Queued, Downloading, Ready, Waiting to start, Started, Not started,
/// Skipped, Unplaced, Manual copy needed, Cancelled, Failed); nothing here is said that the job did not record.
/// </summary>
public static class RestoreSummary
{
    /// <summary>The word for a model's state in a restore, as the Restore page prints it.</summary>
    public static string Word(RestoreModelState state) => state switch
    {
        RestoreModelState.Queued => "Queued",
        RestoreModelState.Downloading => "Downloading",
        RestoreModelState.Ready => "Ready",
        RestoreModelState.WaitingToStart => "Waiting to start",
        RestoreModelState.Started => "Started",
        RestoreModelState.NotStarted => "Not started",
        RestoreModelState.Skipped => "Skipped",
        RestoreModelState.Unplaced => "Unplaced",
        RestoreModelState.Manual => "Manual copy needed",
        RestoreModelState.Cancelled => "Cancelled",
        _ => "Failed",
    };

    /// <summary>The word for the job's state: Running, Finished, Cancelled, Failed.</summary>
    public static string Word(RestoreJobState state) => state switch
    {
        RestoreJobState.Running => "Running",
        RestoreJobState.Completed => "Finished",
        RestoreJobState.Cancelled => "Cancelled",
        _ => "Failed",
    };

    /// <summary>How many of the job's models are in each state, in the order of <see cref="RestoreModelState"/>, zeros left out.</summary>
    public static IReadOnlyList<(RestoreModelState State, int Count)> Counts(RestoreJobSnapshot job)
    {
        ArgumentNullException.ThrowIfNull(job);
        return [.. job.Models.GroupBy(m => m.State).OrderBy(g => g.Key).Select(g => (g.Key, g.Count()))];
    }

    /// <summary>"6 models: 2 ready, 1 started, 1 skipped, 1 unplaced, 1 failed." (one sentence; "No model was in the file." for none).</summary>
    public static string ByOutcome(RestoreJobSnapshot job)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (job.Models.Count == 0)
        {
            return "No model was in the file.";
        }

        string parts = string.Join(", ", Counts(job).Select(c => $"{c.Count} {Word(c.State).ToLowerInvariant()}"));
        return $"{job.Models.Count} model{(job.Models.Count == 1 ? "" : "s")}: {parts}.";
    }

    /// <summary>
    /// What a cancelled or failed restore left in place, one sentence each: the definitions it had written (they stay), the
    /// models it had not finished (their definition is there, their download or start is not), and the models it never
    /// reached. Empty for a restore that runs or finished.
    /// </summary>
    public static IReadOnlyList<string> LeftInPlace(RestoreJobSnapshot job)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (job.State is not (RestoreJobState.Cancelled or RestoreJobState.Failed))
        {
            return [];
        }

        string end = job.State == RestoreJobState.Cancelled ? "the cancel" : "the failure";
        var written = new HashSet<string>(job.Written, StringComparer.Ordinal);
        var names = job.Models.ToDictionary(m => m.Id, m => m.Name, StringComparer.Ordinal);
        var lines = new List<string>();
        if (job.Written.Count > 0)
        {
            lines.Add($"{Count(job.Written.Count, "model definition")} written before {end} stay{(job.Written.Count == 1 ? "s" : "")}: {Names(job.Written.Select(id => names.GetValueOrDefault(id, id)))}.");
        }
        else
        {
            lines.Add($"No model definition was written before {end}.");
        }

        var unfinished = job.Models.Where(m => m.State is RestoreModelState.Cancelled or RestoreModelState.Queued
            or RestoreModelState.Downloading or RestoreModelState.WaitingToStart).ToList();
        var kept = unfinished.Where(m => written.Contains(m.Id)).Select(m => m.Name).ToList();
        var never = unfinished.Where(m => !written.Contains(m.Id)).Select(m => m.Name).ToList();
        if (kept.Count > 0)
        {
            lines.Add($"{Names(kept)} {(kept.Count == 1 ? "has its" : "have their")} definition, without the download or start the restore had not finished.");
        }

        if (never.Count > 0)
        {
            lines.Add($"{Names(never)} {(never.Count == 1 ? "was" : "were")} not restored.");
        }

        return lines;
    }

    private static string Count(int n, string noun) => $"{n} {noun}{(n == 1 ? "" : "s")}";

    private static string Names(IEnumerable<string> names)
    {
        var list = names.ToList();
        return list.Count < 2 ? string.Concat(list) : $"{string.Join(", ", list.Take(list.Count - 1))} and {list[^1]}";
    }
}
