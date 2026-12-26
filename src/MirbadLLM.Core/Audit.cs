namespace MirbadLLM.Core;

/// <summary>
/// One line of the master's audit log, <c>{DataPath}/audit/{yyyy-MM}.jsonl</c> (design §10.5; P2, frozen by MN-101, D73;
/// written by MN-116's <c>JsonlAuditLog</c> with <see cref="MasterStateJson.Options"/> on one line). One record per
/// mutating action; never holds a secret (no tokens, passwords, passphrases, HF tokens or key material).
/// </summary>
public sealed record AuditRecord
{
    /// <summary>When the action finished (or was refused).</summary>
    public required DateTimeOffset Time { get; init; }

    /// <summary>Who: <see cref="AuditActors.Admin"/>(session hash), <see cref="AuditActors.ApiCaller"/>(ip), or a <c>system:*</c> actor.</summary>
    public required string Actor { get; init; }

    /// <summary>What: an <see cref="AuditActions"/> value.</summary>
    public required string Action { get; init; }

    /// <summary>Node concerned, when any.</summary>
    public string? NodeId { get; init; }

    /// <summary>Model concerned, when any.</summary>
    public string? ModelId { get; init; }

    /// <summary>Agent operation id, so master and agent lines join (design §10.5).</summary>
    public string? OperationId { get; init; }

    /// <summary>Other target (folder, unit, rotation id, takeover id), when any.</summary>
    public string? Target { get; init; }

    /// <summary>An <see cref="AuditResults"/> value.</summary>
    public required string Result { get; init; }

    /// <summary>Error code (<c>ErrorCodes</c>) of a failed or refused action.</summary>
    public string? ErrorCode { get; init; }

    /// <summary>Short non-secret detail ("unplaced 2 models", "epoch 7 → 9").</summary>
    public string? Detail { get; init; }
}

/// <summary>Actor values of <see cref="AuditRecord.Actor"/> (design §10.5).</summary>
public static class AuditActors
{
    /// <summary>System auto-start (boot or on-request).</summary>
    public const string SystemAutoStart = "system:autostart";

    /// <summary>A model stopped after its idle limit (<see cref="ModelDefinition.IdleStopMinutes"/>).</summary>
    public const string SystemIdleStop = "system:idle-stop";

    /// <summary>A model stopped to make room for a start on request (<see cref="ModelDefinition.StopToMakeRoom"/>).</summary>
    public const string SystemMakeRoom = "system:make-room";

    /// <summary>A restore job.</summary>
    public const string SystemRestore = "system:restore";

    /// <summary>A benchmark or tuning job.</summary>
    public const string SystemJob = "system:job";

    /// <summary>A move record.</summary>
    public const string SystemMove = "system:move";

    /// <summary>Certificate renewal and CA rotation driven by the master.</summary>
    public const string SystemPki = "system:pki";

    /// <summary>Configuration at boot (the takeover option or flag file).</summary>
    public const string Config = "config";

    /// <summary>An admin session: <c>admin:{sha256 of the session id, 12 hex}</c>.</summary>
    public static string Admin(string sessionHash) => "admin:" + sessionHash;

    /// <summary>The prefix of a console user's actor.</summary>
    public const string UserPrefix = "user:";

    /// <summary>A signed-in console user: <c>user:{id}</c>, shown as the user name.</summary>
    public static string User(string userId) => UserPrefix + userId;

    /// <summary>An API caller without a session: <c>api:{ip}</c>.</summary>
    public static string ApiCaller(string ip) => "api:" + ip;
}

/// <summary>Action values of <see cref="AuditRecord.Action"/> (design §10.5). Dotted <c>{object}.{verb}</c>.</summary>
public static class AuditActions
{
    /// <summary>Model created.</summary>
    public const string ModelCreate = "model.create";

    /// <summary>Model definition saved.</summary>
    public const string ModelUpdate = "model.update";

    /// <summary>Model deleted.</summary>
    public const string ModelDelete = "model.delete";

    /// <summary>Model started.</summary>
    public const string ModelStart = "model.start";

    /// <summary>Model stopped.</summary>
    public const string ModelStop = "model.stop";

