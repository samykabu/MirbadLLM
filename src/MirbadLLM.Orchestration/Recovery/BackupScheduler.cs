using System.Security.Claims;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;

namespace MirbadLLM.Orchestration.Recovery;

/// <summary>Outcome of the last scheduled (or "back up now") run since the controller started.</summary>
public sealed record BackupRunResult(DateTimeOffset At, bool Succeeded, string? FileName, long Bytes, bool HasSecrets, int Pruned, string? Error)
{
    public string? ScenarioHistoryNotice { get; init; }
}

/// <summary>What the Backup page shows about scheduled backups.</summary>
public sealed record BackupScheduleStatus(
    bool Enabled,
    string Directory,
    string DailyAt,
    bool DailyAtValid,
    int Keep,
    bool PassphraseConfigured,
    DateTimeOffset? NextRunAt,
    BackupRunResult? LastRun,
    BackupDirectoryCheck DirectoryCheck,
    IReadOnlyList<BackupFileInfo> Files)
{
    /// <summary>The name in file names as set (configuration or the saved schedule); empty = the machine name.</summary>
    public string HostName { get; init; } = "";

    /// <summary>Whether the CA goes into the encrypted part of scheduled files (only with a passphrase).</summary>
    public bool IncludeCa { get; init; } = true;

    /// <summary>True when the Backups page can save the schedule (<see cref="BackupScheduleSettings.CanSave"/>).</summary>
    public bool ScheduleEditable { get; init; }

    /// <summary>True when a schedule saved on the page is in force (else configuration).</summary>
    public bool ScheduleSaved { get; init; }

    /// <summary>What of the saved schedule could not be read (<see cref="BackupScheduleSettings.ReadProblem"/>).</summary>
    public BackupScheduleReadProblem ScheduleProblem { get; init; }
}

/// <summary>What deleting one backup file did.</summary>
public enum BackupDeleteResult
{
    /// <summary>The file is gone.</summary>
    Deleted,

    /// <summary>No backup file has that name in the directory (already gone, or not a backup file name).</summary>
    NotFound,
}

