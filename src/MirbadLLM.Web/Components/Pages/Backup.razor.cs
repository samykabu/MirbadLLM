using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.JSInterop;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Recovery;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.Web.Components.Pages;

/// <summary>The code of Backups: the schedule, the destination, the files, Download a copy and the Setup items.</summary>
public partial class Backup
{
    private const int FilesPageSize = 5;

    [Inject] private BackupService Backups { get; set; } = null!;

    [Inject] private BackupDownloadTokens DownloadTokens { get; set; } = null!;

    [Inject] private BackupScheduler Scheduler { get; set; } = null!;

    [Inject] private RestoreJobService Restores { get; set; } = null!;

    [Inject] private IJSRuntime JS { get; set; } = null!;

    [Inject] private IServiceProvider ServiceProvider { get; set; } = null!;

    [Inject] private NavigationManager Nav { get; set; } = null!;

    [CascadingParameter] private Task<AuthenticationState>? AuthenticationState { get; set; }

    private BackupScheduleStatus _schedule = null!;
    private int _filesPage = 1;
    private int? _filesSize;
    private IJSObjectReference? _module;

    /// <summary>The node MirbadLLM (the controller) runs on, where backups are written and shares are mounted.</summary>
    private string HostNode { get; set; } = RegistryMigrationOptions.DefaultBootstrapNodeId;

    protected override void OnInitialized()
    {
        // The old Restore tab (phase 1's menu entry, bookmarks): Restore is a page of its own now (changes.md 7.1).
        var query = QueryHelpers.ParseQuery(Nav.ToAbsoluteUri(Nav.Uri).Query);
        if (query.TryGetValue("tab", out var tab) && string.Equals(tab.ToString(), "restore", StringComparison.OrdinalIgnoreCase))
        {
            Nav.NavigateTo(ObjectLinks.Restore, replace: true);
        }

        _schedule = Scheduler.GetStatus();
        ResetScheduleForm();
        Restores.Changed += OnRestoreChanged;
    }

    protected override async Task OnInitializedAsync()
    {
        _destinations = ServiceProvider.GetService<IBackupDestinationManager>();
        _isAdmin = ServiceProvider.Can(UserRole.Admin);
        var caller = await AdminCallers.ResolveAsync(ServiceProvider, AuthenticationState);
        _caller = caller;
        HostNode = await BackupPages.HostNodeAsync(ServiceProvider);
        await LoadDestinationAsync(prefill: true);
        PrefillFromAddress();
    }

    private void OnRestoreChanged(RestoreJobSnapshot snapshot) => _ = InvokeAsync(StateHasChanged);

    private static string Pressed(bool on) => on ? "true" : "false";

    private static RenderFragment Text(string text) => builder => builder.AddContent(0, text);

    // --- Back up now (changes.md 7.4, 7.5) ---

    private bool _runningNow;

    /// <summary>Why Back up now is off, beside it (OP-01); null when it can run.</summary>
    private string? BackUpNowOff =>
        !_isAdmin ? RoleGate.Reason(UserRole.Admin)
        : _runningNow ? "A backup is being written"
        : !_schedule.Enabled ? "Off: no backup folder is configured. See Setup."
        : !_schedule.DirectoryCheck.Ready ? "Off: MirbadLLM cannot write to the backup folder. See Setup."
        : null;

    private async Task RunNowAsync()
    {
        _runningNow = true;
        BackupRunResult? result = null;
        try
        {
            result = await Task.Run(() => Scheduler.RunNowAsync());
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // RunNowAsync records its own failures; this is only something unexpected (B 60: never an unhandled error).
            Toast(Outcome.Fail($"The backup was not written. {FailureText.Of(ex)}"));
        }
        finally
        {
            _runningNow = false;
            _schedule = Scheduler.GetStatus();
        }

        if (result is { Succeeded: true } done)
        {
            Toast(Outcome.Ok($"Backup written: {done.FileName}, {BackupPages.FileSize(done.Bytes)}{(done.HasSecrets ? ", with its encrypted part" : ", no secrets")}. It is first in the list."));
        }
        else if (result is not null)
        {
            Toast(Outcome.Fail("The backup was not written. The cause is under the figures."));
        }
    }

    private void Toast(Outcome outcome) => ServiceProvider.GetService<Toasts>()?.Show(outcome);

    // --- Stored on (OP-02) ---

    private string StoredOnKind =>
        !_schedule.Enabled ? "Nowhere"
        : _destination is null ? UiFormat.Missing
        : _destination.Kind == BackupDestinationKind.Smb && _destination.Configured is not null ? "SMB share"
        : _destination.Kind == BackupDestinationKind.Nfs && _destination.Configured is not null ? "NFS export"
        : _destination.ContainerSeesShare ? "Network share"
        : "Local disk";

    private string StoredOnWhere =>
        !_schedule.Enabled ? "no backup folder configured"
        : _destination is null ? "checking where backups go"
        : _destination.Configured is { } share && _destination.Kind != BackupDestinationKind.Local ? share.Source
        : _destination.ContainerSeesShare ? _destination.ContainerMount!.Source
        : $"{HostNode} · {_destination.HostPath}";

