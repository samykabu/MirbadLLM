using MirbadLLM.Core;
using MirbadLLM.Orchestration.Recovery;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.Web.Components.Pages;

/// <summary>What Restore says: the steps, the parts and their effects, the confirm dialog's plan, the cancel dialog, the looks.</summary>
public partial class Restore
{
    private sealed record Step(int Number, string Key, string Name, string Summary, string? Css);

    /// <summary>One part of a restore besides the models (changes.md 7.15: each says what it does, in exact numbers).</summary>
    private sealed record Part(string Key, string Name, string Effect, bool Ticked, Action<bool> Set, bool CountsAlone = true);

    /// <summary>Saved tokens in the unlocked backup's secrets.</summary>
    private int BackupTokenCount => _secrets?.Tokens?.Count ?? 0;

    private int BackupUserCount => _secrets?.Users?.Count ?? 0;

    private bool HasSecretsToImport => (_preview?.ApiKeysNew ?? 0) > 0 || BackupTokenCount > 0;

    /// <summary>The backup's models that were running when it was made.</summary>
    private int RunningCount => _backup is { } b ? b.Models.Count(m => b.WasRunning(m.Id)) : 0;

    /// <summary>Managed systemd/Windows services in the backup, over every node.</summary>
    private int BackupUnitCount => _backup?.HostUnits?.Values.Sum(u => u.Count) ?? 0;

    private bool HasNodeSettings => _preview is { } p && (p.Nodes.Any(n => n.SettingChanges.Count > 0) || _backup?.AgentUpdatesAutomatic is not null);

    private bool ShowPlacement => _preview is { TargetNodes.Count: > 0 };

    /// <summary>
    /// The destination the restore can apply again: the encrypted settings when they hold what the share needs (an SMB
    /// password, or NFS), else an NFS description, which needs no password. Null when it cannot be applied as it stands.
    /// </summary>
    private BackupDestinationRequest? DestinationToApply =>
        _destinations is null || _backup?.BackupDestination is not { } info ? null
        : _secrets?.BackupDestination is { } kept && (kept.Kind == BackupDestinationKind.Nfs || !string.IsNullOrEmpty(kept.Password)) ? kept
        : info.Type == "nfs" ? BackupDestinationManager.FromInfo(info, null)
        : null;

    private bool NeedsServicesAuthorization =>
        (_importServices && (_backup?.HostServices is not null || BackupUnitCount > 0)) || (_applyDestination && DestinationToApply is not null);

