using Bunit;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Recovery;
using MirbadLLM.UnitTests.HostServices;
using MirbadLLM.UnitTests.Downloads.Fakes;
using MirbadLLM.UnitTests.Recovery;
using MirbadLLM.UnitTests.Router.Fakes;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;
using FakeModelRuntime = MirbadLLM.UnitTests.Web.Fakes.FakeModelRuntime;

#pragma warning disable CA1707, xUnit1051 // underscore test names; TestContext.Current.CancellationToken forwarding not required for these hand-written fakes.

namespace MirbadLLM.UnitTests.Web;

/// <summary>
/// bUnit for Operate › Backups (option C, changes.md 7.1 to 7.10): the figures, the failed run, the schedule saved on the page,
/// the destination, the files with Download, Restore… and Delete…, the Setup items and Download a copy. Restore is
/// <see cref="RestorePageTests"/>.
/// </summary>
public sealed class BackupPageTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mirbadllm-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    internal sealed record Page(Bunit.BunitContext Context, FakeModelRegistry Registry, BackupService Backups, BackupScheduler Scheduler, RestoreJobService Restores,
        Bunit.TestDoubles.BunitAuthorizationContext Auth, Toasts Toasts, RecordingAudit Audit, FakeReauth Reauth);

    /// <summary>The Backups and Restore pages' services; <paramref name="dataPath"/> lets the schedule be saved.</summary>
    internal static Page Create(string root, string? backupDirectory = null, string? passphrase = null, string? dataPath = null, params ModelDefinition[] models)
    {
        var ctx = new Bunit.BunitContext();
        var auth = ctx.AddAuthorization();
        auth.SetAuthorized("admin");
        auth.SetClaims(TestAdmin.User.Claims.ToArray());
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var registry = new FakeModelRegistry(models);
        var keys = new FakeApiKeyStore();
        keys.AddActiveKey("ssk_laptop", ApiKeyScope.Inference, "laptop");
        var configured = Options.Create(new BackupOptions { Directory = backupDirectory ?? Path.Combine(root, "missing"), Passphrase = passphrase, HostName = "dgx" });
        var schedule = new BackupScheduleSettings(configured, dataPath, dataPath is null ? null : new EphemeralDataProtectionProvider());
        var backups = new BackupService(registry, keys, schedule, TimeProvider.System);
        var directory = new BackupDirectory(configured);
        var folders = new FakeCheckpointFolders();
        var restores = new RestoreJobService(registry, keys, new FakeModelRuntime(), new SequencedDownloader(folders), folders,
            new RestoreJobOptions { PollInterval = TimeSpan.FromMilliseconds(1) }, TimeProvider.System, NullLogger<RestoreJobService>.Instance);
        var audit = new RecordingAudit();
        var reauth = new FakeReauth(); // admin login on; the bUnit user is signed in
        var scheduler = new BackupScheduler(backups, directory, schedule, TimeProvider.System, NullLogger<BackupScheduler>.Instance, schedule: schedule, audit: audit, reauth: reauth);
        var toasts = new Toasts();

        ctx.Services.AddSingleton(backups);
        ctx.Services.AddSingleton(new BackupDownloadTokens(TimeProvider.System));
        ctx.Services.AddSingleton(directory);
        ctx.Services.AddSingleton(scheduler);
        ctx.Services.AddSingleton(new RestorePlanner(registry, keys, folders, new FakeHuggingFaceRepoInspector()));
        ctx.Services.AddSingleton(restores);
        ctx.Services.AddSingleton(toasts);
        ctx.Services.AddSingleton<IAdminReauthenticator>(reauth);
        return new Page(ctx, registry, backups, scheduler, restores, auth, toasts, audit, reauth);
    }

    private Page Create(string? backupDirectory = null, string? passphrase = null, string? dataPath = null, params ModelDefinition[] models) =>
        Create(_root, backupDirectory, passphrase, dataPath, models);

    private string ExistingBackupDir()
    {
        string dir = Path.Combine(_root, "backups");
        Directory.CreateDirectory(dir);
        return dir;
    }

    [Fact]
    public void Backups_WarnsWithoutPassphrase_ChecksTheConfirmation_AndReportsTheDirectory()
    {
        var page = Create();
        using var ctx = page.Context;

        var cut = ctx.Render<Backup>();

        Assert.Equal("Needs setup", cut.Find("[data-testid=schedule-state]").TextContent.Trim());
        Assert.Equal(5, cut.FindAll("[data-testid=schedule-facts] > .c-kpi").Count);
        // Setup items: Needed, then Recommended, then Optional, each with its fix and the system message shown open.
        var checklist = cut.Find("[data-testid=setup-checklist]");
        Assert.Contains("Setup needed", cut.Find("[data-testid=setup-state]").TextContent, StringComparison.Ordinal);
        Assert.Equal(["backup-directory-problem", "scheduled-no-passphrase", "destination-agent-missing"],
            checklist.QuerySelectorAll("li[data-level]").Select(i => i.GetAttribute("data-testid")));
        var directoryItem = cut.Find("[data-testid=backup-directory-problem]");
        Assert.Equal("needed", directoryItem.GetAttribute("data-level"));
        Assert.Contains("does not exist", directoryItem.QuerySelector(".c-bk-setup-details")!.TextContent, StringComparison.Ordinal);
        Assert.Contains("restart MirbadLLM", directoryItem.QuerySelector(".c-bk-setup-fix")!.TextContent, StringComparison.Ordinal);
        Assert.Equal("recommended", cut.Find("[data-testid=scheduled-no-passphrase]").GetAttribute("data-level"));
        // OP-01: Back up now is off with the reason beside it.
        Assert.True(cut.Find("[data-testid=backup-now]").HasAttribute("disabled"));
        Assert.Contains("cannot write to the backup folder", cut.Find("[data-testid=backup-now-why]").TextContent, StringComparison.Ordinal);

        // OP-03: Download a copy is a plain button that opens its form as a dialog.
        cut.ClickAt("[data-testid=open-download]");
        Assert.Equal("true", cut.Find("[data-testid=download-dialog]").GetAttribute("data-open"));
        Assert.Contains("API keys won't be restored", cut.Find("[data-testid=no-passphrase-warning]").TextContent, StringComparison.Ordinal);
        Assert.False(cut.Find("[data-testid=download-backup]").HasAttribute("disabled"));

        cut.Find("[data-testid=backup-passphrase]").Input("short");
        Assert.Contains("Too short", cut.Find("[data-testid=passphrase-strength]").TextContent, StringComparison.Ordinal);
        Assert.Equal("1", cut.Find("[data-testid=passphrase-meter]").GetAttribute("aria-valuenow"));
        Assert.True(cut.Find("[data-testid=download-backup]").HasAttribute("disabled"));
        Assert.Contains("fewer than 8 characters", cut.Find("[data-testid=download-dialog-why]").TextContent, StringComparison.Ordinal);

        cut.Find("[data-testid=backup-passphrase]").Input("a long enough passphrase 42");
        cut.Find("[data-testid=backup-passphrase-confirm]").Input("something else");
        Assert.NotNull(cut.Find("[data-testid=passphrase-mismatch]"));
        Assert.Equal("true", cut.Find("[data-testid=backup-passphrase-confirm]").GetAttribute("aria-invalid"));
        Assert.Contains("the two passphrases differ", cut.Find("[data-testid=download-dialog-why]").TextContent, StringComparison.Ordinal);

        cut.Find("[data-testid=backup-passphrase-confirm]").Input("a long enough passphrase 42");
        Assert.Contains("Strong", cut.Find("[data-testid=passphrase-strength]").TextContent, StringComparison.Ordinal);
        Assert.Equal("4", cut.Find("[data-testid=passphrase-meter]").GetAttribute("aria-valuenow"));
        Assert.False(cut.Find("[data-testid=download-backup]").HasAttribute("disabled"));
        Assert.Empty(cut.FindAll("[data-testid=no-passphrase-warning]"));
    }

    [Fact]
    public void Backups_WithoutADirectory_SaysScheduledBackupsAreOff()
    {
        var page = Create(backupDirectory: "");
        using var ctx = page.Context;
        var cut = ctx.Render<Backup>();

        Assert.Equal("Off", cut.Find("[data-testid=schedule-state]").TextContent.Trim());
        Assert.NotNull(cut.Find("[data-testid=destination-off]"));
        Assert.Equal(["schedule-card:c-s4", "setup-checklist:c-s8"], CardsBeside(cut, "schedule-card"));
        Assert.Contains("no backup folder is configured", cut.Find("[data-testid=backup-now-why]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Nowhere", cut.Find("[data-testid=stored-on]").TextContent, StringComparison.Ordinal);
        Assert.Equal("No backup files", cut.Find("[data-testid=backup-files-empty] h2, [data-testid=backup-files-empty] h3").TextContent.Trim());
    }

    [Fact]
    public void TheOldRestoreTab_SendsTheReaderToRestore()
    {
        var page = Create();
        using var ctx = page.Context;
        var nav = ctx.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();
        nav.NavigateTo("backup?tab=restore");

        ctx.Render<Backup>();

        Assert.EndsWith("/restore", nav.Uri, StringComparison.Ordinal);
    }

    [Fact]
    public void Download_IssuesAOneTimeTokenForTheGeneratedFile()
    {
        var page = Create(models: new ModelDefinition { Id = "a", ServedName = "A", ModelPath = "A" });
        using var ctx = page.Context;
        var cut = ctx.Render<Backup>();

        cut.ClickAt("[data-testid=open-download]");
        cut.ClickAt("[data-testid=download-backup]");

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=download-ready]")), TimeSpan.FromSeconds(10));
        Assert.Matches(@"mirbadllm-backup-dgx-\d{8}-\d{6}\.json", cut.Find("[data-testid=download-ready]").TextContent);
        Assert.Equal("true", cut.Find("[data-testid=download-dialog]").GetAttribute("data-open")); // the outcome is read where it was asked for
        // The browser did not start the download (no script answered): the one-time link is offered instead (cov 29).
        var link = cut.Find("[data-testid=download-link]");
        Assert.StartsWith("api/backup/download/", link.GetAttribute("href"), StringComparison.Ordinal);
        Assert.Matches(@"^mirbadllm-backup-dgx-\d{8}-\d{6}\.json$", link.GetAttribute("download"));
        Assert.Contains("The link works once, for two minutes", cut.Find("[data-testid=download-ready]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Download_ABackupThatCannotBeMade_IsSaidInTheDialog_InPlainWords()
    {
        // cov 29: the error callout of Download a copy; the cause in words, never the exception's text (XC-05).
        var page = Create(models: new ModelDefinition { Id = "a", ServedName = "A", ModelPath = "A" });
        page.Registry.ReadFailure = new IOException("Disk read error (sector 99) at /data/models.json");
        using var ctx = page.Context;
        var cut = ctx.Render<Backup>();

        cut.ClickAt("[data-testid=open-download]");
        cut.ClickAt("[data-testid=download-backup]");

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=download-error]")), TimeSpan.FromSeconds(10));
        var error = cut.Find("[data-testid=download-error]");
        Assert.Contains("The backup could not be created", error.TextContent, StringComparison.Ordinal);
        Assert.EndsWith("Nothing changed.", error.TextContent.Trim(), StringComparison.Ordinal);
        Assert.DoesNotContain("sector 99", cut.Markup, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=download-ready]"));
        Assert.Equal("true", cut.Find("[data-testid=download-dialog]").GetAttribute("data-open"));
    }

    [Fact]
    public void Schedule_AConfiguredTimeThatIsNotHHmm_RunsAt0300_AndTheNextRunSaysSo()
    {
        // cov 13: the invalid-value note of "Daily at"; the scheduler falls back to 03:00.
        string dir = ExistingBackupDir();
        var page = Create(backupDirectory: dir);
        using var ctx = page.Context;
        var options = Options.Create(new BackupOptions { Directory = dir, DailyAt = "7pm", HostName = "dgx" });
        var scheduler = new BackupScheduler(page.Backups, new BackupDirectory(options), options, TimeProvider.System, NullLogger<BackupScheduler>.Instance);
        ctx.Services.AddSingleton(scheduler);

        var cut = ctx.Render<Backup>();

        var next = scheduler.GetStatus().NextRunAt!.Value;
        Assert.Equal(new TimeOnly(3, 0), TimeOnly.FromDateTime(next.LocalDateTime));
        Assert.Contains("7pm is not HH:mm: 03:00 is used", cut.Find("[data-testid=next-run]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void ScheduledBackups_ListFilesWithDownloadRestoreAndDelete()
    {
        string dir = ExistingBackupDir();
        File.WriteAllText(Path.Combine(dir, "mirbadllm-backup-dgx-20261001-030000.json"), "{}");
        var page = Create(backupDirectory: dir, passphrase: "configured");
        using var ctx = page.Context;

        var cut = ctx.Render<Backup>();

        const string name = "mirbadllm-backup-dgx-20261001-030000.json";
        Assert.Equal($"api/backup/files/{name}", cut.Find($"[data-testid='download-{name}']").GetAttribute("href"));
        Assert.Equal($"restore?file={name}", cut.Find($"[data-testid='restore-{name}']").GetAttribute("href"));
        Assert.Equal("dialog", cut.Find($"[data-testid='delete-{name}']").GetAttribute("aria-haspopup"));
        Assert.Empty(cut.FindAll("[data-testid=backup-directory-problem]"));
        Assert.Empty(cut.FindAll("[data-testid=scheduled-no-passphrase]"));
        Assert.False(cut.Find("[data-testid=backup-now]").HasAttribute("disabled"));
        Assert.Equal("On", cut.Find("[data-testid=schedule-state]").TextContent.Trim());
        Assert.Contains("Keys, tokens, CA", cut.Find("[data-testid=secrets-in-files]").TextContent, StringComparison.Ordinal);
        Assert.Contains("1", cut.Find("[data-testid=files-kept-value]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void BackupFiles_ArePaged_WithTheirOwnUrlKeys()
    {
        string dir = ExistingBackupDir();
        for (int i = 0; i < 30; i++)
        {
            File.WriteAllText(Path.Combine(dir, $"mirbadllm-backup-dgx-202610{i + 1:00}-030000.json"), "{}");
        }

        var page = Create(backupDirectory: dir, passphrase: "configured");
        using var ctx = page.Context;
        var nav = ctx.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();
        var cut = ctx.Render<Backup>();

        Assert.Equal(5, cut.FindAll("[data-testid=backup-files] tbody tr").Count);
        Assert.Equal("1–5 of 30 files", cut.Find("[data-testid=backup-files-pager-range]").TextContent);

        cut.ChangeAt("[data-testid=backup-files-pager-size]", "10");
        Assert.Equal(10, cut.FindAll("[data-testid=backup-files] tbody tr").Count);
        Assert.Contains("files-size=10", nav.Uri, StringComparison.Ordinal);
        cut.ClickAt("[data-testid=backup-files-pager-next]");
        Assert.Contains("files-page=2", nav.Uri, StringComparison.Ordinal);
        Assert.Equal("11–20 of 30 files", cut.Find("[data-testid=backup-files-pager-range]").TextContent);
    }

    [Fact]
    public async Task DeleteFile_AsksFirst_DeletesThroughTheScheduler_AndSaysSo()
    {
        string dir = ExistingBackupDir();
        var page = Create(backupDirectory: dir, passphrase: "configured");
        using var ctx = page.Context;
        var written = await page.Scheduler.RunNowAsync();
        string name = written.FileName!;
        var cut = ctx.Render<Backup>();

        cut.ClickAt($"[data-testid='delete-{name}']");
        Assert.Equal("true", cut.Find("[data-testid=delete-file-dialog]").GetAttribute("data-open"));
        Assert.Contains(name, cut.Find("[data-testid=delete-file-plan]").TextContent, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(dir, name))); // nothing before the confirmation

        cut.ClickAt("[data-testid=delete-file-confirm]");

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll($"[data-testid='backup-file-{name}']")), TimeSpan.FromSeconds(10));
        Assert.False(File.Exists(Path.Combine(dir, name)));
        var line = Assert.Single(page.Audit.Lines);
        Assert.Equal((AuditActions.BackupDelete, AuditResults.Succeeded, name), (line.Action, line.Result, line.Target));
        Assert.StartsWith("admin:", line.Actor, StringComparison.Ordinal);
        Assert.Contains(page.Toasts.Entries, t => t.Outcome.Text.StartsWith($"Deleted {name}.", StringComparison.Ordinal));
    }

    [Fact]
    public async Task DeleteFile_ByACallerWhoIsNotSignedIn_IsRefusedInsideTheDialog_AndNothingIsDeleted()
    {
        // D2 and the fix round's item 2: the fresh admin login, and never the "api:unknown" actor.
        string dir = ExistingBackupDir();
        var page = Create(backupDirectory: dir, passphrase: "configured");
        page.Auth.SetNotAuthorized();
        using var ctx = page.Context;
        var written = await page.Scheduler.RunNowAsync();
        var cut = ctx.Render<Backup>();

        cut.ClickAt($"[data-testid='delete-{written.FileName}']");
        cut.ClickAt("[data-testid=delete-file-confirm]");

        cut.WaitForAssertion(() => Assert.Contains("Sign in to the portal", cut.Find("[data-testid=delete-file-dialog-refusal]").TextContent, StringComparison.Ordinal), TimeSpan.FromSeconds(10));
        Assert.True(File.Exists(Path.Combine(dir, written.FileName!)));
        Assert.Empty(page.Audit.Lines);
    }

    [Fact]
    public async Task DeleteFile_WithoutAdminLogin_EachDeleteButtonIsOff_AndPointsToOneReason()
    {
        // XC-06: the button says why it is off, like Save destination; one reason for the column, as a copy per row does not fit.
        string dir = ExistingBackupDir();
        var page = Create(backupDirectory: dir, passphrase: "configured");
        page.Reauth.LoginEnabled = false;
        using var ctx = page.Context;
        var written = await page.Scheduler.RunNowAsync();
        var cut = ctx.Render<Backup>();

        var delete = cut.Find($"[data-testid='delete-{written.FileName}']");
        Assert.True(delete.HasAttribute("disabled"));
        Assert.Equal("backup-files-delete-off", delete.GetAttribute("aria-describedby"));
        Assert.Equal("Delete needs the admin login", cut.Find("#backup-files-delete-off").TextContent);
        await Assert.ThrowsAsync<AdminReauthenticationException>(() => page.Scheduler.DeleteFileAsync(written.FileName!, TestAdmin.User, "admin:abc123"));
        Assert.True(File.Exists(Path.Combine(dir, written.FileName!)));
    }

    [Fact]
    public async Task DeleteFile_AFileAlreadyGone_IsRefusedInsideTheDialog()
    {
        string dir = ExistingBackupDir();
        var page = Create(backupDirectory: dir, passphrase: "configured");
        using var ctx = page.Context;
        var written = await page.Scheduler.RunNowAsync();
        var cut = ctx.Render<Backup>();

        cut.ClickAt($"[data-testid='delete-{written.FileName}']");
        File.Delete(Path.Combine(dir, written.FileName!)); // another admin, or a prune, was first
        cut.ClickAt("[data-testid=delete-file-confirm]");

        cut.WaitForAssertion(() => Assert.Contains("already gone", cut.Find("[data-testid=delete-file-dialog-refusal]").TextContent, StringComparison.Ordinal), TimeSpan.FromSeconds(10));
        Assert.Equal("true", cut.Find("[data-testid=delete-file-dialog]").GetAttribute("data-open"));
    }

    [Fact]
    public async Task AFailedRun_IsExplained_WithTheNewestGoodFileAndTheNextRun()
    {
        string dir = ExistingBackupDir();
        File.WriteAllText(Path.Combine(dir, "mirbadllm-backup-dgx-20261001-030000.json"), "{}");
        var page = Create(backupDirectory: dir, passphrase: "configured");
        using var ctx = page.Context;
        // A share is set but not mounted: the run is refused (BackupDestinationManager.CheckBeforeBackupAsync).
        var client = new FakeBackupMountClient { Mount = FakeBackupMountClient.Configured(mounted: false) };
        var directory = new BackupDirectory(Options.Create(new BackupOptions { Directory = dir }), () => "");
        var manager = new BackupDestinationManager(client, directory, NullLogger<BackupDestinationManager>.Instance, new FakeReauth());
        var scheduler = new BackupScheduler(page.Backups, directory, Options.Create(new BackupOptions { Directory = dir, Passphrase = "configured" }), TimeProvider.System,
            NullLogger<BackupScheduler>.Instance, manager);
        ctx.Services.AddSingleton(scheduler);
        ctx.Services.AddSingleton<IBackupDestinationManager>(manager);
        await scheduler.RunNowAsync();

        var cut = ctx.Render<Backup>();

        var callout = cut.Find("[data-testid=backup-failed]");
        Assert.Contains("no file was written", callout.TextContent, StringComparison.Ordinal);
        Assert.Contains("is not mounted on the DGX", cut.Find("[data-testid=backup-failed-cause]").TextContent, StringComparison.Ordinal);
        Assert.Contains("The newest good file is mirbadllm-backup-dgx-20261001-030000.json", callout.TextContent, StringComparison.Ordinal);
        Assert.Contains("The next scheduled run is", callout.TextContent, StringComparison.Ordinal);
        Assert.Contains("Failed", cut.Find("[data-testid=last-run]").TextContent, StringComparison.Ordinal);
        Assert.NotNull(cut.Find("[data-testid=backup-try-again]"));
    }

    [Fact]
    public void BackUpNow_WritesAFile_ListsItFirst_AndSaysSo()
    {
        string dir = ExistingBackupDir();
        var page = Create(backupDirectory: dir);
        using var ctx = page.Context;
        var cut = ctx.Render<Backup>();

        cut.ClickAt("[data-testid=backup-now]");

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-testid=backup-files] tbody tr")), TimeSpan.FromSeconds(10));
        Assert.Contains("Succeeded", cut.Find("[data-testid=last-run]").TextContent, StringComparison.Ordinal);
        Assert.Contains(page.Toasts.Entries, t => t.Outcome.Text.StartsWith("Backup written: mirbadllm-backup-dgx-", StringComparison.Ordinal));
        Assert.Empty(cut.FindAll("[data-testid=backup-failed]"));
    }

    [Fact]
    public void Schedule_IsEditedOnThePage_AndKeptAsTheSchedule_WithoutShowingThePassphrase()
    {
        string dir = ExistingBackupDir();
        var page = Create(backupDirectory: dir, dataPath: Path.Combine(_root, "data"));
        using var ctx = page.Context;
        var cut = ctx.Render<Backup>();

        Assert.Equal("Nothing changed yet.", cut.Find("[data-testid=schedule-save-why]").TextContent);
        cut.Find("[data-testid=schedule-at]").Input("3 am");
        Assert.Contains("HH:mm", cut.Find("[data-testid=schedule-save-why]").TextContent, StringComparison.Ordinal);

        cut.Find("[data-testid=schedule-at]").Input("04:30");
        cut.Find("[data-testid=schedule-keep]").Input("7");
        cut.Find("[data-testid=schedule-passphrase]").Input("the scheduled passphrase");
        cut.ClickAt("[data-testid=schedule-save]");

        cut.WaitForAssertion(() => Assert.Contains("Schedule saved: daily at 04:30, keep 7", cut.Find("[data-testid=schedule-result]").TextContent, StringComparison.Ordinal));
        var status = page.Scheduler.GetStatus();
        Assert.Equal(("04:30", 7, true), (status.DailyAt, status.Keep, status.PassphraseConfigured));
        Assert.DoesNotContain("the scheduled passphrase", cut.Markup, StringComparison.Ordinal);
        Assert.Contains("Keys, tokens, CA", cut.Find("[data-testid=secrets-in-files]").TextContent, StringComparison.Ordinal);
        Assert.Contains("daily at 04:30", cut.Find("[data-testid=next-run]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=scheduled-no-passphrase]"));
        // The fix round's item 1: one audit line, by the signed-in admin, that says what changed and never the passphrase.
        var line = Assert.Single(page.Audit.Lines);
        Assert.Equal((AuditActions.BackupSchedule, AuditResults.Succeeded), (line.Action, line.Result));
        Assert.StartsWith("admin:", line.Actor, StringComparison.Ordinal);
        Assert.Contains("daily at 04:30, keep 7", line.Detail, StringComparison.Ordinal);
        Assert.Contains("passphrase set", line.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain("the scheduled passphrase", line.Detail + line.Target, StringComparison.Ordinal);
    }

    [Fact]
    public void Schedule_WithoutAdminLogin_SaveIsOff_WithTheReason_AndNothingIsSaved()
    {
        // D2: saving the schedule needs the fresh admin login, as Save destination does (XC-06: the button says why it is off).
        var page = Create(backupDirectory: ExistingBackupDir(), dataPath: Path.Combine(_root, "data"));
        page.Reauth.LoginEnabled = false;
        using var ctx = page.Context;
        var cut = ctx.Render<Backup>();

        cut.Find("[data-testid=schedule-keep]").Input("7");

        Assert.True(cut.Find("[data-testid=schedule-save]").HasAttribute("disabled"));
        Assert.Equal("Needs the admin login", cut.Find("[data-testid=schedule-save-why]").TextContent);
        Assert.Throws<AdminReauthenticationException>(() =>
            page.Scheduler.SaveScheduleAsync(new BackupScheduleChange("03:00", 7, null, true), TestAdmin.User, "admin:abc123").GetAwaiter().GetResult());
        Assert.Equal(14, page.Scheduler.GetStatus().Keep);
    }

    [Fact]
    public void Schedule_APassphraseThatCannotBeRead_IsAFailureOnThePage_WithItsNextStep()
    {
        // The fix round's item 4: object, cause, next step (KIT rule 7), never a silent fallback.
        string data = Path.Combine(_root, "data");
        new BackupScheduleSettings(Options.Create(new BackupOptions { Directory = ExistingBackupDir() }), data, new EphemeralDataProtectionProvider())
            .Save(new BackupScheduleChange("04:00", 7, null, true, "the lost passphrase"));
        var page = Create(backupDirectory: ExistingBackupDir(), dataPath: data); // other Data Protection keys
        using var ctx = page.Context;

        var cut = ctx.Render<Backup>();

        var callout = cut.Find("[data-testid=schedule-problem]");
        Assert.Contains("The scheduled passphrase could not be read", callout.TextContent, StringComparison.Ordinal);
        Assert.Contains("without secrets", callout.TextContent, StringComparison.Ordinal);
        Assert.Equal("Set the passphrase again", cut.Find("[data-testid=schedule-problem-fix]").TextContent.Trim());
        Assert.DoesNotContain("the lost passphrase", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void Schedule_SaysWhereItComesFrom_AndUseConfigurationAgainRemovesTheSavedOne()
    {
        // The fix round's item 5.
        string data = Path.Combine(_root, "data");
        var page = Create(backupDirectory: ExistingBackupDir(), dataPath: data);
        using var ctx = page.Context;
        var cut = ctx.Render<Backup>();
        Assert.Contains("From configuration", cut.Find("[data-testid=schedule-source]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=schedule-use-configuration]"));

        cut.Find("[data-testid=schedule-keep]").Input("7");
        cut.ClickAt("[data-testid=schedule-save]");
        cut.WaitForAssertion(() => Assert.Contains("Schedule saved", cut.Find("[data-testid=schedule-result]").TextContent, StringComparison.Ordinal));
        Assert.True(page.Scheduler.GetStatus().ScheduleSaved);

        cut.ClickAt("[data-testid=schedule-use-configuration]");
        Assert.Equal("true", cut.Find("[data-testid=schedule-reset-dialog]").GetAttribute("data-open"));
        Assert.True(File.Exists(Path.Combine(data, BackupScheduleSettings.FileName))); // nothing before the confirmation
        cut.ClickAt("[data-testid=schedule-reset-confirm]");

        cut.WaitForAssertion(() => Assert.Contains("From configuration", cut.Find("[data-testid=schedule-source]").TextContent, StringComparison.Ordinal), TimeSpan.FromSeconds(10));
        Assert.False(File.Exists(Path.Combine(data, BackupScheduleSettings.FileName)));
        Assert.Equal("14", cut.Find("[data-testid=schedule-keep]").GetAttribute("value"));
        Assert.Equal(2, page.Audit.Lines.Count(l => l.Action == AuditActions.BackupSchedule));
    }

    [Fact]
    public void Schedule_WithoutADataFolder_IsConfigurationOnly_AndSaysSoBesideSave()
    {
        var page = Create(backupDirectory: ExistingBackupDir());
        using var ctx = page.Context;
        var cut = ctx.Render<Backup>();

        cut.Find("[data-testid=schedule-keep]").Input("7");

        Assert.True(cut.Find("[data-testid=schedule-save]").HasAttribute("disabled"));
        Assert.Contains("comes from configuration", cut.Find("[data-testid=schedule-save-why]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Backups_WithoutAScheduledPassphrase_NamesEverySecretLeftOut_AndLinksTheSettingAndItsDocs()
    {
        var page = Create(backupDirectory: ExistingBackupDir(), dataPath: Path.Combine(_root, "data"));
        using var ctx = page.Context;
        var cut = ctx.Render<Backup>();

        var item = cut.Find("[data-testid=scheduled-no-passphrase]");
        Assert.Contains("Scheduled backups carry no secrets", item.TextContent, StringComparison.Ordinal);
        Assert.Contains("the API keys, saved tokens, share password and CA", item.TextContent, StringComparison.Ordinal);
        Assert.Contains("MirbadLLM:Backup:Passphrase", item.TextContent, StringComparison.Ordinal);
        // OP-07: the setting on this page and its documentation page.
        Assert.Equal("#schedule", cut.Find("[data-testid=scheduled-no-passphrase-setting]").GetAttribute("href"));
        Assert.Contains("backup-and-restore.md", cut.Find("[data-testid=scheduled-no-passphrase-docs]").TextContent, StringComparison.Ordinal);
        Assert.Equal(BackupPages.DocsSite, cut.Find("[data-testid=scheduled-no-passphrase-docs]").GetAttribute("href"));
    }

    // ---- Destination (NAS share) ----

    internal static (BackupDestinationManager Manager, FakeBackupMountClient Client, FakeReauth Reauth) AddDestination(Bunit.BunitContext ctx, FakeBackupMountClient? client = null,
        BackupDestinationSecretStore? saved = null)
    {
        client ??= new FakeBackupMountClient();
        var reauth = new FakeReauth();
        var directory = new BackupDirectory(Options.Create(new BackupOptions { Directory = "/backups" }),
            () => client.Mount.Mounted ? "650 600 0:61 / /backups rw - cifs //192.0.2.200/backups/mirbadllm rw" : "");
        var manager = new BackupDestinationManager(client, directory, NullLogger<BackupDestinationManager>.Instance, reauth, saved);
        ctx.Services.AddSingleton<IAdminReauthenticator>(reauth);
        ctx.Services.AddSingleton<IBackupDestinationManager>(manager);
        return (manager, client, reauth);
    }

    [Fact]
    public void Destination_WithoutTheHostAgent_StaysOnTheLocalDisk_AndSaysWhy()
    {
        var page = Create(backupDirectory: ExistingBackupDir());
        using var ctx = page.Context;
        AddDestination(ctx, new FakeBackupMountClient { Unavailable = new HostAgentUnavailableException("The host agent is not installed (no socket).") });

        var cut = ctx.Render<Backup>();

        Assert.Contains("Local disk", cut.Find("[data-testid=destination-status]").TextContent, StringComparison.Ordinal);
        Assert.Contains("dgx's own disk, at /srv/mirbadllm/backups", cut.Find("[data-testid=destination-no-agent]").TextContent, StringComparison.Ordinal);
        // One Setup item names the node; the agent's message is shown with it, open.
        var item = cut.Find("[data-testid=setup-checklist] [data-testid=destination-agent-missing]");
        Assert.Equal("optional", item.GetAttribute("data-level"));
        Assert.Contains("A NAS share can't be set up on dgx yet", item.QuerySelector(".c-bk-setup-title")!.TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("host agent isn't installed", item.QuerySelector(".c-bk-setup-fix")!.TextContent, StringComparison.Ordinal);
        Assert.Contains("host agent isn't installed", item.QuerySelector(".c-bk-setup-details")!.TextContent, StringComparison.Ordinal);
        Assert.Contains("host-services.md", item.TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=destination-kind]"));
        Assert.Empty(cut.FindAll("[data-testid=destination-save]"));
        // With no form, Destination trades places with Setup, whose items read at full width (KIT rule 1).
        Assert.Equal(["schedule-card:c-s4", "setup-checklist:c-s8"], CardsBeside(cut, "schedule-card"));
        Assert.Equal(["backup-files-card:c-s8", "destination-panel:c-s4"], CardsBeside(cut, "backup-files-card"));
        Assert.Equal("Docs: host-services.md", cut.Find("[data-testid=destination-panel] .c-cf [data-testid=destination-no-agent-docs]").TextContent.Trim());
    }

    /// <summary>The cards of the grid row that holds the card, in order, each with its span class.</summary>
    private static string[] CardsBeside(IRenderedComponent<Backup> cut, string testId) =>
        [.. cut.Find($"[data-testid={testId}]").ParentElement!.Children.Where(c => c.ClassList.Contains("c-card"))
            .Select(c => $"{c.GetAttribute("data-testid")}:{c.ClassList.Single(k => k.StartsWith("c-s", StringComparison.Ordinal))}")];

    [Fact]
    public void Destination_WhileTheHostAgentIsAsked_IsABusyCard_ThenTheForm_InTheDrawnLayout()
    {
        // cov 14: "Checking where backups go…" while the host agent answers; the cards do not move once it has.
        var page = Create(backupDirectory: ExistingBackupDir());
        using var ctx = page.Context;
        var answer = new TaskCompletionSource();
        AddDestination(ctx, new FakeBackupMountClient { StatusGate = answer.Task });
        var cut = ctx.Render<Backup>();

        var card = cut.Find("[data-testid=destination-panel]");
        Assert.Equal("true", card.GetAttribute("aria-busy"));
        Assert.Contains("Checking where backups go…", card.QuerySelector(".c-note")!.TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=destination-kind]"));
        Assert.Equal(["schedule-card:c-s4", "destination-panel:c-s8"], CardsBeside(cut, "schedule-card"));

        answer.SetResult();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=destination-kind]")), TimeSpan.FromSeconds(10));
        Assert.Null(cut.Find("[data-testid=destination-panel]").GetAttribute("aria-busy"));
        Assert.Equal(["schedule-card:c-s4", "destination-panel:c-s8"], CardsBeside(cut, "schedule-card"));
    }

    [Fact]
    public void Destination_ShowsTheFieldsOfEachKind_AndWhyTestAndSaveAreOff()
    {
        var page = Create(backupDirectory: ExistingBackupDir());
        using var ctx = page.Context;
        AddDestination(ctx);
        var cut = ctx.Render<Backup>();

        Assert.Equal("true", cut.Find("[data-testid=destination-kind-local]").GetAttribute("aria-pressed"));
        Assert.Contains("on dgx's disk", cut.Find("[data-testid=destination-local-note]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=destination-fields]"));
        Assert.Empty(cut.FindAll("[data-testid=destination-disconnect]")); // nothing to disconnect
        Assert.Equal(["schedule-card:c-s4", "destination-panel:c-s8"], CardsBeside(cut, "schedule-card")); // the drawn layout, with a form
        Assert.Equal(["backup-files-card:c-s8", "setup-checklist:c-s4"], CardsBeside(cut, "backup-files-card"));

        cut.ClickAt("[data-testid=destination-kind-smb]");
        var server = cut.Find("[data-testid=destination-server]");
        Assert.Equal("192.0.2.200", server.GetAttribute("placeholder"));
        Assert.True(string.IsNullOrEmpty(server.GetAttribute("value")));
        Assert.Equal("destination-server-hint", server.GetAttribute("aria-describedby"));
        foreach (string id in new[] { "share", "subfolder", "username", "password", "domain", "smb-version" })
        {
            Assert.NotNull(cut.Find($"[data-testid=destination-{id}]"));
            Assert.NotNull(cut.Find($"[data-testid=info-toggle-destination-{id}]"));
        }

        Assert.Equal("password", cut.Find("[data-testid=destination-password]").GetAttribute("type"));
        Assert.Equal("3.0", cut.Find("[data-testid=destination-smb-version]").GetAttribute("value"));
        Assert.True(cut.Find("[data-testid=destination-test]").HasAttribute("disabled"));
        Assert.Contains("Server, Share, Username and Password are empty", cut.Find("[data-testid=destination-test-why]").TextContent, StringComparison.Ordinal);
        Assert.True(cut.Find("[data-testid=destination-save]").HasAttribute("disabled"));

        cut.ClickAt("[data-testid=destination-kind-nfs]");
        Assert.Equal("/volume1/backups", cut.Find("[data-testid=destination-share]").GetAttribute("placeholder"));
        Assert.NotNull(cut.Find("[data-testid=destination-nfs-version]"));
        Assert.Empty(cut.FindAll("[data-testid=destination-username]"));
        Assert.Empty(cut.FindAll("[data-testid=destination-password]"));
        Assert.Empty(cut.FindAll("[data-testid=destination-domain]"));
        Assert.Contains("Server and Export path are empty", cut.Find("[data-testid=destination-test-why]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Destination_TestConnection_ShowsTheResultBesideTheButton()
    {
        var page = Create(backupDirectory: ExistingBackupDir());
        using var ctx = page.Context;
        var (_, client, reauth) = AddDestination(ctx, new FakeBackupMountClient
        {
            TestAnswer = new HostAgentBackupMountTest(false, "Could not mount //192.0.2.200/backups: mount error(13): Permission denied — check the username and password."),
        });
        var cut = ctx.Render<Backup>();

        FillSmb(cut, password: "nas-secret");
        cut.ClickAt("[data-testid=destination-test]");

        cut.WaitForAssertion(() => Assert.Contains("check the username and password", cut.Find("[data-testid=destination-test-result]").TextContent, StringComparison.Ordinal),
            TimeSpan.FromSeconds(10));
        Assert.Equal("alert", cut.Find("[data-testid=destination-test-result]").GetAttribute("role"));
        var tested = Assert.Single(client.Tested);
        Assert.Equal("nas-secret", tested.Password);
        Assert.Equal(0, reauth.Calls); // a test changes nothing, so it needs no admin password
        Assert.Empty(client.Sent);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Destination_Save_UsesTheSession_AndAnonymousChangesNothing(bool signedIn)
    {
        var page = Create(backupDirectory: ExistingBackupDir());
        if (!signedIn) page.Auth.SetNotAuthorized();
        using var ctx = page.Context;
        var (_, client, reauth) = AddDestination(ctx);
        var cut = ctx.Render<Backup>();

        FillSmb(cut, password: "nas-secret");
        cut.ClickAt("[data-testid=destination-save]");

        var plan = cut.Find("[data-testid=destination-save-plan]").TextContent;
        Assert.Contains("mounts //192.0.2.200/backups/mirbadllm at /srv/mirbadllm/backups on dgx", plan, StringComparison.Ordinal);
        Assert.Contains("Existing local backups stay on the local disk underneath", plan, StringComparison.Ordinal);
        Assert.False(cut.Find("[data-testid=destination-save-confirm]").HasAttribute("disabled"));
        cut.ClickAt("[data-testid=destination-save-confirm]");
        if (!signedIn)
        {
            cut.WaitForAssertion(() => Assert.Contains("Sign in to the portal", cut.Find("[data-testid=destination-save-dialog-refusal]").TextContent, StringComparison.Ordinal));
            Assert.Empty(client.Sent);
            Assert.Equal("true", cut.Find("[data-testid=destination-save-dialog]").GetAttribute("data-open"));
            return;
        }

        cut.WaitForAssertion(() => Assert.Equal("false", cut.Find("[data-testid=destination-save-dialog]").GetAttribute("data-open")), TimeSpan.FromSeconds(10));
        var sent = Assert.Single(client.Sent);
        Assert.Equal("nas-secret", sent.Password);
        Assert.Equal(1, reauth.Calls);
        Assert.Contains("Connected", cut.Find("[data-testid=destination-status]").TextContent, StringComparison.Ordinal);
        // OP-02: the destination is stated once, in the Stored on figure; the card's note says where and how much is free.
        Assert.Contains("//192.0.2.200/backups/mirbadllm", cut.Find("[data-testid=stored-on]").TextContent, StringComparison.Ordinal);
        Assert.Contains("1.2 TB free of 4 TB", cut.Find("[data-testid=destination-panel] .c-ch .c-note").TextContent, StringComparison.Ordinal);

        // The share password is not kept in the form, so it is never rendered back.
        Assert.True(string.IsNullOrEmpty(cut.Find("[data-testid=destination-password]").GetAttribute("value")));
        Assert.DoesNotContain("nas-secret", cut.Markup, StringComparison.Ordinal);
        Assert.Equal("dgx-backup", cut.Find("[data-testid=destination-username]").GetAttribute("value"));
    }

    [Fact]
    public void Destination_TheSmbPassword_IsAskedForOnlyWhenItChanges()
    {
        var page = Create(backupDirectory: ExistingBackupDir());
        using var ctx = page.Context;
        var saved = new BackupDestinationSecretStore(Path.Combine(_root, "data"), new EphemeralDataProtectionProvider());
        saved.Save(new BackupDestinationRequest { Kind = BackupDestinationKind.Smb, Server = "192.0.2.200", Share = "backups", Subfolder = "mirbadllm", Username = "dgx-backup", Password = "nas-secret" });
        var (manager, client, _) = AddDestination(ctx, new FakeBackupMountClient { Mount = FakeBackupMountClient.Configured(mounted: true) }, saved);
        var asked = new ExportCounter(manager);
        ctx.Services.AddSingleton<IBackupDestinationManager>(asked);
        var cut = ctx.Render<Backup>();

        // The configured share with its password kept: the box may stay empty, and Save sends the kept password.
        Assert.Equal("Saved", cut.Find("[data-testid=destination-password]").GetAttribute("placeholder"));
        Assert.Contains("Leave empty to keep the saved one", cut.Find("#destination-password-hint").TextContent, StringComparison.Ordinal);
        Assert.False(cut.Find("[data-testid=destination-save]").HasAttribute("disabled"));
        cut.ClickAt("[data-testid=destination-save]");
        Assert.Contains("the saved NAS password is used again", cut.Find("[data-testid=destination-save-plan]").TextContent, StringComparison.Ordinal);
        cut.ClickAt("[data-testid=destination-save-confirm]");
        cut.WaitForAssertion(() => Assert.Equal("nas-secret", Assert.Single(client.Sent).Password), TimeSpan.FromSeconds(10));

        // Another server: the password is needed again, and Save says so.
        cut.Find("[data-testid=destination-server]").Input("192.0.2.201");
        Assert.True(cut.Find("[data-testid=destination-save]").HasAttribute("disabled"));
        Assert.Contains("Password is empty", cut.Find("[data-testid=destination-test-why]").TextContent, StringComparison.Ordinal);
        // The fix round's item 7: the page asked yes or no; it never loaded the password itself.
        Assert.Equal(0, asked.Exports);
        Assert.Empty(cut.FindAll("[data-testid=destination-password-not-kept]"));
    }

    /// <summary>Counts the calls that return the kept SMB password in clear text; everything else goes to the real manager.</summary>
    private sealed class ExportCounter(IBackupDestinationManager inner) : IBackupDestinationManager
    {
        public int Exports { get; private set; }

        public Task<BackupDestinationStatus> GetStatusAsync(CancellationToken ct = default) => inner.GetStatusAsync(ct);

        public Task<BackupDestinationTestResult> TestAsync(BackupDestinationRequest request, CancellationToken ct = default) => inner.TestAsync(request, ct);

        public Task<BackupDestinationStatus> ApplyAsync(BackupDestinationRequest request, System.Security.Claims.ClaimsPrincipal? user, string clientKey, CancellationToken ct = default) =>
            inner.ApplyAsync(request, user, clientKey, ct);

        public Task<BackupDestinationStatus> DisconnectAsync(System.Security.Claims.ClaimsPrincipal? user, string clientKey, CancellationToken ct = default) => inner.DisconnectAsync(user, clientKey, ct);

        public Task<BackupDestinationInfo?> DescribeForBackupAsync(CancellationToken ct = default) => inner.DescribeForBackupAsync(ct);

        public Task<string?> CheckBeforeBackupAsync(CancellationToken ct = default) => inner.CheckBeforeBackupAsync(ct);

        public Task<BackupDestinationRequest?> ExportForBackupAsync(CancellationToken ct = default)
        {
            Exports++;
            return inner.ExportForBackupAsync(ct);
        }

        public bool HasKeptPassword(BackupDestinationRequest request) => inner.HasKeptPassword(request);
    }

    [Fact]
    public void Destination_ASharePasswordNotKept_IsASetupItem_AskedOfTheBackend()
    {
        // The kept settings name the share but hold no password (a save before passwords were kept).
        var page = Create(backupDirectory: ExistingBackupDir());
        using var ctx = page.Context;
        var saved = new BackupDestinationSecretStore(Path.Combine(_root, "data"), new EphemeralDataProtectionProvider());
        saved.Save(new BackupDestinationRequest { Kind = BackupDestinationKind.Smb, Server = "192.0.2.200", Share = "backups", Subfolder = "mirbadllm", Username = "dgx-backup" });
        AddDestination(ctx, new FakeBackupMountClient { Mount = FakeBackupMountClient.Configured(mounted: true) }, saved);

        var cut = ctx.Render<Backup>();

        Assert.NotNull(cut.Find("[data-testid=destination-password-not-kept]"));
        Assert.Null(cut.Find("[data-testid=destination-password]").GetAttribute("placeholder"));
    }

    [Fact]
    public void Destination_Disconnect_AsksFirst_AndUsesTheSignedInSession()
    {
        var page = Create(backupDirectory: ExistingBackupDir());
        using var ctx = page.Context;
        var (_, client, _) = AddDestination(ctx, new FakeBackupMountClient { Mount = FakeBackupMountClient.Configured(mounted: true) });
        var cut = ctx.Render<Backup>();

        Assert.Equal("true", cut.Find("[data-testid=destination-kind-smb]").GetAttribute("aria-pressed"));
        Assert.Equal("192.0.2.200", cut.Find("[data-testid=destination-server]").GetAttribute("value"));

        cut.ClickAt("[data-testid=destination-disconnect]");
        Assert.Equal(0, client.Removes);
        Assert.False(cut.Find("[data-testid=destination-disconnect-confirm]").HasAttribute("disabled"));
        cut.ClickAt("[data-testid=destination-disconnect-confirm]");

        cut.WaitForAssertion(() => Assert.Equal(1, client.Removes), TimeSpan.FromSeconds(10));
        cut.WaitForAssertion(() => Assert.Contains("Local disk", cut.Find("[data-testid=destination-status]").TextContent, StringComparison.Ordinal),
            TimeSpan.FromSeconds(10));
    }

    [Fact]
    public void Destination_WithoutAdminLogin_SaveAndDisconnectAreOff_WithTheReason()
    {
        var page = Create(backupDirectory: ExistingBackupDir());
        using var ctx = page.Context;
        AddDestination(ctx, new FakeBackupMountClient { Mount = FakeBackupMountClient.Configured(mounted: true) });
        ctx.Services.AddSingleton<IAdminReauthenticator>(new FakeReauth { LoginEnabled = false });
        var cut = ctx.Render<Backup>();

        Assert.True(cut.Find("[data-testid=destination-save]").HasAttribute("disabled"));
        Assert.Equal("Needs the admin login", cut.Find("[data-testid=destination-save-why]").TextContent);
        Assert.True(cut.Find("[data-testid=destination-disconnect]").HasAttribute("disabled"));
        Assert.Contains("MirbadLLM__AdminPassword", cut.Find("[data-testid=destination-login-hint]").TextContent, StringComparison.Ordinal);
        cut.Find("[data-testid=destination-password]").Input("nas-secret");
        Assert.False(cut.Find("[data-testid=destination-test]").HasAttribute("disabled")); // Test still works
    }

    [Fact]
    public void Destination_ShareConfiguredButNotVisible_WarnsThatBackupsAreSkipped()
    {
        var page = Create(backupDirectory: ExistingBackupDir());
        using var ctx = page.Context;
        AddDestination(ctx, new FakeBackupMountClient { Mount = FakeBackupMountClient.Configured(mounted: false) });

        var cut = ctx.Render<Backup>();

        Assert.Contains("Not mounted", cut.Find("[data-testid=destination-status]").TextContent, StringComparison.Ordinal);
        Assert.Contains("scheduled backups are skipped", cut.Find("[data-testid=destination-share-missing]").TextContent, StringComparison.Ordinal);
        Assert.Equal("#dest", cut.Find("[data-testid=destination-share-missing-setting]").GetAttribute("href"));
    }

    [Fact]
    public void Destination_IsFilledFromTheAddress_ThatRestoresUseTheseSettingsBuilds()
    {
        var page = Create(backupDirectory: ExistingBackupDir());
        using var ctx = page.Context;
        AddDestination(ctx);
        var info = new BackupDestinationInfo("smb", "192.0.2.200", "backups", "mirbadllm", "dgx-backup", null, "3.0", "//192.0.2.200/backups/mirbadllm");
        ctx.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().NavigateTo(BackupPages.DestinationPrefill(info));

        var cut = ctx.Render<Backup>();

        cut.WaitForAssertion(() => Assert.Equal("192.0.2.200", cut.Find("[data-testid=destination-server]").GetAttribute("value")), TimeSpan.FromSeconds(10));
        Assert.Equal("true", cut.Find("[data-testid=destination-kind-smb]").GetAttribute("aria-pressed"));
        Assert.Equal("mirbadllm", cut.Find("[data-testid=destination-subfolder]").GetAttribute("value"));
        Assert.Equal("dgx-backup", cut.Find("[data-testid=destination-username]").GetAttribute("value"));
        Assert.True(string.IsNullOrEmpty(cut.Find("[data-testid=destination-password]").GetAttribute("value")));
    }

    private static void FillSmb(IRenderedComponent<Backup> cut, string password)
    {
        cut.ClickAt("[data-testid=destination-kind-smb]");
        cut.Find("[data-testid=destination-server]").Input("192.0.2.200");
        cut.Find("[data-testid=destination-share]").Input("backups");
        cut.Find("[data-testid=destination-subfolder]").Input("mirbadllm");
        cut.Find("[data-testid=destination-username]").Input("dgx-backup");
        cut.Find("[data-testid=destination-password]").Input(password);
        Assert.False(cut.Find("[data-testid=destination-save]").HasAttribute("disabled"));
    }

    internal sealed class RecordingAudit : IAuditLog
    {
        private readonly System.Collections.Concurrent.ConcurrentQueue<AuditRecord> _lines = new();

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
