using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.WebUtilities;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Recovery;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.Web.Components.Pages;

/// <summary>Backups: the destination (NAS share) and the Setup items.</summary>
public partial class Backup
{
    private IBackupDestinationManager? _destinations;
    private BackupDestinationStatus? _destination;
    private BackupDestinationKind _destKind = BackupDestinationKind.Local;
    private BackupDestinationRequest _dest = new();
    private BackupDestinationTestResult? _destTest;
    private bool _destTesting;
    private bool _destSaveOpen;
    private bool _destDisconnectOpen;
    private string? _destError;
    private bool _isAdmin;
    private readonly Dictionary<(string Server, string Share, string User), bool> _keptPasswords = [];

    private static RenderFragment NeedsLogin => Text("Needs the Admin role.");

    private async Task LoadDestinationAsync(bool prefill)
    {
        if (_destinations is null)
        {
            _destination = new BackupDestinationStatus(false, BackupDestinationManager.AgentMissingMessage, BackupDestinationKind.Local, null,
                BackupDestinationManager.HostPath, false, null, null, null, null, null, false);
            return;
        }

        _destination = await _destinations.GetStatusAsync();
        _keptPasswords.Clear();
        if (prefill)
        {
            Prefill(_destination.Kind, _destination.Configured);
        }
    }

    /// <summary>Fills the form from a configuration (never a password: it is never shown again).</summary>
    private void Prefill(BackupDestinationKind kind, BackupDestinationInfo? info)
    {
        _destKind = kind;
        _dest = new BackupDestinationRequest { Kind = kind == BackupDestinationKind.Local ? BackupDestinationKind.Smb : kind };
        if (info is not null)
        {
            _dest.Server = info.Server;
            _dest.Share = info.Share;
            _dest.Subfolder = info.Subfolder;
            _dest.Username = info.Username;
            _dest.Domain = info.Domain;
            if (kind == BackupDestinationKind.Smb && info.Version.Length > 0)
            {
                _dest.SmbVersion = info.Version;
            }
            else if (kind == BackupDestinationKind.Nfs && info.Version.Length > 0)
            {
                _dest.NfsVersion = info.Version;
            }
        }
    }

    /// <summary>Restore's "Use these settings in Backups" (<see cref="BackupPages.DestinationPrefill"/>): the form takes the backup's share.</summary>
    private void PrefillFromAddress()
    {
        var query = QueryHelpers.ParseQuery(Nav.ToAbsoluteUri(Nav.Uri).Query);
        if (!query.TryGetValue("dest", out var kind) || !query.TryGetValue("server", out var server) || !query.TryGetValue("share", out var share))
        {
            return;
        }

        string type = string.Equals(kind.ToString(), "nfs", StringComparison.OrdinalIgnoreCase) ? "nfs" : "smb";
        string? Get(string key) => query.TryGetValue(key, out var v) && v.ToString().Length > 0 ? v.ToString() : null;
        var info = new BackupDestinationInfo(type, server.ToString(), share.ToString(), Get("sub"), Get("user"), Get("domain"), Get("version") ?? "", "");
        Prefill(type == "nfs" ? BackupDestinationKind.Nfs : BackupDestinationKind.Smb, info);
        _destTest = null;
    }

    private void SetDestinationKind(BackupDestinationKind kind)
    {
        _destKind = kind;
        _destTest = null;
        _destError = null;
        if (kind != BackupDestinationKind.Local)
        {
            _dest.Kind = kind;
        }
    }

    /// <summary>
    /// The SMB password is asked for only when it changes (changes.md 7.8): the form may leave it empty when MirbadLLM keeps
    /// the password of the share the form names. The backend answers yes or no with the rule Test and Save use.
    /// </summary>
    private bool PasswordKeptForForm => _destKind == BackupDestinationKind.Smb && PasswordKept(_dest.Server, _dest.Share, _dest.Username);

