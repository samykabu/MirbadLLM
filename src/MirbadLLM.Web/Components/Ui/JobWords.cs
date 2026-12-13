using System.Globalization;
using MirbadLLM.Orchestration.Benchmarking;

namespace MirbadLLM.Web.Components.Ui;

/// <summary>A state word with its tone and icon (KIT rule 6: never colour alone).</summary>
public readonly record struct StateWord(string Word, Tone Tone, string Icon);

/// <summary>
/// The words of a job, its serving restoration and its trials, as the area's status vocabulary has them
/// (changes.md 4.18, 4.19, 4.24, 4.27; review EB-03, EB-07, EB-10): one word per state, the same on the job bar, the
/// job switcher, All jobs and the trial grid. The product's own words map onto them: Verified is Restored, No changes
/// is Not needed, Operator takeover is With the operator, Recovery required is Needs recovery, and a job that lost its
/// runner while restoring reads Not verified.
/// </summary>
public static class JobWords
{
    /// <summary>The job's outcome: Running, Queued, Completed, Partial, Failed, Cancelled or Interrupted.</summary>
    public static StateWord State(JobGroup group)
    {
        ArgumentNullException.ThrowIfNull(group);
        if (group.Job is not { } job)
        {
            return group.State == JobOutcomeState.Running ? new("Running", Tone.Busy, "state-starting") : new("Saved records", Tone.Idle, "archive");
        }

        if (group.Stale)
        {
            return new("Interrupted", Tone.Failed, "state-failed");
        }

        if (group.State == JobOutcomeState.Running)
        {
            return job.Evaluation == "Queued" ? new("Queued", Tone.Idle, "clock") : new("Running", Tone.Busy, "state-starting");
        }

        return job.Evaluation switch
        {
            "Completed" => new("Completed", Tone.Ready, "state-ready"),
            "Partial" => new("Partial", Tone.Busy, "warning"),
            "Cancelled" => new("Cancelled", Tone.Idle, "state-stopped"),
            "Interrupted" => new("Interrupted", Tone.Failed, "state-failed"),
            "Failed" => new("Failed", Tone.Failed, "state-failed"),
            var other => new(other, Tone.Idle, "info"),
        };
    }

    /// <summary>
    /// The job's serving restoration. A job that lost its runner while its restoration was pending reads Not verified
    /// (it is not known whether the serving set came back); a recorded failure, or a deployment the board reads as
    /// needing recovery, reads Needs recovery.
    /// </summary>
    public static StateWord Restoration(JobGroup group)
    {
        ArgumentNullException.ThrowIfNull(group);
        if (group.Job is not { } job)
        {
            return group.Models.Any(m => m.Restoration == RestorationState.Failed)
                ? new("Needs recovery", Tone.Failed, "state-failed") : new("Nothing pending", Tone.Idle, "state-stopped");
        }

        if (group.Stale && job.Restoration is "Pending" or "Restoring")
        {
            return new("Not verified", Tone.Busy, "warning");
        }

        if (job.Restoration == JobRecovery.RecoveryRequired || group.Models.Any(m => m.Restoration == RestorationState.Failed))
        {
            return new("Needs recovery", Tone.Failed, "state-failed");
        }

        return job.Restoration switch
        {
            "No changes" => new("Not needed", Tone.Idle, "state-stopped"),
            "Pending" => new("Pending", Tone.Idle, "clock"),
            "Restoring" => new("Restoring", Tone.Busy, "state-starting"),
            "Verified" => new("Restored", Tone.Ready, "state-ready"),
            "Operator takeover" => new("With the operator", Tone.Busy, "user"),
            var other => new(other, Tone.Idle, "info"),
        };
    }

    /// <summary>One deployment's serving restoration; <paramref name="stale"/> turns an unproven restoration into Not verified.</summary>
    public static StateWord Restoration(RestorationState state, bool stale = false) => state switch
    {
        RestorationState.NotNeeded => new("Not needed", Tone.Idle, "state-stopped"),
        RestorationState.Clear => new("Nothing pending", Tone.Idle, "state-stopped"),
        RestorationState.Pending => new("Pending", Tone.Idle, "clock"),
        RestorationState.Restoring => new("Restoring", Tone.Busy, "state-starting"),
        RestorationState.Restored => new("Restored", Tone.Ready, "state-ready"),
        RestorationState.Settled => new("Settled, not verified", Tone.Busy, "warning"),
        RestorationState.Handover => new("With the operator", Tone.Busy, "user"),
        _ => stale ? new("Not verified", Tone.Busy, "warning") : new("Needs recovery", Tone.Failed, "state-failed"),
    };

    /// <summary>A trial: Queued, Running, Done, Failed, Skipped or Not reached.</summary>
    public static StateWord Trial(TrialCellState state) => state switch
    {
        TrialCellState.Done => new("Done", Tone.Ready, "state-ready"),
        TrialCellState.Running => new("Running", Tone.Busy, "state-starting"),
        TrialCellState.Queued => new("Queued", Tone.Idle, "clock"),
        TrialCellState.Failed => new("Failed", Tone.Failed, "state-failed"),
        TrialCellState.Skipped => new("Skipped", Tone.Idle, "state-stopped"),
        _ => new("Not reached", Tone.Idle, "state-stopped"),
    };

    /// <summary>A job needs the operator: its outcome is Failed, Partial or Interrupted, or its serving set is not back.</summary>
    public static bool NeedsAttention(JobGroup group)
    {
        ArgumentNullException.ThrowIfNull(group);
        if (group.Job is null || group.State == JobOutcomeState.Running)
        {
            return group.Job is null && group.Models.Any(m => m.Restoration == RestorationState.Failed);
        }

        return group.Stale || group.Job.Evaluation is "Failed" or "Partial" or "Interrupted" || Restoration(group).Word == "Needs recovery";
    }

    /// <summary>"Ledger suite · 2026-12-12 09:30", or "Standalone records".</summary>
    public static string Title(JobGroup group)
    {
        ArgumentNullException.ThrowIfNull(group);
        return group.Job is { } job ? JobRecovery.Title(job) : "Standalone records";
    }

    /// <summary>
    /// The short id of a job or a revision: its last eight hex digits. The first eight are shared by the built-in
    /// scenarios (and by the demo's jobs), so they do not tell two apart (as the runner decided for revisions).
    /// </summary>
    public static string ShortId(Guid id) => id.ToString("N")[^8..];

    /// <summary>"4K" for a whole number of kibitokens, else "6,000".</summary>
    public static string Tokens(int window) => window % 1024 == 0
        ? $"{(window / 1024).ToString(CultureInfo.InvariantCulture)}K"
        : window.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>"4K·2", or "whole 4K window" for a window recorded as one cell.</summary>
    public static string Cell(int window, int repetition) =>
        repetition == 0 ? $"whole {Tokens(window)} window" : $"{Tokens(window)}·{repetition.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>A rate or a time without trailing zeros ("48.6", "117").</summary>
    public static string Num(double? value) => value is { } v ? v.ToString(v >= 100 ? "0" : "0.#", CultureInfo.InvariantCulture) : "—";

    /// <summary>"3 trials", "1 trial".</summary>
    public static string Plural(int n, string noun) => $"{n.ToString(CultureInfo.InvariantCulture)} {noun}{(n == 1 ? "" : "s")}";
}