    /// <summary>Model restarted.</summary>
    public const string ModelRestart = "model.restart";

    /// <summary>Move started.</summary>
    public const string ModelMove = "model.move";

    /// <summary>Move force-committed.</summary>
    public const string ModelMoveForceCommit = "model.move.force-commit";

    /// <summary>Model unplaced.</summary>
    public const string ModelUnplace = "model.unplace";

    /// <summary>Join or rekey token created.</summary>
    public const string NodeJoinToken = "node.join-token";

    /// <summary>Node enrolled (or re-paired with rekey).</summary>
    public const string NodeEnroll = "node.enroll";

    /// <summary>Node approved.</summary>
    public const string NodeApprove = "node.approve";

    /// <summary>Pending node rejected.</summary>
    public const string NodeReject = "node.reject";

    /// <summary>Drain set.</summary>
    public const string NodeDrain = "node.drain";

    /// <summary>Drain cleared.</summary>
    public const string NodeUndrain = "node.undrain";

    /// <summary>Node settings patched.</summary>
    public const string NodeUpdate = "node.update";

    /// <summary>Node revoked.</summary>
    public const string NodeRevoke = "node.revoke";

    /// <summary>A node's agent updated from the master (docs/multinode/agent-updates.md).</summary>
    public const string NodeAgentUpdate = "node.agent-update";

    /// <summary>The fleet's automatic agent updates turned on or off.</summary>
    public const string AgentUpdateSettings = "agent-updates.settings";

    /// <summary>A stable name saved or deleted (the name is the target).</summary>
    public const string StableNames = "stable-names.settings";

    /// <summary>The Model Almanac publisher credential of this installation dropped (Unpair) or replaced (Pair again).</summary>
    public const string AlmanacUnpair = "almanac.unpair";

    /// <summary>Agent certificate rotated.</summary>
    public const string NodeRotateCert = "node.rotate-cert";

    /// <summary>Takeover performed.</summary>
    public const string FencingTakeover = "fencing.takeover";

    /// <summary>Takeover continued for a returning node.</summary>
    public const string FencingContinue = "fencing.continue";

    /// <summary>CA rotation started, advanced or closed.</summary>
    public const string PkiCaRotation = "pki.ca-rotation";

    /// <summary>Benchmark or tuning job started or cancelled.</summary>
    public const string Job = "job";

    /// <summary>A saved benchmark or tuning run deleted (the run id is the target, the kind the detail).</summary>
    public const string RunDelete = "run.delete";

    /// <summary>A saved benchmark or tuning run archived (the run id is the target).</summary>
    public const string RunArchive = "run.archive";

    /// <summary>A saved benchmark or tuning run brought back from the archive.</summary>
    public const string RunUnarchive = "run.unarchive";

    /// <summary>A scenario deleted with the results made from it (the detail counts them).</summary>
    public const string ScenarioDelete = "scenario.delete";

    /// <summary>A scenario archived.</summary>
    public const string ScenarioArchive = "scenario.archive";

    /// <summary>A scenario brought back from the archive.</summary>
    public const string ScenarioUnarchive = "scenario.unarchive";

    /// <summary>One scenario result, one job or the records without a job deleted from the Evidence Board or the Results library.</summary>
    public const string EvidenceDelete = "evidence.delete";

    /// <summary>The Evidence Board cleared.</summary>
    public const string EvidenceClear = "evidence.clear";

    /// <summary>A model's error cleared from its current state (the detail keeps the error).</summary>
    public const string ModelClearError = "model.clear-error";

    /// <summary>Download started or cancelled.</summary>
    public const string Download = "download";

    /// <summary>Model folder deleted.</summary>
    public const string FolderDelete = "folder.delete";

    /// <summary>Host service or container action.</summary>
    public const string HostService = "host-service";

    /// <summary>Backup restored (either mode).</summary>
    public const string Restore = "restore";

    /// <summary>A backup file deleted from the backup directory on the Backups page (the file name is the target).</summary>
    public const string BackupDelete = "backup.delete";

    /// <summary>The backup schedule saved on the Backups page, or its saved file removed (never a passphrase, only whether it changed).</summary>
    public const string BackupSchedule = "backup.schedule";