    /// <summary>The configured share is SMB and backups do not carry its password (it was saved before passwords were kept).</summary>
    private bool ConfiguredPasswordMissing =>
        _destination is { Kind: BackupDestinationKind.Smb, Configured: { } c } && !PasswordKept(c.Server, c.Share, c.Username);

    /// <summary>Asked once per server, share and user until the destination is read again (each answer reads the kept file).</summary>
    private bool PasswordKept(string server, string share, string? user)
    {
        var key = (server.Trim(), share.Trim(), user?.Trim() ?? "");
        if (!_keptPasswords.TryGetValue(key, out bool kept))
        {
            _keptPasswords[key] = kept = _destinations?.HasKeptPassword(
                new BackupDestinationRequest { Kind = BackupDestinationKind.Smb, Server = key.Item1, Share = key.Item2, Username = key.Item3 }) == true;
        }

        return kept;
    }

    /// <summary>What the form still needs, or null when it is complete.</summary>
    private string? Missing
    {
        get
        {
            var missing = new List<string>();
            if (string.IsNullOrWhiteSpace(_dest.Server))
            {
                missing.Add("Server");
            }

            if (string.IsNullOrWhiteSpace(_dest.Share))
            {
                missing.Add(_destKind == BackupDestinationKind.Smb ? "Share" : "Export path");
            }

            if (_destKind == BackupDestinationKind.Smb && string.IsNullOrWhiteSpace(_dest.Username))
            {
                missing.Add("Username");
            }

            if (_destKind == BackupDestinationKind.Smb && string.IsNullOrEmpty(_dest.Password) && !PasswordKeptForForm)
            {
                missing.Add("Password");
            }

            return missing.Count == 0 ? null : UiFormat.JoinNames(missing, "and") + (missing.Count == 1 ? " is empty" : " are empty");
        }
    }

    private string? TestOff => !_isAdmin ? RoleGate.Reason(UserRole.Admin) : _destTesting ? "Testing…" : Missing is { } missing ? $"Test and Save are off: {missing}." : null;

    private string? SaveOff => !_isAdmin ? "Needs the Admin role" : Missing is not null ? "Fill the fields first" : null;

    /// <summary>The destination card's note: where the share is mounted and its space, or the node's own disk.</summary>
    private string DestinationNote =>
        _destination is null ? ""
        : _destination.Kind == BackupDestinationKind.Local || _destination.Configured is null
            ? _destination.ContainerSeesShare ? "a network share mounted outside MirbadLLM" : $"{HostNode}'s own disk"
        : _destination.ContainerSeesShare
            ? _destination.FreeBytes is { } free ? $"on {HostNode} · {BackupDestinationStatus.FormatBytes(free)} free of {BackupDestinationStatus.FormatBytes(_destination.TotalBytes ?? 0)}" : $"mounted on {HostNode}"
        : _destination.HostMounted ? $"mounted on {HostNode}, not yet visible to MirbadLLM"
        : $"not mounted on {HostNode}";

    /// <summary>What will be mounted, as the agent will write it: //server/share[/subfolder] or server:/export[/subfolder].</summary>
    private string SourcePreview
    {
        get
        {
            string server = _dest.Server.Trim();
            string share = _dest.Share.Trim();
            string sub = string.IsNullOrWhiteSpace(_dest.Subfolder) ? "" : "/" + _dest.Subfolder.Trim().Trim('/');
            return _destKind == BackupDestinationKind.Smb ? $"//{server}/{share}{sub}" : $"{server}:{share.TrimEnd('/')}{sub}";
        }
    }

    private BackupDestinationRequest CurrentRequest()
    {
        _dest.Kind = _destKind;
        return _dest;
    }

    private async Task TestDestinationAsync()
    {
        if (_destinations is null || Missing is not null)
        {
            return;
        }

        _destTest = null;
        _destError = null;
        _destTesting = true;
        try
        {
            _destTest = await _destinations.TestAsync(CurrentRequest());
        }
        finally
        {
            _destTesting = false;
        }
    }

