using System.Collections.Concurrent;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Recovery;
using MirbadLLM.UnitTests.HostServices;
using MirbadLLM.UnitTests.Router.Fakes;
using FakeModelRegistry = MirbadLLM.UnitTests.Web.Fakes.FakeModelRegistry;

#pragma warning disable CA1707, xUnit1051 // underscore test names; TestContext.Current.CancellationToken forwarding not required for these hand-written fakes.

namespace MirbadLLM.UnitTests.Recovery;

/// <summary>
/// The backend of redesign phase 7's Backups and Restore (changes.md 7.2, 7.3, 7.8, 7.12, 7.18): the schedule saved on the
/// page, deleting a backup file, reading a listed file for a restore, the kept SMB password, and a restore's summary.
/// </summary>
public sealed class BackupPhase7Tests : IDisposable
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mirbadllm-tests-" + Guid.NewGuid().ToString("N"));
    private readonly EphemeralDataProtectionProvider _protection = new();

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private string Data => Path.Combine(_root, "data");

    private string BackupDir => Path.Combine(_root, "backups");

    private static IOptions<BackupOptions> Configured(string directory, string? passphrase = null) =>
        Options.Create(new BackupOptions { Directory = directory, DailyAt = "03:00", Keep = 14, Passphrase = passphrase, HostName = "dgx" });

    // ---------------------------------------------------------------- the schedule (7.2)

    [Fact]
    public void Schedule_WithoutASavedFile_IsConfiguration_SoAMasterFromBeforeThisPhaseRunsAsBefore()
    {
        var configured = Configured(BackupDir, "from configuration");
        var settings = new BackupScheduleSettings(configured, Data, _protection);

        Assert.True(settings.CanSave);
        Assert.False(settings.Saved);
        Assert.Same(configured.Value, settings.Value);

        // A master with no data folder (or no Data Protection) keeps configuration and cannot save.
        var none = new BackupScheduleSettings(configured, null, _protection);
        Assert.False(none.CanSave);
        Assert.Throws<InvalidOperationException>(() => none.Save(new BackupScheduleChange("04:00", 7, null, true)));
        Assert.Equal("03:00", none.Value.DailyAt);
    }

    [Fact]
    public void Schedule_Saved_OverridesConfiguration_AndKeepsThePassphraseEncrypted()
    {
        var settings = new BackupScheduleSettings(Configured(BackupDir), Data, _protection);
        int changed = 0;
        settings.Changed += () => changed++;

        settings.Save(new BackupScheduleChange("04:30", 7, "rack", IncludeCa: false, NewPassphrase: "a new passphrase 42"));

        Assert.Equal(1, changed);
        Assert.True(settings.Saved);
        var effective = settings.Value;
        Assert.Equal(("04:30", 7, "rack", false, "a new passphrase 42"), (effective.DailyAt, effective.Keep, effective.HostName, effective.IncludeCa, effective.Passphrase));
        Assert.Equal(BackupDir, effective.Directory); // the folder stays configuration's
        string file = File.ReadAllText(Path.Combine(Data, BackupScheduleSettings.FileName));
        Assert.DoesNotContain("a new passphrase 42", file, StringComparison.Ordinal);

        // A save with the passphrase box empty keeps it; a fresh reader (a restart) reads the same file.
        settings.Save(new BackupScheduleChange("05:00", 9, "", IncludeCa: true));
        var reread = new BackupScheduleSettings(Configured(BackupDir), Data, _protection).Value;
        Assert.Equal(("05:00", 9, null, true, "a new passphrase 42"), (reread.DailyAt, reread.Keep, reread.HostName, reread.IncludeCa, reread.Passphrase));
        Assert.DoesNotContain("secret value", new BackupScheduleChange("05:00", 9, null, true, "secret value").ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Schedule_RemovePassphrase_WinsOverConfiguration_UntilANewOneIsSet()
    {
        var settings = new BackupScheduleSettings(Configured(BackupDir, "from configuration"), Data, _protection);

        settings.Save(new BackupScheduleChange("03:00", 14, null, true, RemovePassphrase: true));
        Assert.Null(settings.Value.Passphrase);
        settings.Save(new BackupScheduleChange("03:00", 14, null, true)); // an empty box keeps "removed"
        Assert.Null(settings.Value.Passphrase);

        settings.Save(new BackupScheduleChange("03:00", 14, null, true, NewPassphrase: "another passphrase"));
        Assert.Equal("another passphrase", settings.Value.Passphrase);
    }

    [Theory]
    [InlineData("3 am", 14, null, null, "Daily at")]
    [InlineData("25:00", 14, null, null, "Daily at")]
    [InlineData("03:00", 0, null, null, "Keep newest")]
    [InlineData("03:00", 366, null, null, "Keep newest")]
    [InlineData("03:00", 14, "../etc", null, "Name in files")]
    [InlineData("03:00", 14, null, "short", "at least 8 characters")]
    public void Schedule_InvalidValues_AreRefusedWithTheirSentence_AndNothingIsWritten(string at, int keep, string? host, string? passphrase, string expected)
    {
        var settings = new BackupScheduleSettings(Configured(BackupDir), Data, _protection);
        var change = new BackupScheduleChange(at, keep, host, true, passphrase);

        Assert.Contains(expected, BackupScheduleSettings.Problem(change), StringComparison.Ordinal);
        var ex = Assert.Throws<ArgumentException>(() => settings.Save(change));
        Assert.Contains(expected, ex.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(Data, BackupScheduleSettings.FileName)));
    }

    [Fact]
    public void Schedule_ADamagedFile_FallsBackToConfiguration_AndSaysSo()
    {
        Directory.CreateDirectory(Data);
        File.WriteAllText(Path.Combine(Data, BackupScheduleSettings.FileName), "{ not json");
        var log = new MirbadLLM.UnitTests.HostAgent.CapturingLogger<BackupScheduleSettings>();
        var settings = new BackupScheduleSettings(Configured(BackupDir), Data, _protection, log);

        Assert.Equal(("03:00", 14), (settings.Value.DailyAt, settings.Value.Keep));
        // The fix round's item 4: never silently.
        Assert.Equal(BackupScheduleReadProblem.DamagedFile, settings.ReadProblem);
        Assert.Contains(log.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains(BackupScheduleSettings.FileName, StringComparison.Ordinal));
        _ = settings.Value;
        Assert.Single(log.Entries); // once, not on every reading
    }

    [Fact]
    public async Task Schedule_APassphraseThatCannotBeDecrypted_IsReportedInTheStatus_AndLoggedWithoutASecret()
    {
        // The fix round's item 4: the Data Protection keys changed since the passphrase was saved.
        new BackupScheduleSettings(Configured(BackupDir), Data, new EphemeralDataProtectionProvider())
            .Save(new BackupScheduleChange("04:00", 7, null, true, "the lost passphrase"));
        var log = new MirbadLLM.UnitTests.HostAgent.CapturingLogger<BackupScheduleSettings>();
        var settings = new BackupScheduleSettings(Configured(BackupDir, "from configuration"), Data, _protection, log);

        Assert.Equal(("04:00", "from configuration"), (settings.Value.DailyAt, settings.Value.Passphrase));
        Assert.Equal(BackupScheduleReadProblem.PassphraseUnreadable, settings.ReadProblem);
        var warning = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.DoesNotContain("the lost passphrase", warning.Message, StringComparison.Ordinal);

        Directory.CreateDirectory(BackupDir);
        var scheduler = new BackupScheduler(new BackupService(new FakeModelRegistry([]), new FakeApiKeyStore(), settings, TimeProvider.System),
            new BackupDirectory(Configured(BackupDir)), settings, TimeProvider.System, NullLogger<BackupScheduler>.Instance, schedule: settings, reauth: new FakeReauth());
        Assert.Equal(BackupScheduleReadProblem.PassphraseUnreadable, scheduler.GetStatus().ScheduleProblem);

        // Setting it again clears the problem.
        await scheduler.SaveScheduleAsync(new BackupScheduleChange("04:00", 7, null, true, "a new passphrase"), TestAdmin.User, "admin:abc123");
        Assert.Equal(BackupScheduleReadProblem.None, scheduler.GetStatus().ScheduleProblem);
    }

    [Fact]
    public async Task UseConfigurationAgain_DeletesTheSavedSchedule_WithTheAdminLogin_AndIsAudited()
    {
        // The fix round's item 5: once saved, configuration no longer applies, until the saved schedule is removed.
        Directory.CreateDirectory(BackupDir);
        var (scheduler, audit) = CreateScheduler();
        await scheduler.SaveScheduleAsync(new BackupScheduleChange("04:00", 7, null, true, "a secret passphrase"), TestAdmin.User, "admin:abc123");
        Assert.True(scheduler.GetStatus().ScheduleSaved);

        await Assert.ThrowsAsync<AdminReauthenticationException>(() => scheduler.UseConfigurationAsync(null, "api:unknown"));
        Assert.True(scheduler.GetStatus().ScheduleSaved);

        await scheduler.UseConfigurationAsync(TestAdmin.User, "admin:abc123");

        var status = scheduler.GetStatus();
        Assert.Equal((false, "03:00", 14, false), (status.ScheduleSaved, status.DailyAt, status.Keep, status.PassphraseConfigured));
        Assert.False(File.Exists(Path.Combine(Data, BackupScheduleSettings.FileName)));
        var line = audit.Lines[^1];
        Assert.Equal((AuditActions.BackupSchedule, "admin:abc123", AuditResults.Succeeded), (line.Action, line.Actor, line.Result));
        Assert.Equal("saved schedule removed: configuration applies (daily at 03:00, keep 14, no passphrase)", line.Detail);
    }

    [Fact]
    public async Task Scheduler_UsesTheSavedSchedule_ForTheStatusThePassphraseAndPruning()
    {
        Directory.CreateDirectory(BackupDir);
        var (scheduler, _) = CreateScheduler();
        Assert.False(scheduler.GetStatus().PassphraseConfigured);
        Assert.True(scheduler.GetStatus().ScheduleEditable);

        await scheduler.SaveScheduleAsync(new BackupScheduleChange("04:15", 1, "rack", true, "scheduled passphrase"), TestAdmin.User, "admin:abc123");
        var status = scheduler.GetStatus();
        Assert.Equal(("04:15", 1, "rack", true, true, true), (status.DailyAt, status.Keep, status.HostName, status.PassphraseConfigured, status.ScheduleEditable, status.ScheduleSaved));
        Assert.Equal(new TimeOnly(4, 15), TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(status.NextRunAt!.Value, TimeZoneInfo.Local).DateTime));

        var first = await scheduler.RunNowAsync();
        await Task.Delay(1100); // a file name carries the second
        var second = await scheduler.RunNowAsync();
        Assert.True(first.HasSecrets && second.HasSecrets);
        Assert.StartsWith("mirbadllm-backup-rack-", second.FileName, StringComparison.Ordinal);
        Assert.Equal([second.FileName], scheduler.GetStatus().Files.Select(f => f.Name)); // keep 1
    }

    [Fact]
    public async Task Scheduler_ASavedTime_WakesTheDailyLoop_WithoutARun()
    {
        Directory.CreateDirectory(BackupDir);
        var (scheduler, _) = CreateScheduler(TimeProvider.System);
        using var cts = new CancellationTokenSource();
        await scheduler.StartAsync(cts.Token);
        try
        {
            await WaitUntilAsync(() => scheduler.GetStatus().NextRunAt is not null);
            var now = DateTimeOffset.Now;
            var later = TimeOnly.FromDateTime(now.AddHours(2).DateTime);
            string at = later.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);

            await scheduler.SaveScheduleAsync(new BackupScheduleChange(at, 14, null, true), TestAdmin.User, "admin:abc123");

            var expected = BackupScheduler.NextRun(DateTimeOffset.Now, new TimeOnly(later.Hour, later.Minute), TimeProvider.System.LocalTimeZone);
            await WaitUntilAsync(() => scheduler.GetStatus().NextRunAt == expected);
            Assert.Null(scheduler.LastRun);
        }
        finally
        {
            await cts.CancelAsync();
            await scheduler.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task Scheduler_ASaveWhileTheLoopReadsTheClock_StillMovesTheNextRun()
    {
        // The fix round's item 6: a save between the loop reading the time and storing its sleep was lost until the old time.
        Directory.CreateDirectory(BackupDir);
        var time = new SaveOnFirstNow();
        var (scheduler, _) = CreateScheduler(time);
        var later = TimeOnly.FromDateTime(DateTime.Now.AddHours(2));
        var at = new TimeOnly(later.Hour, later.Minute);
        time.OnFirstNow = () => scheduler.SaveScheduleAsync(new BackupScheduleChange(at.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture), 14, null, true),
            TestAdmin.User, "admin:abc123").GetAwaiter().GetResult();
        using var cts = new CancellationTokenSource();
        await scheduler.StartAsync(cts.Token);
        try
        {
            await WaitUntilAsync(() => time.Fired); // GetStatus reads the clock too: not before the loop has
            var expected = BackupScheduler.NextRun(DateTimeOffset.Now, at, TimeZoneInfo.Local);
            await WaitUntilAsync(() => scheduler.GetStatus().NextRunAt == expected);
        }
        finally
        {
            await cts.CancelAsync();
            await scheduler.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task ScheduleAndDelete_NeedTheAdminLoginAndAKnownCaller_AndTheScheduleIsAuditedWithoutItsPassphrase()
    {
        // D2 and the fix round's items 1 and 2.
        Directory.CreateDirectory(BackupDir);
        var (scheduler, audit) = CreateScheduler();
        var written = await scheduler.RunNowAsync();
        var change = new BackupScheduleChange("04:00", 7, null, true, "a secret passphrase");
        var anonymous = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity());

        await Assert.ThrowsAsync<AdminReauthenticationException>(() => scheduler.SaveScheduleAsync(change, anonymous, "api:unknown"));
        await Assert.ThrowsAsync<AdminReauthenticationException>(() => scheduler.DeleteFileAsync(written.FileName!, null, "api:unknown"));
        await Assert.ThrowsAsync<ArgumentException>(() => scheduler.DeleteFileAsync(written.FileName!, TestAdmin.User, " "));
        Assert.False(scheduler.GetStatus().ScheduleSaved);
        Assert.Single(scheduler.GetStatus().Files);
        Assert.Empty(audit.Lines);

        await scheduler.SaveScheduleAsync(change, TestAdmin.User, "admin:abc123");
        await scheduler.SaveScheduleAsync(change with { NewPassphrase = null, RemovePassphrase = true }, TestAdmin.User, "admin:abc123");

        Assert.Equal(
        [
            "admin:abc123 backup.schedule succeeded: daily at 04:00, keep 7, name in files the machine name, CA included, passphrase set",
            "admin:abc123 backup.schedule succeeded: daily at 04:00, keep 7, name in files the machine name, CA included, passphrase removed",
        ], audit.Lines.Select(l => $"{l.Actor} {l.Action} {l.Result}: {l.Detail}"));
        Assert.DoesNotContain(audit.Lines, l => (l.Target + l.Detail).Contains("secret", StringComparison.Ordinal));
    }

    // ---------------------------------------------------------------- deleting a file (7.3)

    [Fact]
    public async Task DeleteFile_RemovesOneBackupFile_AndWritesItsAuditLine()
    {
        Directory.CreateDirectory(BackupDir);
        var (scheduler, audit) = CreateScheduler();
        var written = await scheduler.RunNowAsync();
        File.WriteAllText(Path.Combine(BackupDir, "notes.txt"), "not a backup");

        var result = await scheduler.DeleteFileAsync(written.FileName!, TestAdmin.User, "admin:abc123");

        Assert.Equal(BackupDeleteResult.Deleted, result);
        Assert.Empty(scheduler.GetStatus().Files);
        Assert.True(File.Exists(Path.Combine(BackupDir, "notes.txt")));
        var line = Assert.Single(audit.Lines);
        Assert.Equal((AuditActions.BackupDelete, "admin:abc123", written.FileName, AuditResults.Succeeded), (line.Action, line.Actor, line.Target, line.Result));
    }

    [Theory]
    [InlineData("notes.txt")]
    [InlineData("../data/backup-schedule.json")]
    [InlineData("..\\mirbadllm-backup-dgx-20261001-030000.json")]
    [InlineData("mirbadllm-backup-dgx-20261001-030000.json")] // a valid name with no such file
    public async Task DeleteFile_AnythingButABackupFileOfTheFolder_IsRefused_AndNothingIsDeleted(string name)
    {
        Directory.CreateDirectory(BackupDir);
        File.WriteAllText(Path.Combine(BackupDir, "notes.txt"), "not a backup");
        File.WriteAllText(Path.Combine(_root, "mirbadllm-backup-dgx-20261001-030000.json"), "{}"); // outside the folder
        var (scheduler, audit) = CreateScheduler();

        Assert.Equal(BackupDeleteResult.NotFound, await scheduler.DeleteFileAsync(name, TestAdmin.User, "admin:abc123"));

        Assert.True(File.Exists(Path.Combine(BackupDir, "notes.txt")));
        Assert.True(File.Exists(Path.Combine(_root, "mirbadllm-backup-dgx-20261001-030000.json")));
        Assert.Equal(AuditResults.Refused, Assert.Single(audit.Lines).Result);
    }

    // ---------------------------------------------------------------- a listed file for a restore (7.12)

    [Fact]
    public async Task ReadAsync_ReadsAListedFile_ThroughTheSameNameCheckAndLimit()
    {
        Directory.CreateDirectory(BackupDir);
        var (scheduler, _) = CreateScheduler();
        var written = await scheduler.RunNowAsync();
        var directory = new BackupDirectory(Configured(BackupDir));

        var bytes = await directory.ReadAsync(written.FileName);
        Assert.Single(BackupService.Parse(bytes).Models);

        await Assert.ThrowsAsync<BackupFormatException>(() => directory.ReadAsync("../data/backup-schedule.json"));
        await Assert.ThrowsAsync<BackupFormatException>(() => directory.ReadAsync("mirbadllm-backup-dgx-20990101-000000.json"));

        string big = Path.Combine(BackupDir, "mirbadllm-backup-dgx-20261001-030000.json");
        await using (var stream = File.Create(big))
        {
            stream.SetLength(BackupService.MaxFileBytes + 1);
        }

        var tooLarge = await Assert.ThrowsAsync<BackupFormatException>(() => directory.ReadAsync("mirbadllm-backup-dgx-20261001-030000.json"));
        Assert.Contains("larger than 16 MiB", tooLarge.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReadAsync_ALinkWithABackupFileName_IsRefused_SoNothingOutsideTheFolderIsRead()
    {
        // The fix round's item 3: a symbolic link (or reparse point) in the folder is not a backup file of the folder.
        Directory.CreateDirectory(BackupDir);
        var (scheduler, _) = CreateScheduler();
        var written = await scheduler.RunNowAsync();
        string outside = Path.Combine(_root, "outside.json");
        File.Copy(Path.Combine(BackupDir, written.FileName!), outside);
        const string linkName = "mirbadllm-backup-dgx-20261001-030000.json";
        try
        {
            File.CreateSymbolicLink(Path.Combine(BackupDir, linkName), outside);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("Creating symbolic links is not permitted for this user.");
        }

        var directory = new BackupDirectory(Configured(BackupDir));

        var refused = await Assert.ThrowsAsync<BackupFormatException>(() => directory.ReadAsync(linkName));
        Assert.Contains("is a link", refused.Message, StringComparison.Ordinal);
        Assert.Single(BackupService.Parse(await directory.ReadAsync(written.FileName)).Models); // a real file still reads
    }

    [Fact]
    public async Task ReadCappedAsync_AStreamThatYieldsMoreThanItsLength_IsCutOneByteOverTheLimit()
    {
        // A file that reports a small length but grows while it is read: the reader stops at the limit, not at the length.
        var growing = new GrowingStream(reportedLength: 10, actualLength: BackupService.MaxFileBytes + (4 * 1024 * 1024));

        var refused = await Assert.ThrowsAsync<BackupFormatException>(() => BackupDirectory.ReadCappedAsync(growing, BackupService.MaxFileBytes, Ct));

        Assert.Contains("larger than 16 MiB", refused.Message, StringComparison.Ordinal);
        Assert.Equal(BackupService.MaxFileBytes + 1, growing.Position);
    }

    [Fact]
    public async Task ReadAsync_AnEmptyFile_OrAFifo_IsRefusedWithoutWaiting()
    {
        // The fix round's item 3: only a regular file is read; opening a FIFO would wait for a writer.
        Directory.CreateDirectory(BackupDir);
        var directory = new BackupDirectory(Configured(BackupDir));
        const string emptyName = "mirbadllm-backup-dgx-20261001-030000.json";
        await File.WriteAllBytesAsync(Path.Combine(BackupDir, emptyName), [], Ct);
        var empty = await Assert.ThrowsAsync<BackupFormatException>(() => directory.ReadAsync(emptyName, Ct));
        Assert.Contains("not a regular file", empty.Message, StringComparison.Ordinal);

        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows has no FIFO in a folder.");
        const string fifoName = "mirbadllm-backup-dgx-20261002-030000.json";
        using (var mkfifo = System.Diagnostics.Process.Start("mkfifo", Path.Combine(BackupDir, fifoName)))
        {
            await mkfifo.WaitForExitAsync(Ct);
            Assert.SkipUnless(mkfifo.ExitCode == 0, "mkfifo is not available.");
        }

        var read = directory.ReadAsync(fifoName, Ct);
        Assert.Same(read, await Task.WhenAny(read, Task.Delay(TimeSpan.FromSeconds(10), Ct))); // it did not wait for a writer
        var fifo = await Assert.ThrowsAsync<BackupFormatException>(() => read);
        Assert.Contains("not a regular file", fifo.Message, StringComparison.Ordinal);
    }

    /// <summary>A stream that says it is <c>reportedLength</c> bytes long and yields <c>actualLength</c>.</summary>
    private sealed class GrowingStream(long reportedLength, long actualLength) : Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => reportedLength;

        public override long Position { get; set; }

        public override int Read(byte[] buffer, int offset, int count)
        {
            count = (int)Math.Min(count, actualLength - Position);
            Array.Fill(buffer, (byte)'{', offset, count);
            Position += count;
            return count;
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    // ---------------------------------------------------------------- the SMB password asked only when it changes (7.8)

    [Fact]
    public async Task Destination_AnEmptyPassword_UsesTheKeptOne_OnlyForTheSameShareAndUser()
    {
        var client = new FakeBackupMountClient();
        var reauth = new FakeReauth();
        var saved = new BackupDestinationSecretStore(Data, _protection);
        var manager = new BackupDestinationManager(client, new BackupDirectory(Configured(BackupDir), () => ""),
            NullLogger<BackupDestinationManager>.Instance, reauth, saved);
        await manager.ApplyAsync(Smb("nas-secret"), TestAdmin.User, "sid:test");

        await manager.TestAsync(Smb(null));
        await manager.ApplyAsync(Smb(""), TestAdmin.User, "sid:test");
        Assert.Equal("nas-secret", client.Tested[^1].Password);
        Assert.Equal("nas-secret", client.Sent[^1].Password);
        Assert.Equal("nas-secret", saved.Load()!.Password); // the kept copy stays

        var other = Smb(null);
        other.Server = "192.0.2.201";
        await manager.TestAsync(other);
        Assert.Null(client.Tested[^1].Password); // another server: the host agent asks for it

        var otherUser = Smb(null);
        otherUser.Username = "someone-else";
        await manager.TestAsync(otherUser);
        Assert.Null(client.Tested[^1].Password);

        static BackupDestinationRequest Smb(string? password) => new()
        {
            Kind = BackupDestinationKind.Smb, Server = "192.0.2.200", Share = "backups", Subfolder = "mirbadllm", Username = "dgx-backup", Password = password,
        };
    }

    [Theory]
    [InlineData(BackupDestinationKind.Smb, "192.0.2.200", "backups", "dgx-backup", true)]
    [InlineData(BackupDestinationKind.Smb, " 192.0.2.200 ", "backups", "dgx-backup", true)]
    [InlineData(BackupDestinationKind.Smb, "192.0.2.201", "backups", "dgx-backup", false)]
    [InlineData(BackupDestinationKind.Smb, "192.0.2.200", "other", "dgx-backup", false)]
    [InlineData(BackupDestinationKind.Smb, "192.0.2.200", "backups", "someone-else", false)]
    [InlineData(BackupDestinationKind.Nfs, "192.0.2.200", "backups", "dgx-backup", false)]
    public async Task Destination_HasKeptPassword_AnswersWithTheRuleAnEmptyPasswordUses(BackupDestinationKind kind, string server, string share, string user, bool kept)
    {
        // The fix round's item 7: the page asks yes or no, and the answer is the rule Test and Save use, never the password.
        var client = new FakeBackupMountClient();
        var manager = new BackupDestinationManager(client, new BackupDirectory(Configured(BackupDir), () => ""),
            NullLogger<BackupDestinationManager>.Instance, new FakeReauth(), new BackupDestinationSecretStore(Data, _protection));
        await manager.ApplyAsync(new BackupDestinationRequest
        {
            Kind = BackupDestinationKind.Smb, Server = "192.0.2.200", Share = "backups", Username = "dgx-backup", Password = "nas-secret",
        }, TestAdmin.User, "sid:test");
        var request = new BackupDestinationRequest { Kind = kind, Server = server, Share = share, Username = user };

        Assert.Equal(kept, manager.HasKeptPassword(request));
        await manager.TestAsync(request);
        Assert.Equal(kept, client.Tested[^1].Password == "nas-secret");
    }

    // ---------------------------------------------------------------- a restore's summary (7.18)

    [Fact]
    public async Task ACancelledRestore_RecordsTheDefinitionsItWrote_AndSaysWhatStays()
    {
        var registry = new FakeModelRegistry([]);
        var folders = new FakeCheckpointFolders();
        var downloader = new SequencedDownloader(folders) { PollsToComplete = int.MaxValue };
        var service = new RestoreJobService(registry, new FakeApiKeyStore(), new Web.Fakes.FakeModelRuntime(), downloader, folders,
            new RestoreJobOptions { PollInterval = TimeSpan.FromMilliseconds(20) }, TimeProvider.System, NullLogger<RestoreJobService>.Instance);
        var backup = new BackupDocument
        {
            Models =
            [
                new ModelDefinition { Id = "a", ServedName = "Alpha", ModelPath = "A", Sources = [new ModelSource("o/A", "A")] },
                new ModelDefinition { Id = "b", ServedName = "Beta", ModelPath = "B", Sources = [new ModelSource("o/B", "B")] },
                new ModelDefinition { Id = "c", ServedName = "Gamma", ModelPath = "C" },
            ],
        };

        service.Start(new RestoreRequest(backup, null, ["a", "b"], true, false, false));
        await WaitUntilAsync(() => service.Current!.Models[0].State == RestoreModelState.Downloading);
        await service.CancelAsync();
        var job = service.Current!;

        Assert.Equal(["a", "b"], job.Written);
        Assert.Equal("3 models: 1 skipped, 2 cancelled.", RestoreSummary.ByOutcome(job));
        var left = RestoreSummary.LeftInPlace(job);
        Assert.Equal(
        [
            "2 model definitions written before the cancel stay: Alpha and Beta.",
            "Alpha and Beta have their definition, without the download or start the restore had not finished.",
        ], left);
    }

    [Fact]
    public void Summary_CountsByTheProductsWords_AndSaysNothingForARestoreThatFinished()
    {
        var started = DateTimeOffset.UnixEpoch;
        RestoreModelProgress Row(string id, RestoreModelState state) => new(id, id.ToUpperInvariant(), state, null, 0, 0, null);
        var finished = new RestoreJobSnapshot("j", RestoreJobState.Completed, started, started, [
            Row("a", RestoreModelState.Started), Row("b", RestoreModelState.Ready), Row("c", RestoreModelState.Ready),
            Row("d", RestoreModelState.Manual), Row("e", RestoreModelState.Failed), Row("f", RestoreModelState.NotStarted),
        ], [], null) { Written = ["a", "b", "c", "d", "f"] };

        Assert.Equal("6 models: 2 ready, 1 started, 1 not started, 1 manual copy needed, 1 failed.", RestoreSummary.ByOutcome(finished));
        Assert.Empty(RestoreSummary.LeftInPlace(finished));

        // A snapshot made without Written (as one built before this phase) still reads: nothing is claimed as written.
        var failed = new RestoreJobSnapshot("j", RestoreJobState.Failed, started, started, [Row("a", RestoreModelState.Queued)], [], "The restore stopped.");
        Assert.Equal(["No model definition was written before the failure.", "A was not restored."], RestoreSummary.LeftInPlace(failed));
        Assert.Equal("Manual copy needed", RestoreSummary.Word(RestoreModelState.Manual));
        Assert.Equal("Finished", RestoreSummary.Word(RestoreJobState.Completed));
    }

    // ---------------------------------------------------------------- helpers

    private (BackupScheduler Scheduler, RecordingAudit Audit) CreateScheduler(TimeProvider? time = null)
    {
        var configured = Configured(BackupDir);
        var settings = new BackupScheduleSettings(configured, Data, _protection);
        var service = new BackupService(new FakeModelRegistry([new ModelDefinition { Id = "a", ServedName = "A", ModelPath = "A" }]), new FakeApiKeyStore(), settings, time ?? TimeProvider.System);
        var audit = new RecordingAudit();
        var scheduler = new BackupScheduler(service, new BackupDirectory(configured), settings, time ?? TimeProvider.System,
            NullLogger<BackupScheduler>.Instance, schedule: settings, audit: audit, reauth: new FakeReauth());
        return (scheduler, audit);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(10);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "Condition not met within 10 s.");
            await Task.Delay(10);
        }
    }

    /// <summary>The system clock that runs <see cref="OnFirstNow"/> once, at the first reading after it is set.</summary>
    private sealed class SaveOnFirstNow : TimeProvider
    {
        private int _fired;

        public Action? OnFirstNow { get; set; }

        public bool Fired => Volatile.Read(ref _fired) == 1;

        public override DateTimeOffset GetUtcNow()
        {
            if (OnFirstNow is { } action && Interlocked.Exchange(ref _fired, 1) == 0)
            {
                action();
            }

            return base.GetUtcNow();
        }
    }

    private sealed class RecordingAudit : IAuditLog
    {
        private readonly ConcurrentQueue<AuditRecord> _lines = new();

        public IReadOnlyList<AuditRecord> Lines => [.. _lines];

        public Task WriteAsync(AuditRecord record, CancellationToken ct = default)
        {
            _lines.Enqueue(record);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<AuditRecord>> ReadAsync(AuditQuery query, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<AuditRecord>>([.. _lines.Reverse()]);
    }
}