    // --- Schedule (changes.md 7.2) ---

    private string _sAt = "";
    private string _sKeep = "";
    private string _sHost = "";
    private bool _sCa = true;
    private string _sPass = "";
    private bool _sRemove;
    private Outcome? _scheduleOutcome;

    private void ResetScheduleForm()
    {
        _sAt = _schedule.DailyAt;
        _sKeep = _schedule.Keep.ToString(CultureInfo.InvariantCulture);
        _sHost = _schedule.HostName;
        _sCa = _schedule.IncludeCa;
        _sPass = "";
        _sRemove = false;
    }

    private BackupScheduleChange? ScheduleChange =>
        int.TryParse(_sKeep.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int keep)
            ? new BackupScheduleChange(_sAt.Trim(), keep, _sHost.Trim(), _sCa, _sPass, _sRemove)
            : null;

    private bool ScheduleChanged =>
        _sAt.Trim() != _schedule.DailyAt || _sKeep.Trim() != _schedule.Keep.ToString(CultureInfo.InvariantCulture) ||
        _sHost.Trim() != _schedule.HostName || _sCa != _schedule.IncludeCa || _sPass.Length > 0 || _sRemove;

    private string? ScheduleOff =>
        !_schedule.ScheduleEditable ? "This master has no data folder, so the schedule comes from configuration (MirbadLLM:Backup)."
        : !_isAdmin ? "Needs the Admin role"
        : ScheduleChange is not { } change ? $"Keep newest must be a whole number from 1 to {BackupScheduleSettings.MaxKeep}."
        : BackupScheduleSettings.Problem(change) is { } problem ? problem
        : !ScheduleChanged ? "Nothing changed yet."
        : null;

    /// <summary>Save schedule: a signed-in Admin (D2), as Save destination; a refusal is said beside the button.</summary>
    private async Task SaveScheduleAsync()
    {
        if (ScheduleChange is not { } change)
        {
            return;
        }

        if (_caller is not { } caller)
        {
            _scheduleOutcome = Outcome.Fail("Sign in to the portal. Nothing was saved.");
            return;
        }

        try
        {
            await Scheduler.SaveScheduleAsync(change, caller.User, caller.Actor);
        }
        catch (AdminReauthenticationException ex)
        {
            _scheduleOutcome = Outcome.Fail(FailureText.Show(ex.Message)!);
            return;
        }
        catch (ArgumentException ex)
        {
            _scheduleOutcome = Outcome.Fail(ex.Message.Split(" (Parameter", 2)[0]);
            return;
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            _scheduleOutcome = Outcome.Fail($"The schedule was not saved. {FailureText.Of(ex)}");
            return;
        }

        _schedule = Scheduler.GetStatus();
        ResetScheduleForm();
        _scheduleOutcome = Outcome.Ok($"Schedule saved: daily at {_schedule.DailyAt}, keep {_schedule.Keep}{(_schedule.NextRunAt is { } next ? $". Next run {UiFormat.ShortDate(next)}" : "")}.");
    }

    private bool _useConfigurationOpen;

    /// <summary>"Use configuration again" (fix round item 5): deletes the saved schedule, behind its dialog, for an Admin.</summary>
    private async Task<Outcome?> UseConfigurationAsync()
    {
        if (_caller is not { } caller)
        {
            return Outcome.Fail("Sign in to the portal. Nothing was changed.");
        }

        try
        {
            await Scheduler.UseConfigurationAsync(caller.User, caller.Actor);
        }
        catch (AdminReauthenticationException ex)
        {
            return Outcome.Fail(FailureText.Show(ex.Message)!);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            return Outcome.Fail($"The saved schedule was not removed. {FailureText.Of(ex)}");
        }

        _schedule = Scheduler.GetStatus();
        ResetScheduleForm();
        _scheduleOutcome = null;
        Toast(Outcome.Ok($"The schedule comes from configuration again: daily at {_schedule.DailyAt}, keep {_schedule.Keep}."));
        return null;
    }

    // --- Files (changes.md 7.3) ---

    private string FilesFooterText =>
        $"Runs keep the newest {_schedule.Keep}." + (_schedule.LastRun?.ScenarioHistoryNotice is { } notice ? " " + notice : "");

    private static readonly IReadOnlyList<int> FilesPageSizes = [FilesPageSize, 10, 25, 0];

    private BackupFileInfo? _deleting;
    private bool _deleteOpen;
    private AdminCaller? _caller;

    private void AskDelete(BackupFileInfo file)
    {
        _deleting = file;
        _deleteOpen = true;
    }