    private void OpenSave()
    {
        _destError = null;
        _destSaveOpen = true;
    }

    private void OpenDisconnect()
    {
        _destError = null;
        _destDisconnectOpen = true;
    }

    /// <summary>Save destination: a refusal stays in its dialog (XC-04); a save reports in a toast and the card's state.</summary>
    private async Task<Outcome?> SaveDestinationAsync()
    {
        if (_destinations is null)
        {
            return Outcome.Fail("This master cannot change the backup destination.");
        }

        try
        {
            _destination = await _destinations.ApplyAsync(CurrentRequest(), _caller?.User, _caller?.ClientKey ?? AdminCallers.UnknownClient);
        }
        catch (Exception ex) when (ex is AdminReauthenticationException or BackupDestinationException)
        {
            return Outcome.Fail(FailureText.Show(ex.Message)!);
        }

        _keptPasswords.Clear();
        _destTest = null;
        _dest.Password = null;
        Prefill(_destination.Kind, _destination.Configured);
        _schedule = Scheduler.GetStatus();
        Toast(Outcome.Ok($"Destination saved: {_destination.Configured?.Source ?? "the local disk"}."));
        return null;
    }

    private async Task<Outcome?> DisconnectDestinationAsync()
    {
        if (_destinations is null)
        {
            return Outcome.Fail("This master cannot change the backup destination.");
        }

        try
        {
            _destination = await _destinations.DisconnectAsync(_caller?.User, _caller?.ClientKey ?? AdminCallers.UnknownClient);
        }
        catch (Exception ex) when (ex is AdminReauthenticationException or BackupDestinationException)
        {
            return Outcome.Fail(FailureText.Show(ex.Message)!);
        }

        _keptPasswords.Clear();
        Prefill(_destination.Kind, _destination.Configured);
        _schedule = Scheduler.GetStatus();
        Toast(Outcome.Ok($"Share disconnected. Backups now go to {HostNode}'s disk at {BackupDestinationManager.HostPath}."));
        return null;
    }

    private static (Tone Tone, string Icon, string Label) DestinationLook(BackupDestinationStatus status)
    {
        if (status.Kind == BackupDestinationKind.Local || status.Configured is null)
        {
            return status.ContainerSeesShare ? (Tone.Ready, "state-ready", "Network share") : (Tone.Idle, "server", "Local disk");
        }

        if (status.ContainerSeesShare)
        {
            return (Tone.Ready, "state-ready", "Connected");
        }

        return status.HostMounted ? (Tone.Busy, "warning", "Not visible yet") : (Tone.Failed, "state-failed", "Not mounted");
    }

    // --- Setup items (changes.md 7.10, OP-07) ---

    /// <summary>How much one setup item matters: it stops backups, it weakens them, or it is an option not taken.</summary>
    public enum SetupLevel
    {
        Needed,
        Recommended,
        Optional,
    }

    /// <summary>One setup item in operator words: what is wrong, how to fix it, the raw message, the setting on this page and its documentation.</summary>
    public sealed record SetupItem(string TestId, SetupLevel Level, string Title, RenderFragment Fix, string? Details, string? SettingHref, string? SettingText, string DocPage);

    private static string SetupTag(SetupLevel level) => level switch
    {
        SetupLevel.Needed => "c-tag c-tag--bad",
        SetupLevel.Recommended => "c-tag c-tag--warn",
        _ => "c-tag",
    };

    private string SetupNote
    {
        get
        {
            var items = SetupItems();
            int needed = items.Count(i => i.Level == SetupLevel.Needed);
            return items.Count == 0 ? "nothing to do"
                : needed > 0 ? $"{needed} of {items.Count} item{(items.Count == 1 ? "" : "s")} stop{(needed == 1 ? "s" : "")} backups"
                : $"{items.Count} item{(items.Count == 1 ? "" : "s")} to consider";
        }
    }
}