    /// <summary>API key created, revoked or deleted.</summary>
    public const string ApiKey = "api-key";

    /// <summary>The admin password signed the first Admin in although they have a password of their own, or although the users could not be read.</summary>
    public const string UserEmergencySignIn = "user.emergency-sign-in";

    /// <summary>A console user added (the user id is the target of every <c>user.*</c> action).</summary>
    public const string UserCreate = "user.create";

    /// <summary>A console user's role changed.</summary>
    public const string UserRole = "user.role";

    /// <summary>A console user turned on or off.</summary>
    public const string UserEnabled = "user.enabled";

    /// <summary>A link to set a password made for a console user (never the link).</summary>
    public const string UserLink = "user.link";

    /// <summary>A console user's password set or changed.</summary>
    public const string UserPassword = "user.password";

    /// <summary>A console user's email changed.</summary>
    public const string UserEmail = "user.email";
}

/// <summary>Result values of <see cref="AuditRecord.Result"/>.</summary>
public static class AuditResults
{
    /// <summary>Done.</summary>
    public const string Succeeded = "succeeded";

    /// <summary>Tried and failed.</summary>
    public const string Failed = "failed";

    /// <summary>Refused before anything ran (validation, busy, re-auth).</summary>
    public const string Refused = "refused";

    /// <summary>Accepted; the outcome follows asynchronously (an agent operation).</summary>
    public const string Accepted = "accepted";

    /// <summary>Outcome could not be verified (including inconclusive capability probes).</summary>
    public const string Unknown = "unknown";

    public static string ForProbe(DeploymentProbeState state) => state switch
    {
        DeploymentProbeState.Supported => Succeeded,
        DeploymentProbeState.Failed => Failed,
        _ => Unknown,
    };
}

/// <summary>A read of recent audit lines (node detail "Recent commands", design §12.1).</summary>
public sealed record AuditQuery
{
    /// <summary>Only lines about this node.</summary>
    public string? NodeId { get; init; }

    /// <summary>Only lines about this model.</summary>
    public string? ModelId { get; init; }

    /// <summary>Only lines at or after this time.</summary>
    public DateTimeOffset? Since { get; init; }

    /// <summary>Most lines returned, newest first.</summary>
    public int Max { get; init; } = 50;
}

/// <summary>
/// The master's audit log (design §10.5), implemented by MN-116 over <c>{DataPath}/audit/{yyyy-MM}.jsonl</c> (one file per
/// month, kept <see cref="AuditLogFiles.RetentionMonths"/> months). Writing must never fail the action it records: an implementation logs
/// and drops a line it cannot write. <see cref="NullAuditLog"/> is the default until the composition (MN-130) registers it.
/// </summary>
public interface IAuditLog
{
    /// <summary>Appends one line (flushed). Never throws for I/O errors.</summary>
    Task WriteAsync(AuditRecord record, CancellationToken ct = default);

    /// <summary>Recent lines matching <paramref name="query"/>, newest first.</summary>
    Task<IReadOnlyList<AuditRecord>> ReadAsync(AuditQuery query, CancellationToken ct = default);
}

/// <summary>Where the audit log lives (design §10.5).</summary>
public static class AuditLogFiles
{
    /// <summary>Directory under the data path.</summary>
    public const string DirectoryName = "audit";

    /// <summary>Months of audit files kept.</summary>
    public const int RetentionMonths = 12;

    /// <summary>The file of the month of <paramref name="time"/> (UTC): <c>{yyyy-MM}.jsonl</c>.</summary>
    public static string FileNameFor(DateTimeOffset time) =>
        time.UtcDateTime.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture) + ".jsonl";
}

/// <summary>An <see cref="IAuditLog"/> that keeps nothing (the default before MN-116/MN-130).</summary>
public sealed class NullAuditLog : IAuditLog
{
    /// <summary>The shared instance.</summary>
    public static NullAuditLog Instance { get; } = new();

    /// <inheritdoc/>
    public Task WriteAsync(AuditRecord record, CancellationToken ct = default) => Task.CompletedTask;

    /// <inheritdoc/>
    public Task<IReadOnlyList<AuditRecord>> ReadAsync(AuditQuery query, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<AuditRecord>>([]);
}