    /// <summary>Delete… asks first (XC-03); the refusal stays in the dialog, the result is a toast and the list read again.</summary>
    private async Task<Outcome?> DeleteFileAsync()
    {
        if (_deleting is not { } file)
        {
            return Outcome.Fail("No file is chosen. Close this and press Delete… on the file again.");
        }

        // A signed-in Admin (D2); the actor is the signed-in caller, never a stand-in.
        if (_caller is not { } caller)
        {
            return Outcome.Fail("Sign in to the portal. Nothing was deleted.");
        }

        BackupDeleteResult result;
        try
        {
            result = await Scheduler.DeleteFileAsync(file.Name, caller.User, caller.Actor);
        }
        catch (AdminReauthenticationException ex)
        {
            return Outcome.Fail(FailureText.Show(ex.Message)!);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Outcome.Fail($"{file.Name} was not deleted. {FailureText.Of(ex)}");
        }

        _schedule = Scheduler.GetStatus();
        _deleting = null;
        if (result == BackupDeleteResult.NotFound)
        {
            return Outcome.Fail($"{file.Name} is already gone: a run pruned it, or another admin deleted it. Close this; the list is read again.");
        }

        Toast(Outcome.Ok($"Deleted {file.Name}. {_schedule.Files.Count} file{(_schedule.Files.Count == 1 ? " is" : "s are")} left."));
        return null;
    }

    // --- Download a copy (changes.md 7.7) ---

    private bool _downloadOpen;
    private string _passphrase = "";
    private string _passphraseConfirm = "";
    private bool _downloading;
    private string? _downloadError;
    private DownloadDone? _downloaded;

    private sealed record DownloadDone(string FileName, long Bytes, bool HasSecrets, string? Url, string? ScenarioHistoryNotice);

    private void OpenDownload()
    {
        _downloadError = null;
        _downloaded = null;
        _downloadOpen = true;
    }

    private bool PassphraseMismatch => _passphraseConfirm.Length > 0 && !string.Equals(_passphrase, _passphraseConfirm, StringComparison.Ordinal);

    private bool CanDownload => !_downloading &&
        (_passphrase.Length == 0 || (_passphrase.Length >= 8 && string.Equals(_passphrase, _passphraseConfirm, StringComparison.Ordinal)));

    private string? DownloadOff =>
        !_isAdmin ? RoleGate.Reason(UserRole.Admin)
        : _downloading ? "The file is being prepared."
        : _passphrase.Length is > 0 and < 8 ? "Download is off: the passphrase has fewer than 8 characters."
        : _passphrase.Length > 0 && !string.Equals(_passphrase, _passphraseConfirm, StringComparison.Ordinal) ? "Download is off: the two passphrases differ."
        : null;

    private int StrengthLevel
    {
        get
        {
            if (_passphrase.Length == 0) return 0;
            if (_passphrase.Length < 8) return 1;
            int classes = new[] { _passphrase.Any(char.IsLower), _passphrase.Any(char.IsUpper), _passphrase.Any(char.IsDigit), _passphrase.Any(c => !char.IsLetterOrDigit(c)) }.Count(x => x);
            return _passphrase.Length >= 16 || (_passphrase.Length >= 12 && classes >= 3) ? 4 : _passphrase.Length >= 12 || classes >= 3 ? 3 : 2;
        }
    }

    /// <summary>A rough length/variety hint, not a dictionary or password-cracking estimate.</summary>
    private string StrengthText => StrengthLevel switch
    {
        0 => "Optional. With one, the API keys are included, encrypted (AES-256-GCM, key from PBKDF2-SHA256).",
        1 => "Too short: use at least 8 characters (12 or more is better).",
        4 => "Strength: Strong. Good.",
        3 => "Strength: Fair. A longer passphrase of several words is stronger.",
        _ => "Strength: Weak. A longer passphrase of several words is stronger.",
    };

    private async Task DownloadAsync()
    {
        _downloadError = null;
        _downloaded = null;
        _downloading = true;
        try
        {
            string? passphrase = _passphrase.Length == 0 ? null : _passphrase;
            var document = await Task.Run(() => Backups.CreateAsync(passphrase));
            byte[] content = BackupService.Serialize(document);
            string fileName = BackupService.FileName(document);
            string url = $"api/backup/download/{DownloadTokens.Issue(content, fileName)}";

            bool clicked = false;
            try
            {
                _module ??= await JS.InvokeAsync<IJSObjectReference>("import", "./interop.js");
                if (_module is not null)
                {
                    clicked = await _module.InvokeAsync<bool>("downloadUrl", url, fileName);
                }
            }
            catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException)
            {
                clicked = false;
            }

            _downloaded = new DownloadDone(fileName, content.Length, document.Secrets is not null, clicked ? null : url, document.ScenarioHistoryNotice);
            _passphrase = "";
            _passphraseConfirm = "";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _downloadError = $"{FailureText.Of(ex)} Nothing changed.";
        }
        finally
        {
            _downloading = false;
        }
    }

    public async ValueTask DisposeAsync()
    {
        Restores.Changed -= OnRestoreChanged;
        if (_module is not null)
        {
            try
            {
                await _module.DisposeAsync();
            }
            catch (JSDisconnectedException)
            {
                // Expected when the circuit is already gone.
            }
        }

        GC.SuppressFinalize(this);
    }
}