    /// <summary>Backup nodes with models that need a target (no node here with the same uid).</summary>
    private IEnumerable<string> UnmatchedBackupNodes =>
        _preview is null || !ShowPlacement
            ? []
            : _preview.Models.Where(m => m.Placement is { NeedsTarget: true, BackupNodeId: not null })
                .Select(m => m.Placement!.BackupNodeId!).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);

    /// <summary>The parts this file can restore, each with its tick and its effect.</summary>
    private List<Part> Parts
    {
        get
        {
            var parts = new List<Part>();
            if (_preview is not { } preview || _backup is not { } backup)
            {
                return parts;
            }

            if (HasSecretsToImport)
            {
                string tokens = BackupTokenCount > 0 ? $" Imports up to {Plural(BackupTokenCount, "saved token")}; a token whose name is in use here is skipped." : "";
                parts.Add(new Part("import-keys", BackupTokenCount > 0 ? "API keys and saved tokens" : "API keys",
                    $"Adds {Plural(preview.ApiKeysNew, "key")}; the {preview.ApiKeysExisting} already here are kept, none duplicated.{tokens}",
                    _importKeys, on => _importKeys = on));
            }

            if (BackupUserCount > 0)
            {
                parts.Add(new Part("import-users", "Console users",
                    $"Adds up to {Plural(BackupUserCount, "user")} with their role and password. A user already here, or whose name or email is in use here, is skipped.",
                    _importUsers, on => _importUsers = on));
            }

            if (backup.HostServices is not null || BackupUnitCount > 0)
            {
                string units = BackupUnitCount > 0 ? $"; adds {Plural(BackupUnitCount, "managed service")} back on the nodes with the same uid, where missing" : "";
                parts.Add(new Part("import-services", "Services list",
                    $"Replaces it with the backup's {Plural(preview.HostContainers, "managed container")}{units}.", _importServices, on => _importServices = on));
            }

            if (RunningCount > 0)
            {
                parts.Add(new Part("start-running", $"Start the {Plural(RunningCount, "model")} that {(RunningCount == 1 ? "was" : "were")} running",
                    "One at a time per node, like auto-start models; one whose memory doesn't fit is left stopped. Only models ticked on the left.",
                    _startRunning, on => _startRunning = on, CountsAlone: false));
            }

            if (HasNodeSettings)
            {
                int nodes = preview.Nodes.Count(n => n.SettingChanges.Count > 0);
                string updates = backup.AgentUpdatesAutomatic is bool auto ? $"; automatic agent updates are set {(auto ? "on" : "off")}" : "";
                parts.Add(new Part("apply-node-settings", "Node settings",
                    $"{Plural(nodes, "node")} with the same uid get{(nodes == 1 ? "s" : "")} the backup's reserves, default images, starts, labels and name{updates}. Approval, pins and addresses stay.",
                    _applyNodeSettings, on => _applyNodeSettings = on));
            }

            if (backup.History is not null || _secrets?.ScenarioHistory is not null)
            {
                var history = backup.History;
                string measured = history is null ? "" : $"Adds up to {Plural(history.Benchmarks.Count + history.Tuning.Count, "benchmark and tuning result")} and {Plural(history.StartupTimes.Count, "start time")}";
                string scenarios = _secrets?.ScenarioHistory is { } s ? $"{(measured.Length > 0 ? ", and " : "Adds ")}{Plural(s.Count, "private scenario file")}" : "";
                parts.Add(new Part("import-history", "Measurements and scenario history",
                    $"{measured}{scenarios}. Records already here are kept.", _importHistory, on => _importHistory = on));
            }

            if (DestinationToApply is not null)
            {
                parts.Add(new Part("apply-destination", "Backup destination",
                    $"Connects {backup.BackupDestination!.Source} again on {HostNode}; future backups go there. If it can't be mounted, the current one stays.",
                    _applyDestination, on => _applyDestination = on));
            }

            return parts;
        }
    }

    private int PartsTicked => Parts.Count(p => p.Ticked);

    /// <summary>D-20, OP-04: a restore runs with any ticked part and no model; it is off only when nothing would be restored.</summary>
    private bool NothingTicked => _selected.Count == 0 && !Parts.Any(p => p.Ticked && p.CountsAlone);

    private string? RestoreOff =>
        NothingTicked ? "Restore is off: nothing is ticked. Tick a model or a part."
        : Job is { IsRunning: true } ? "A restore is running: wait for it, or cancel it in step 4."
        : null;

    private string ChoiceText =>
        NothingTicked ? "Nothing to restore yet."
        : _selected.Count == 0 ? $"No model: {Plural(Parts.Count(p => p.Ticked && p.CountsAlone), "part")} restored alone."
        : Parts.Count(p => p.Ticked && p.CountsAlone) is int n and > 0 ? $"{Plural(_selected.Count, "model")} and {Plural(n, "part")}." : $"{Plural(_selected.Count, "model")}.";

    private string RestoreTitle
    {
        get
        {
            int parts = Parts.Count(p => p.Ticked && p.CountsAlone);
            return _selected.Count == 0 ? $"Restore {Plural(parts, "part")}?"
                : parts == 0 ? $"Restore {Plural(_selected.Count, "model")}?"
                : $"Restore {Plural(_selected.Count, "model")} and {Plural(parts, "part")}?";
        }
    }

    private static string Plural(int n, string noun) => $"{n} {noun}{(n == 1 ? "" : "s")}";

    /// <summary>The step bar: each step a button that says what it decided (changes.md 7.11).</summary>
    private List<Step> Steps()
    {
        string file = _source switch
        {
            FileSource.Listed => $"{Short(_listed!)} · on the controller",
            FileSource.Upload => $"{Short(_uploadName ?? "file")} · uploaded",
            _ => "choose a file",
        };
        bool read = FleetFlow ? _fleetPreview is not null : _preview is not null;
        var steps = new List<Step> { new(1, "file", "File", file, _source != FileSource.None && read ? "c-done" : null) };
        if (FleetFlow)
        {
            steps.Add(new(2, "preview", "Preview", _fleetPreview is null || _backup is null ? "not read yet" : $"{(_backup.Nodes ?? []).Count} nodes · {_backup.Models.Count} models · {_secrets?.ApiKeys.Count ?? 0} API keys", read ? "c-done" : null));
            string install = _fleetPreview is null ? "after the preview"
                : !_fleetPreview.IsEmpty ? "refused: this master is not empty"
                : _secrets?.Pki is null ? "off: the backup has no CA"
                : "this master is empty";
            steps.Add(new(3, "install", "Install and restart", install, _fleetPreview is { IsEmpty: false } || (_fleetPreview is not null && _secrets?.Pki is null) ? "c-fail" : null));
            return steps;
        }

        string keys = _preview is null ? "" : !_preview.HasSecrets ? " · no keys" : _preview.SecretsUnlocked ? " · keys unlocked" : " · keys locked";
        steps.Add(new(2, "preview", "Preview", _preview is null ? "not read yet" : $"{Plural(_preview.Models.Count, "model")}{keys}", read ? "c-done" : null));
        steps.Add(new(3, "choose", "Choose", _preview is null ? "after the preview" : ChoiceText, Job is not null && read ? "c-done" : null));
        string run = Job switch
        {
            null => "starts when you confirm step 3",
            { IsRunning: true } job => $"Running · {job.Models.Count(m => m.State is not (RestoreModelState.Queued or RestoreModelState.Downloading or RestoreModelState.WaitingToStart))} of {Plural(job.Models.Count, "model")} settled",
            { State: RestoreJobState.Completed } job => $"Finished {UiFormat.ShortDate(job.FinishedAt ?? job.StartedAt)}{(job.Models.Count(m => m.State == RestoreModelState.Failed) is int f and > 0 ? $" · {Plural(f, "model")} failed" : "")}",
            { } job => $"{RestoreSummary.Word(job.State)} {UiFormat.ShortDate(job.FinishedAt ?? job.StartedAt)}",
        };
        steps.Add(new(4, "run", "Run", run, Job switch { null => null, { IsRunning: true } => "c-run", { State: RestoreJobState.Completed } => "c-done", _ => "c-fail" }));
        return steps;
    }

    /// <summary>"…20261206-141502.json": a file name cut to its distinct end, so the step bar keeps one line.</summary>
    private static string Short(string name) => name.Length <= 28 ? name : "…" + name[^24..];

    /// <summary>What the confirm dialog says will happen, in exact numbers.</summary>
    private IEnumerable<string> PlanLines()
    {
        if (_preview is null)
        {
            yield break;
        }

        var chosen = _preview.Models.Where(m => _selected.Contains(m.Model.Id)).ToList();
        int fresh = chosen.Count(m => m.Change == RestoreModelChange.New);
        int existing = chosen.Count - fresh;
        int written = fresh + (_replaceExisting ? existing : 0);
        if (chosen.Count == 0)
        {
            yield return "Writes no model definition: no model is ticked.";
        }
        else
        {
            string existingPart = existing == 0 ? "" : _replaceExisting ? $", {existing} replacing the definition here" : $"; {existing} already here are kept as they are";
            yield return $"Writes {written} model definition{(written == 1 ? "" : "s")}: {fresh} new{existingPart}.";
        }

        yield return _importKeys && _preview.ApiKeysNew > 0
            ? $"Imports {_preview.ApiKeysNew} API key{(_preview.ApiKeysNew == 1 ? "" : "s")}; keys already here are kept, none are duplicated."
            : "Leaves the API keys as they are.";

        if (_importKeys && BackupTokenCount > 0)
        {
            yield return $"Imports up to {BackupTokenCount} saved token{(BackupTokenCount == 1 ? "" : "s")}; a token whose name is already in use here is skipped.";
        }

        if (_importUsers && BackupUserCount > 0)
        {
            yield return $"Adds up to {Plural(BackupUserCount, "console user")}; users already here are kept as they are.";
        }

        if (ShowPlacement && chosen.Count > 0)
        {
            int kept = chosen.Count(m => m.Placement?.Match == RestorePlacementMatch.SameUid && !_targets.ContainsKey(m.Model.Id));
            int picked = chosen.Count(m => _targets.TryGetValue(m.Model.Id, out var t) && t is not null);
            int unplaced = chosen.Count(m => _targets.TryGetValue(m.Model.Id, out var t) ? t is null : m.Placement is { DefaultTargetNodeId: null });
            yield return $"Placement: {kept} keep their node (same uid), {picked} go to the node you picked, {unplaced} are restored unplaced.";
        }

        if (_backup?.HostServices is not null)
        {
            yield return _importServices
                ? $"Replaces the Services list with the backup's {_preview.HostContainers} managed container{(_preview.HostContainers == 1 ? "" : "s")}."
                : "Leaves the Services list as it is.";
        }

        if (_importServices && BackupUnitCount > 0)
        {
            yield return $"Adds back the backup's {BackupUnitCount} managed service{(BackupUnitCount == 1 ? "" : "s")} on the nodes with the same uid, where they are not managed already.";
        }

        if (HasNodeSettings)
        {
            int nodesToChange = _preview.Nodes.Count(n => n.SettingChanges.Count > 0);
            yield return _applyNodeSettings
                ? $"Applies the backup's settings to {nodesToChange} node{(nodesToChange == 1 ? "" : "s")} with the same uid{(_backup?.AgentUpdatesAutomatic is bool auto ? $" and sets automatic agent updates {(auto ? "on" : "off")}" : "")}; approval, pins and addresses are not touched."
                : "Leaves the node settings as they are.";
        }

        if (_backup?.History is { } history)
        {
            yield return _importHistory
                ? $"Adds up to {history.Benchmarks.Count + history.Tuning.Count} benchmark and tuning result{(history.Benchmarks.Count + history.Tuning.Count == 1 ? "" : "s")} and {history.StartupTimes.Count} start time{(history.StartupTimes.Count == 1 ? "" : "s")} that are not here; results already here are kept."
                : "Leaves the benchmark, tuning and start-time history as it is.";
        }

        if (DestinationToApply is not null)
        {
            yield return _applyDestination
                ? $"Connects the backup destination {_backup!.BackupDestination!.Source} again on {HostNode}; if it can't be mounted, the current destination stays."
                : "Leaves the backup destination as it is.";
        }

        var restoredModels = chosen.Where(m => m.Change == RestoreModelChange.New || _replaceExisting).ToList();
        var downloads = restoredModels.Where(m => !m.Manual).SelectMany(m => m.Sources.Where(s => !s.Present)).ToList();
        if (downloads.Count == 0)
        {
            yield return "Downloads nothing: every checkpoint with a source is already on disk.";
        }
        else
        {
            long total = downloads.Sum(s => s.DownloadBytes ?? 0);
            int unknown = downloads.Count(s => s.DownloadBytes is null);
            string size = unknown == 0 ? UiFormat.Bytes(total) : $"{UiFormat.Bytes(total)} plus {unknown} of unknown size";
            yield return $"Downloads {downloads.Count} checkpoint folder{(downloads.Count == 1 ? "" : "s")} from Hugging Face, one at a time: {size} in total.";
        }

        int autoStart = restoredModels.Count(m => m.Model.AutoStart && !m.Manual);
        int wasRunning = _startRunning ? restoredModels.Count(m => !m.Model.AutoStart && !m.Manual && _backup?.WasRunning(m.Model.Id) == true) : 0;
        if (autoStart > 0 && wasRunning == 0)
        {
            yield return $"Then starts the {autoStart} model{(autoStart == 1 ? "" : "s")} set to auto-start, one at a time; one whose memory budget doesn't fit is left stopped.";
        }
        else if (wasRunning > 0)
        {
            yield return $"Then starts {autoStart + wasRunning} model{(autoStart + wasRunning == 1 ? "" : "s")}: {autoStart} set to auto-start and {wasRunning} that {(wasRunning == 1 ? "was" : "were")} running when the backup was made, one at a time per node; one whose memory budget doesn't fit is left stopped.";
        }

        int manual = restoredModels.Count(m => m.Manual);
        if (manual > 0)
        {
            yield return $"{manual} model{(manual == 1 ? " has" : "s have")} no download source: copy {(manual == 1 ? "its checkpoint" : "their checkpoints")} back by hand.";
        }
    }

    /// <summary>What Cancel restore stops and what stays, from the job's rows (changes.md 7.15).</summary>
    private IEnumerable<string> CancelLines()
    {
        if (Job is not { } job)
        {
            yield break;
        }

        var downloading = job.Models.Where(m => m.State == RestoreModelState.Downloading).Select(m => m.Name).ToList();
        var waiting = job.Models.Where(m => m.State is RestoreModelState.Queued or RestoreModelState.WaitingToStart).Select(m => m.Name).ToList();
        if (downloading.Count > 0)
        {
            yield return $"The download of {UiFormat.JoinNames(downloading, "and")} stops; its definition stays, without the checkpoint.";
        }

        if (waiting.Count > 0)
        {
            yield return $"{UiFormat.JoinNames(waiting, "and")} {(waiting.Count == 1 ? "is" : "are")} not downloaded or started by this restore; start {(waiting.Count == 1 ? "it" : "them")} from Models once the files are there.";
        }

        yield return job.Written.Count > 0
            ? $"The {Plural(job.Written.Count, "model definition")} written so far and the parts in the Parts list stay restored."
            : "The parts in the Parts list stay restored.";
    }

    private static (Tone Tone, string Icon) StateLook(RestoreModelState state) => state switch
    {
        RestoreModelState.Queued => (Tone.Idle, "clock"),
        RestoreModelState.Downloading => (Tone.Busy, "download"),
        RestoreModelState.Ready => (Tone.Ready, "state-ready"),
        RestoreModelState.WaitingToStart => (Tone.Busy, "clock"),
        RestoreModelState.Started => (Tone.Ready, "play"),
        RestoreModelState.NotStarted => (Tone.Busy, "warning"),
        RestoreModelState.Skipped => (Tone.Idle, "state-stopped"),
        RestoreModelState.Unplaced => (Tone.Idle, "state-stopped"),
        RestoreModelState.Manual => (Tone.Failed, "warning"),
        RestoreModelState.Cancelled => (Tone.Idle, "stop"),
        _ => (Tone.Failed, "state-failed"),
    };

    private static Tone JobTone(RestoreJobState state) => state switch
    {
        RestoreJobState.Running => Tone.Busy,
        RestoreJobState.Completed => Tone.Ready,
        RestoreJobState.Cancelled => Tone.Idle,
        _ => Tone.Failed,
    };

    private static string JobIcon(RestoreJobState state) => state switch
    {
        RestoreJobState.Running => "state-starting",
        RestoreJobState.Completed => "state-ready",
        RestoreJobState.Cancelled => "stop",
        _ => "state-failed",
    };

    private static (Tone Tone, string Icon, string Label) PlacementLook(RestorePlacementPreview placement) => placement.Match switch
    {
        RestorePlacementMatch.SameUid => (Tone.Ready, "check", "Same node"),
        RestorePlacementMatch.Unplaced => (Tone.Idle, "state-stopped", "Unplaced"),
        _ when placement.DefaultTargetNodeId is not null => (Tone.Ready, "check", placement.DefaultTargetNodeId),
        RestorePlacementMatch.SlugOnly => (Tone.Busy, "warning", "Name only"),
        _ => (Tone.Busy, "warning", "No match"),
    };

    private static string DownloadSizeText(RestoreModelPreview m) =>
        m.DownloadSizeUnknown
            ? m.DownloadBytes > 0 ? $"at least {UiFormat.Bytes(m.DownloadBytes)}" : "size unknown"
            : UiFormat.Bytes(m.DownloadBytes);

    /// <summary>What fleet recovery installs besides identity, nodes, models and keys, in one line.</summary>
    private string FleetExtras(BackupDocument backup)
    {
        var parts = new List<string>();
        if (backup.History is { } history)
        {
            parts.Add($"{history.Benchmarks.Count + history.Tuning.Count} benchmark and tuning results, {history.StartupTimes.Count} start times");
        }

        if (backup.AgentUpdatesAutomatic is bool automatic)
        {
            parts.Add($"automatic agent updates {(automatic ? "on" : "off")}");
        }

        if (BackupUserCount > 0)
        {
            parts.Add(Plural(BackupUserCount, "console user"));
        }

        if (_secrets?.BackupDestination is { } destination)
        {
            parts.Add($"the backup destination's settings{(string.IsNullOrEmpty(destination.Password) ? "" : " and password")} (kept for later backups)");
        }

        if (BackupUnitCount > 0)
        {
            parts.Add("managed systemd/Windows services stay as the nodes keep them");
        }

        return parts.Count == 0 ? "Nothing else in this backup." : string.Join("; ", parts) + ".";
    }

    private static string FleetNodeState(BackupNode node) =>
        node.Revoked ? "Revoked" : !node.Approved ? "Pending approval" : node.Draining ? "Approved, draining" : "Approved";

    private static int ExpiredCount(BackupDocument backup) =>
        (backup.Nodes ?? []).Count(n => n.CertNotAfter is { } notAfter && notAfter <= DateTimeOffset.UtcNow && !n.Revoked);

    /// <summary>Install is off with one reason per cause (missed.md 7 item 9).</summary>
    private string? InstallOff(MasterEmptiness emptiness) =>
        !emptiness.IsEmpty && _secrets?.Pki is null ? "Install is off: this master is not empty, and the backup has no CA."
        : !emptiness.IsEmpty ? "Install is off: this master is not empty."
        : _secrets?.Pki is null ? "Install is off: the backup has no CA."
        : null;
}