/// <summary>
/// Writes one backup a day to <see cref="BackupOptions.Directory"/> at <see cref="BackupOptions.DailyAt"/> (the
/// controller's local time), then prunes to <see cref="BackupOptions.Keep"/> files. Scheduled backups carry the
/// encrypted secrets section only when <see cref="BackupOptions.Passphrase"/> is set. Every failure — a missing or
/// read-only directory included — is logged and recorded for the UI; the service never stops the host.
/// <para>With <paramref name="schedule"/> the time, the number kept, the name in files, the CA and the passphrase are the ones
/// saved on the Backups page (configuration is the default, <see cref="BackupScheduleSettings"/>); a save wakes the daily
/// loop so the next run follows the new time.</para>
/// </summary>
/// <param name="audit">Where a deleted backup file and a schedule change are recorded (<see cref="AuditActions.BackupDelete"/>,
/// <see cref="AuditActions.BackupSchedule"/>); null = <see cref="NullAuditLog"/>.</param>
/// <param name="reauth">The fresh admin login that saving the schedule and deleting a file need, as Save destination does;
/// null = admin login is off, so both are refused.</param>
public sealed partial class BackupScheduler(
    BackupService backups,
    BackupDirectory directory,
    IOptions<BackupOptions> options,
    TimeProvider timeProvider,
    ILogger<BackupScheduler> logger,
    IBackupDestinationManager? destinations = null,
    BackupScheduleSettings? schedule = null,
    IAuditLog? audit = null,
    IAdminReauthenticator? reauth = null) : BackgroundService
{
    public const string AdminRequiredMessage = "Changing the backup schedule or deleting a backup file needs the Admin role.";

    private static readonly TimeOnly DefaultDailyAt = new(3, 0);

    private readonly SemaphoreSlim _runGate = new(1, 1);
    private readonly Lock _sleepGate = new();
    private CancellationTokenSource? _sleep;
    private BackupRunResult? _lastRun;
    private DateTimeOffset? _nextRunAt;

    public BackupRunResult? LastRun => _lastRun;

    private BackupOptions Current => (schedule ?? options).Value;

    public BackupScheduleStatus GetStatus()
    {
        var o = Current;
        return new BackupScheduleStatus(
            directory.Enabled,
            directory.Path,
            o.DailyAt,
            o.ParsedDailyAt is not null,
            o.Keep,
            !string.IsNullOrEmpty(o.Passphrase),
            directory.Enabled ? _nextRunAt ?? NextRun(timeProvider.GetLocalNow(), o.ParsedDailyAt ?? DefaultDailyAt, timeProvider.LocalTimeZone) : null,
            _lastRun,
            directory.Check(),
            directory.List())
        {
            HostName = o.HostName ?? "",
            IncludeCa = o.IncludeCa,
            ScheduleEditable = schedule?.CanSave == true,
            ScheduleSaved = schedule?.Saved == true,
            ScheduleProblem = schedule?.ReadProblem ?? BackupScheduleReadProblem.None,
        };
    }

    /// <summary>
    /// Checks the signed-in session (<paramref name="user"/>), keeps the schedule saved on the Backups page, records it in the
    /// audit log as <paramref name="actor"/> (what changed; for the passphrase only set, changed, removed or unchanged) and
    /// moves the next run to its time.
    /// </summary>
    /// <exception cref="AdminReauthenticationException">Admin login is off, or no signed-in session.</exception>
    /// <exception cref="ArgumentException">A value is not valid (the message is the page's sentence), or no caller.</exception>
    /// <exception cref="InvalidOperationException">This master cannot keep a schedule.</exception>
    /// <exception cref="IOException">The file could not be written (after its audit line).</exception>
    public async Task SaveScheduleAsync(BackupScheduleChange change, ClaimsPrincipal? user, string actor, CancellationToken ct = default)
    {
        RoleGate.Demand(UserRole.Admin);
        ArgumentNullException.ThrowIfNull(change);
        RequireCaller(user, actor, "schedule save");
        if (schedule is null)
        {
            throw new InvalidOperationException("This master takes its backup schedule from configuration (MirbadLLM:Backup) only.");
        }

        string passphrase = change.RemovePassphrase ? "passphrase removed"
            : string.IsNullOrEmpty(change.NewPassphrase) ? "passphrase unchanged"
            : string.IsNullOrEmpty(Current.Passphrase) ? "passphrase set" : "passphrase changed";
        string detail = $"daily at {change.DailyAt.Trim()}, keep {change.Keep}, name in files {(string.IsNullOrWhiteSpace(change.HostName) ? "the machine name" : change.HostName.Trim())}, " +
            $"CA {(change.IncludeCa ? "included" : "left out")}, {passphrase}";
        try
        {
            schedule.Save(change);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await WriteAuditAsync(actor, AuditActions.BackupSchedule, ScheduleTarget, AuditResults.Failed, $"schedule not saved: {ex.GetType().Name}", ct).ConfigureAwait(false);
            throw;
        }

        Log.ScheduleSaved(logger, change.DailyAt, change.Keep);
        await WriteAuditAsync(actor, AuditActions.BackupSchedule, ScheduleTarget, AuditResults.Succeeded, detail, ct).ConfigureAwait(false);
        WakeTheDailyLoop();
    }

    /// <summary>
    /// Checks the signed-in session, deletes the schedule saved on the Backups page so configuration applies again ("Use
    /// configuration again"), records it in the audit log as <paramref name="actor"/> and moves the next run to the configured time.
    /// </summary>
    /// <exception cref="AdminReauthenticationException">Admin login is off, or no signed-in session.</exception>
    /// <exception cref="ArgumentException">No caller.</exception>
    /// <exception cref="InvalidOperationException">This master cannot keep a schedule.</exception>
    /// <exception cref="IOException">The file could not be deleted (after its audit line).</exception>
    public async Task UseConfigurationAsync(ClaimsPrincipal? user, string actor, CancellationToken ct = default)
    {
        RoleGate.Demand(UserRole.Admin);
        RequireCaller(user, actor, "schedule reset");
        if (schedule is null)
        {
            throw new InvalidOperationException("This master takes its backup schedule from configuration (MirbadLLM:Backup) only.");
        }

        try
        {
            schedule.Clear();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await WriteAuditAsync(actor, AuditActions.BackupSchedule, ScheduleTarget, AuditResults.Failed, $"saved schedule not removed: {ex.GetType().Name}", ct).ConfigureAwait(false);
            throw;
        }

        var o = Current;
        Log.ScheduleCleared(logger, o.DailyAt, o.Keep);
        await WriteAuditAsync(actor, AuditActions.BackupSchedule, ScheduleTarget, AuditResults.Succeeded,
            $"saved schedule removed: configuration applies (daily at {o.DailyAt}, keep {o.Keep}, {(string.IsNullOrEmpty(o.Passphrase) ? "no passphrase" : "its passphrase")})", ct).ConfigureAwait(false);
        WakeTheDailyLoop();
    }

    private const string ScheduleTarget = "backup schedule";

    /// <summary>The fresh admin login (<see cref="BackupDestinationManager.RequireAdmin(IAdminReauthenticator?, ClaimsPrincipal?, ILogger, string, string)"/>) and a known caller for the audit line.</summary>
    private void RequireCaller(ClaimsPrincipal? user, string actor, string change)
    {
        BackupDestinationManager.RequireAdmin(reauth, user, logger, change, AdminRequiredMessage);
        ArgumentException.ThrowIfNullOrWhiteSpace(actor);
    }

    private Task WriteAuditAsync(string actor, string action, string target, string result, string detail, CancellationToken ct) =>
        (audit ?? NullAuditLog.Instance).WriteAsync(new AuditRecord
        {
            Time = timeProvider.GetUtcNow(), Actor = actor, Action = action, Target = target, Result = result, Detail = detail,
        }, ct);

    private void WakeTheDailyLoop()
    {
        _nextRunAt = null;
        CancellationTokenSource? sleeping;
        lock (_sleepGate)
        {
            sleeping = _sleep;
        }

        try
        {
            sleeping?.Cancel(); // the daily loop wakes and waits for the new time
        }
        catch (ObjectDisposedException)
        {
            // The loop already moved on; it reads the new time on its next turn.
        }
    }

    /// <summary>
    /// Checks the signed-in session (<paramref name="user"/>), then deletes one backup file of the directory (changes.md 7.3),
    /// never while a run writes or prunes, and records it in the audit log as <paramref name="actor"/>: succeeded, refused (no
    /// such file) or failed (the file could not be deleted). Only a bare backup file name inside the directory is accepted
    /// (<see cref="BackupDirectory.Resolve"/>).
    /// </summary>
    /// <exception cref="AdminReauthenticationException">Admin login is off, or no signed-in session.</exception>
    /// <exception cref="ArgumentException">No caller.</exception>
    /// <exception cref="IOException">The file could not be deleted (after its audit line).</exception>
    /// <exception cref="UnauthorizedAccessException">The directory does not let MirbadLLM delete it (after its audit line).</exception>
    public async Task<BackupDeleteResult> DeleteFileAsync(string name, ClaimsPrincipal? user, string actor, CancellationToken ct = default)
    {
        RoleGate.Demand(UserRole.Admin);
        RequireCaller(user, actor, "file delete");
        await _runGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            bool deleted;
            try
            {
                deleted = directory.Delete(name);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.DeleteFailed(logger, ex, name);
                await WriteAuditAsync(AuditResults.Failed, $"backup file not deleted: {ex.GetType().Name}").ConfigureAwait(false);
                throw;
            }

            await WriteAuditAsync(deleted ? AuditResults.Succeeded : AuditResults.Refused, deleted ? "backup file deleted" : "no such backup file").ConfigureAwait(false);
            if (deleted)
            {
                Log.FileDeleted(logger, name);
            }

            return deleted ? BackupDeleteResult.Deleted : BackupDeleteResult.NotFound;
        }
        finally
        {
            _runGate.Release();
        }

        Task WriteAuditAsync(string result, string detail) =>
            this.WriteAuditAsync(actor, AuditActions.BackupDelete, BackupDirectory.IsBackupFileName(name) ? name : "(not a backup file name)", result, detail, ct);
    }

    /// <summary>Writes a backup to the directory now and prunes. Never throws for an I/O problem: it is in the result.</summary>
    public async Task<BackupRunResult> RunNowAsync(CancellationToken ct = default)
    {
        RoleGate.Demand(UserRole.Admin);
        await _runGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            BackupRunResult result;
            // Re-checked on every run: a NAS share can come and go between runs.
            string? destinationProblem = destinations is null ? null : await destinations.CheckBeforeBackupAsync(ct).ConfigureAwait(false);
            var check = directory.Check();
            if (destinationProblem is not null)
            {
                result = new BackupRunResult(timeProvider.GetUtcNow(), false, null, 0, false, 0, destinationProblem);
                Log.BackupFailed(logger, null, destinationProblem);
            }
            else if (!check.Ready)
            {
                result = new BackupRunResult(timeProvider.GetUtcNow(), false, null, 0, false, 0, check.Problem);
                Log.BackupFailed(logger, null, check.Problem ?? "directory not ready");
            }
            else
            {
                try
                {
                    var document = await backups.CreateAsync(Current.Passphrase, ct).ConfigureAwait(false);
                    var file = await directory.WriteAsync(BackupService.FileName(document), BackupService.Serialize(document), ct).ConfigureAwait(false);
                    int pruned = directory.Prune(Current.Keep);
                    result = new BackupRunResult(timeProvider.GetUtcNow(), true, file.Name, file.Bytes, document.Secrets is not null, pruned, null)
                    {
                        ScenarioHistoryNotice = document.ScenarioHistoryNotice,
                    };
                    Log.BackupWritten(logger, file.Name, file.Bytes, pruned);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    result = new BackupRunResult(timeProvider.GetUtcNow(), false, null, 0, false, 0, $"The backup was not written. {FailureText.Of(ex)}");
                    Log.BackupFailed(logger, ex, ex.Message);
                }
            }

            _lastRun = result;
            return result;
        }
        finally
        {
            _runGate.Release();
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!directory.Enabled)
        {
            Log.SchedulerDisabled(logger);
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using (var sleep = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken))
                {
                    lock (_sleepGate)
                    {
                        _sleep = sleep;
                    }

                    try
                    {
                        // Read on every turn, after the sleep is stored: a save from now on wakes this wait.
                        var at = Current.ParsedDailyAt;
                        if (at is null)
                        {
                            Log.InvalidDailyAt(logger, Current.DailyAt);
                        }

                        var now = timeProvider.GetLocalNow();
                        var next = NextRun(now, at ?? DefaultDailyAt, timeProvider.LocalTimeZone);
                        _nextRunAt = next;
                        await Task.Delay(next - now, timeProvider, sleep.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
                    {
                        continue; // the schedule was saved: wait for its time instead
                    }
                    finally
                    {
                        lock (_sleepGate)
                        {
                            _sleep = null;
                        }
                    }
                }

                await RunNowAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // Never let a backup problem stop the host; RunNowAsync already records its own failures, so this
                // is only reached by something unexpected. Pause a minute so a persistent fault can't spin.
                Log.BackupFailed(logger, ex, ex.Message);
                try
                {
                    await Task.Delay(TimeSpan.FromMinutes(1), timeProvider, stoppingToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    public override void Dispose()
    {
        _runGate.Dispose();
        base.Dispose();
    }

    /// <summary>
    /// The next wall-clock <paramref name="at"/> in <paramref name="zone"/> strictly after <paramref name="now"/>
    /// (today if it is still ahead, otherwise tomorrow), with that day's UTC offset.
    /// </summary>
    public static DateTimeOffset NextRun(DateTimeOffset now, TimeOnly at, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(zone);
        var local = TimeZoneInfo.ConvertTime(now, zone);
        var candidate = local.Date + at.ToTimeSpan();
        if (candidate <= local.DateTime)
        {
            candidate = candidate.AddDays(1);
        }

        return new DateTimeOffset(candidate, zone.GetUtcOffset(candidate));
    }

    private static partial class Log
    {
        [LoggerMessage(Level = LogLevel.Information, Message = "Backup: wrote {FileName} ({Bytes} bytes), pruned {Pruned} old file(s).")]
        public static partial void BackupWritten(ILogger logger, string fileName, long bytes, int pruned);

        [LoggerMessage(Level = LogLevel.Warning, Message = "Backup: scheduled backup failed: {Reason}")]
        public static partial void BackupFailed(ILogger logger, Exception? exception, string reason);

        [LoggerMessage(Level = LogLevel.Information, Message = "Backup: scheduled backups are off (MirbadLLM:Backup:Directory is empty).")]
        public static partial void SchedulerDisabled(ILogger logger);

        [LoggerMessage(Level = LogLevel.Warning, Message = "Backup: MirbadLLM:Backup:DailyAt '{DailyAt}' is not HH:mm; using 03:00.")]
        public static partial void InvalidDailyAt(ILogger logger, string dailyAt);

        [LoggerMessage(Level = LogLevel.Information, Message = "Backup: schedule saved on the Backups page: daily at {DailyAt}, keep {Keep}.")]
        public static partial void ScheduleSaved(ILogger logger, string dailyAt, int keep);

        [LoggerMessage(Level = LogLevel.Information, Message = "Backup: saved schedule removed on the Backups page; configuration applies: daily at {DailyAt}, keep {Keep}.")]
        public static partial void ScheduleCleared(ILogger logger, string dailyAt, int keep);

        [LoggerMessage(Level = LogLevel.Information, Message = "Backup: deleted {FileName} from the backup directory.")]
        public static partial void FileDeleted(ILogger logger, string fileName);

        [LoggerMessage(Level = LogLevel.Warning, Message = "Backup: could not delete {FileName}.")]
        public static partial void DeleteFailed(ILogger logger, Exception exception, string fileName);
    }
}
