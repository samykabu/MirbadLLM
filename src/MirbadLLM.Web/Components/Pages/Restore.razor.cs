using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.WebUtilities;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Recovery;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.Web.Components.Pages;

/// <summary>
/// The state of Restore: the chosen file (listed on the controller or uploaded), the passphrase and token (kept until the
/// reader leaves the page), the preview, the ticks, and the steps. Going back to a step never clears what a later step
/// chose (changes.md 7.11); only "Restore another file" starts over.
/// </summary>
public partial class Restore
{
    private const int FilesPageSize = 5;
    private const int ModelsPageSize = 5;
    private const int ProgressPageSize = 10;
    private static readonly IReadOnlyList<int> FilesPageSizes = [FilesPageSize, 10, 25, 0];
    private static readonly IReadOnlyList<int> ModelsPageSizes = [ModelsPageSize, 10, 25, 0];
    private static readonly IReadOnlyList<int> ProgressPageSizes = [ProgressPageSize, 25, 50, 0];

    private enum FileSource
    {
        None,
        Listed,
        Upload,
    }

    [Inject] private BackupScheduler Scheduler { get; set; } = null!;

    [Inject] private RestorePlanner Planner { get; set; } = null!;

    [Inject] private RestoreJobService Restores { get; set; } = null!;

    [Inject] private IServiceProvider ServiceProvider { get; set; } = null!;

    [Inject] private NavigationManager Nav { get; set; } = null!;

    [CascadingParameter] private Task<AuthenticationState>? AuthenticationState { get; set; }

    /// <summary>Fleet recovery, composed only by the multi-node host; null in the single-box wiring. Resolved once (MN-132).</summary>
    private FleetRecovery? Fleet { get; set; }

    private int _step = 1;
    private RestoreMode _mode = RestoreMode.ConfigurationImport;
    private string HostNode { get; set; } = RegistryMigrationOptions.DefaultBootstrapNodeId;
    private AdminCaller? _caller;

    // Step 1
    private IReadOnlyList<BackupFileInfo> ListedFiles { get; set; } = [];
    private string? _listError;
    private int _filesPage = 1;
    private int? _filesSize;
    private FileSource _source;
    private string? _listed;
    private byte[]? _upload;
    private string? _uploadName;
    private Outcome? _fileOutcome;
    private string _restorePassphrase = "";
    private string? _hfTokenId;
    private bool _previewing;
    private string? _restoreError;
    private string? _unlockError;

    // Step 2 and 3
    private string? _backupName;
    private BackupDocument? _backup;
    private BackupSecrets? _secrets;
    private RestorePreview? _preview;
    private MasterEmptiness? _fleetPreview;
    private string _previewedAt = "";
    private int _previewPage = 1;
    private int? _previewSize;
    private const string UnplacedValue = "__unplaced__";
    private readonly Dictionary<string, string?> _targets = new(StringComparer.Ordinal);
    private readonly HashSet<string> _selected = new(StringComparer.Ordinal);
    private bool _replaceExisting = true;
    private bool _importKeys = true;
    private bool _importUsers = true;
    private bool _importServices = true;
    private bool _startRunning = true;
    private bool _applyNodeSettings = true;
    private bool _importHistory = true;
    private bool _applyDestination = true;
    private bool _confirmOpen;
    private bool _fleetConfirmOpen;
    private bool _fleetOldMasterStopped;
    private IBackupDestinationManager? _destinations;

    // Step 4
    private int _progressPage = 1;
    private int? _progressSize;
    private bool _cancelOpen;

    private RestoreJobSnapshot? Job => Restores.Current;

    /// <summary>Fleet recovery's three steps replace the import's four (missed.md 7 item 3).</summary>
    private bool FleetFlow => _mode == RestoreMode.FleetRecovery && Fleet?.IsActive == true;

    protected override void OnInitialized()
    {
        Fleet = ServiceProvider.GetService<FleetRecovery>();
        _destinations = ServiceProvider.GetService<IBackupDestinationManager>();
        Restores.Changed += OnRestoreChanged;
        if (Fleet is { IsActive: true } fleet)
        {
            // Recovery mode opens on fleet recovery; configuration import stays available.
            _mode = RestoreMode.FleetRecovery;
            fleet.Changed += OnFleetChanged;
        }

        // A restore that runs, or one that ended and nobody cleared, is shown first (it survives a reload).
        _step = Restores.Current is not null && !FleetFlow ? 4 : 1;
        ReadList();
        var query = QueryHelpers.ParseQuery(Nav.ToAbsoluteUri(Nav.Uri).Query);
        if (query.TryGetValue("step", out var stepText) && int.TryParse(stepText.ToString(), out int step))
        {
            GoTo(step); // a step named in the address (the checks open each step by it)
        }

        if (query.TryGetValue("file", out var file) && file.ToString() is { Length: > 0 } name)
        {
            // A file's Restore… on Backups (ObjectLinks.RestoreFile): chosen only when it is one of the listed files.
            if (ListedFiles.Any(f => f.Name == name))
            {
                ChooseListed(name);
            }
            else
            {
                _fileOutcome = Outcome.Fail($"{name} is not a backup file in the backup folder. Choose one from the list.");
            }
        }
    }

    protected override async Task OnInitializedAsync()
    {
        _caller = await AdminCallers.ResolveAsync(ServiceProvider, AuthenticationState);
        HostNode = await BackupPages.HostNodeAsync(ServiceProvider);
    }

    private void OnRestoreChanged(RestoreJobSnapshot snapshot) => _ = InvokeAsync(StateHasChanged);

    private void OnFleetChanged(FleetRecoveryStatus status) => _ = InvokeAsync(StateHasChanged);

    private static string Pressed(bool on) => on ? "true" : "false";

    private static RenderFragment Text(string text) => builder => builder.AddContent(0, text);

    private void GoTo(int step) => _step = Math.Clamp(step, 1, FleetFlow ? 3 : 4);

    private void SetMode(RestoreMode mode)
    {
        if (mode == RestoreMode.FleetRecovery && Fleet?.IsActive != true)
        {
            return;
        }

        if (_mode != mode)
        {
            // What a preview showed belongs to the other kind of restore: the file and passphrase stay.
            _mode = mode;
            _preview = null;
            _fleetPreview = null;
        }
    }

    // --- Step 1: the file (changes.md 7.12, 7.17) ---

    private void ReadList()
    {
        try
        {
            ListedFiles = Scheduler.GetStatus().Files;
            _listError = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ListedFiles = [];
            _listError = $"The backup folder could not be read. {FailureText.Of(ex)}";
        }
    }

    private void ChooseListed(string name)
    {
        _source = FileSource.Listed;
        _listed = name;
        _upload = null;
        _uploadName = null;
        _fileOutcome = Outcome.Ok($"{name} chosen. An uploaded file replaces it.");
    }

    /// <summary>The 16 MiB limit is checked before the file is read, and said in the card's head (changes.md 7.17).</summary>
    private async Task OnFileChosenAsync(InputFileChangeEventArgs e)
    {
        _restoreError = null;
        if (e.File.Size > BackupService.MaxFileBytes)
        {
            _fileOutcome = Outcome.Fail($"{e.File.Name} is larger than {BackupService.MaxFileBytes / (1024 * 1024)} MiB; a MirbadLLM backup is much smaller. Nothing was read.");
            return;
        }

        try
        {
            await using var stream = e.File.OpenReadStream(BackupService.MaxFileBytes);
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer);
            _upload = buffer.ToArray();
            _uploadName = e.File.Name;
            _source = FileSource.Upload;
            _listed = null;
            _fileOutcome = Outcome.Ok($"{e.File.Name} uploaded. It is read when you press Preview restore.");
        }
        catch (IOException ex)
        {
            _fileOutcome = Outcome.Fail($"{e.File.Name} could not be read. {FailureText.Of(ex)}");
        }
    }

    private string? PreviewOff =>
        ServiceProvider.Lacks(UserRole.Admin) is { } lacks ? lacks
        : _previewing ? "Reading…"
        : _source == FileSource.None ? "Choose a file first."
        : null;

    private async Task<byte[]?> FileBytesAsync()
    {
        if (_source == FileSource.Upload)
        {
            return _upload;
        }

        if (ServiceProvider.GetService<BackupDirectory>() is not { } directory)
        {
            throw new BackupFormatException("This master has no backup folder to read the file from. Upload the file instead.");
        }

        // The same path as an upload: a validated name inside the backup folder, the same size limit, the same parser.
        return await directory.ReadAsync(_listed);
    }

    private Task UnlockAsync() => PreviewAsync(keepChoices: true, unlocking: true);

    /// <summary>
    /// Reads the file and compares it with this master. The passphrase is kept between previews (changes.md 7.13); with
    /// <paramref name="keepChoices"/> the ticks, targets and options of step 3 survive (an Unlock), and the keys become
    /// importable when the file is unlocked.
    /// </summary>
    private async Task PreviewAsync(bool keepChoices, bool unlocking = false)
    {
        RoleGate.Demand(UserRole.Admin); // the file holds the whole configuration and, with its passphrase, every secret
        _restoreError = null;
        _unlockError = null;
        _previewing = true;
        try
        {
            byte[] bytes = await FileBytesAsync() ?? throw new BackupFormatException("Choose a file from the list, or upload one.");
            string passphrase = _restorePassphrase;
            var backup = BackupService.Parse(bytes);
            BackupSecrets? secrets = null;
            if (backup.Secrets is not null && passphrase.Length > 0)
            {
                secrets = await Task.Run(() => BackupService.DecryptSecrets(backup, passphrase));
            }

            string name = _source == FileSource.Upload ? _uploadName ?? "the uploaded file" : _listed!;
            if (_mode == RestoreMode.FleetRecovery && Fleet is { IsActive: true } fleet)
            {
                FleetRecovery.ValidateBackup(backup, secrets);
                var emptiness = await fleet.CheckEmptinessAsync();
                _backup = backup;
                _secrets = secrets;
                _backupName = name;
                _fleetPreview = emptiness;
                _previewedAt = UiFormat.ShortDate(DateTimeOffset.UtcNow);
                _step = 2;
                return;
            }

            var preview = await Planner.PreviewAsync(backup, secrets, await PickedTokenAsync());
            bool hadKeys = _secrets is not null;
            bool sameFile = keepChoices && _preview is not null && _backupName == name;
            _backup = backup;
            _secrets = secrets;
            _backupName = name;
            var selectable = preview.Models.Where(m => m.Problem is null).Select(m => m.Model.Id).ToHashSet(StringComparer.Ordinal);
            if (sameFile)
            {
                _selected.IntersectWith(selectable);
                foreach (string gone in _targets.Keys.Where(id => !selectable.Contains(id)).ToList())
                {
                    _targets.Remove(gone);
                }

                if (!hadKeys)
                {
                    _importKeys = preview.ApiKeysNew > 0 || (secrets?.Tokens?.Count ?? 0) > 0;
                }
            }
            else
            {
                _targets.Clear();
                _selected.Clear();
                _selected.UnionWith(selectable);
                _replaceExisting = true; // "Replace with the backup's" is the default (missed.md 7 item 14)
                _importKeys = preview.ApiKeysNew > 0 || (secrets?.Tokens?.Count ?? 0) > 0;
                _importUsers = true;
                _importServices = backup.HostServices is not null || backup.HostUnits is { Count: > 0 };
                _startRunning = true;
                _applyNodeSettings = true;
                _importHistory = true;
                _applyDestination = true;
                _previewPage = 1;
            }

            _preview = preview;
            _previewedAt = UiFormat.ShortDate(DateTimeOffset.UtcNow);
            if (!unlocking)
            {
                _step = 2;
            }
        }
        catch (Exception ex) when (ex is BackupFormatException or BackupPassphraseException or FleetRecoveryException or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            // The product's own sentences ("Wrong passphrase, or the backup file was changed after it was written. Nothing
            // was imported.", "This is not a mirbadllm backup: it has no schemaVersion.", …); an I/O fault in plain words.
            string message = ex is IOException or UnauthorizedAccessException ? $"The file could not be read. {FailureText.Of(ex)}" : FailureText.Show(ex.Message)!;
            if (unlocking)
            {
                _unlockError = message;
            }
            else
            {
                _restoreError = message;
            }
        }
        finally
        {
            _previewing = false;
        }
    }

    /// <summary>The picked saved token's value, read on the server only when a preview or restore needs it; null for none.</summary>
    private async Task<string?> PickedTokenAsync()
    {
        if (string.IsNullOrEmpty(_hfTokenId))
        {
            return null;
        }

        string? value = ServiceProvider.GetService<ITokenStore>() is { } store ? await store.GetValueAsync(_hfTokenId) : null;
        return value ?? throw new InvalidOperationException("The picked Hugging Face token was deleted. Pick another one, or none.");
    }

    // --- Step 3: what to restore (changes.md 7.14, 7.15) ---

    private bool AllSelected => _preview is not null && _preview.Models.Where(m => m.Problem is null).All(m => _selected.Contains(m.Model.Id));

    private int SelectedExisting => _preview?.Models.Count(m => m.Change != RestoreModelChange.New && _selected.Contains(m.Model.Id)) ?? 0;

    /// <summary>New and changed models first (the design's order), then the identical ones, each group in the file's order.</summary>
    private IReadOnlyList<RestoreModelPreview> OrderedModels =>
        _preview is null ? [] : [.. _preview.Models.OrderBy(m => m.Change == RestoreModelChange.Identical ? 1 : 0)];

    private void Toggle(string id, bool on)
    {
        if (on)
        {
            _selected.Add(id);
        }
        else
        {
            _selected.Remove(id);
        }
    }

    private void ToggleAll(ChangeEventArgs e)
    {
        _selected.Clear();
        if (e.Value is true && _preview is not null)
        {
            _selected.UnionWith(_preview.Models.Where(m => m.Problem is null).Select(m => m.Model.Id));
        }
    }

    private string TargetValue(RestoreModelPreview m) =>
        _targets.TryGetValue(m.Model.Id, out var chosen)
            ? chosen ?? UnplacedValue
            : m.Placement?.DefaultTargetNodeId ?? UnplacedValue;

    private RestoreNodeChoice? TargetChoice(RestoreModelPreview m) =>
        TargetValue(m) is var id && id != UnplacedValue ? _preview?.TargetNodes.FirstOrDefault(n => n.Id == id) : null;

    // The uid-matched node keeps the backup's GPUs (RestorePlacements.Resolve).
    private static bool KeepsBackupGpus(RestoreModelPreview m, RestoreNodeChoice target) =>
        m.Placement is { Match: RestorePlacementMatch.SameUid } p && p.DefaultTargetNodeId == target.Id;

    private void SetTarget(string modelId, string? value) =>
        _targets[modelId] = string.IsNullOrEmpty(value) || value == UnplacedValue ? null : value;

    private void SetGroupTarget(string backupNodeId, string? value)
    {
        if (string.IsNullOrEmpty(value) || _preview is null)
        {
            return;
        }

        foreach (var m in _preview.Models.Where(m => m.Placement is { NeedsTarget: true } p && p.BackupNodeId == backupNodeId))
        {
            SetTarget(m.Model.Id, value);
        }
    }

    private void OpenConfirm() => _confirmOpen = true;

    /// <summary>
    /// The confirmed restore. A refusal (sign in, too many attempts, the Admin role) stays in the open dialog with the
    /// product's words (missed.md 7 item 13); a start goes to step 4. Nothing is cleared: going back shows what was chosen.
    /// </summary>
    private async Task<Outcome?> StartRestoreAsync()
    {
        if (_backup is null)
        {
            return Outcome.Fail("No file is read. Close this and preview a file in step 1.");
        }

        if (NeedsServicesAuthorization)
        {
            var reauth = ServiceProvider.GetService<IAdminReauthenticator>();
            var outcome = reauth?.Verify(_caller?.User) ?? AdminReauthOutcome.RoleRequired;
            string? refusal = outcome switch
            {
                AdminReauthOutcome.Verified => null,
                AdminReauthOutcome.LoginRequired => "Sign in to the portal. Nothing was restored.",
                AdminReauthOutcome.RateLimited => "Too many attempts. Wait a minute and try again.",
                _ => "Restoring the managed services list or the backup destination needs the Admin role.",
            };
            if (refusal is not null)
            {
                return Outcome.Fail(refusal);
            }
        }

        string? token;
        string? tokenName;
        try
        {
            token = await PickedTokenAsync();
            tokenName = token is not null && ServiceProvider.GetService<ITokenStore>() is { } tokens ? await tokens.NameOfAsync(_hfTokenId) : null;
        }
        catch (InvalidOperationException ex)
        {
            return Outcome.Fail(ex.Message);
        }

        try
        {
            Restores.Start(new RestoreRequest(
                _backup,
                _importKeys ? _secrets : null,
                _selected.ToList(),
                _replaceExisting,
                _importKeys && _secrets is not null,
                _importServices && (_backup.HostServices is not null || BackupUnitCount > 0),
                token,
                [.. _targets.Where(t => _selected.Contains(t.Key)).Select(t => new RestoreTarget(t.Key, t.Value))],
                StartRunning: _startRunning,
                ApplyNodeSettings: _applyNodeSettings,
                ImportHistory: _importHistory,
                ApplyDestination: _applyDestination ? DestinationToApply : null,
                ClientKey: _caller?.ClientKey ?? AdminCallers.UnknownClient) { User = _caller?.User, HuggingFaceTokenName = tokenName, Users = _importUsers ? _secrets?.Users : null });
        }
        catch (InvalidOperationException ex)
        {
            return Outcome.Fail($"{ex.Message} Nothing was restored.");
        }

        _progressPage = 1;
        _step = 4;
        ServiceProvider.GetService<Toasts>()?.Ok("Restore started. Step 4 shows its progress.");
        return null;
    }

    // --- Step 4 (changes.md 7.15, 7.18) ---

    /// <summary>Cancel restore asks first (XC-03); the job's rows then say what stopped.</summary>
    private async Task<Outcome?> CancelRestoreAsync()
    {
        if (Job is not { IsRunning: true })
        {
            return Outcome.Fail("The restore has already ended. Close this to see its result.");
        }

        await Restores.CancelAsync();
        ServiceProvider.GetService<Toasts>()?.Warn("Restore cancelled. What it wrote before the cancel stays; step 4 lists it.");
        return null;
    }

    /// <summary>"Restore another file": forgets the finished job and everything chosen, and opens step 1.</summary>
    private void NewRestore()
    {
        Restores.Clear();
        _source = FileSource.None;
        _listed = null;
        _upload = null;
        _uploadName = null;
        _fileOutcome = null;
        _restorePassphrase = "";
        _backup = null;
        _backupName = null;
        _secrets = null;
        _preview = null;
        _fleetPreview = null;
        _targets.Clear();
        _selected.Clear();
        _restoreError = null;
        _unlockError = null;
        ReadList();
        _step = 1;
    }

    // --- Fleet recovery (changes.md 7.16) ---

    private void OpenFleetConfirm()
    {
        _fleetOldMasterStopped = false;
        _fleetConfirmOpen = true;
    }

    private async Task<Outcome?> InstallFleetAsync()
    {
        if (_backup is null || Fleet is not { } fleet)
        {
            return Outcome.Fail("No file is read. Close this and preview a file in step 1.");
        }

        if (!_fleetOldMasterStopped)
        {
            // The takeover after the restart is the operator's confirmed action (design §4.2, §9.4 step 4; D105).
            return Outcome.Fail("Confirm that the previous master is stopped. Nothing was installed.");
        }

        var reauth = ServiceProvider.GetService<IAdminReauthenticator>();
        var outcome = reauth?.Verify(_caller?.User) ?? AdminReauthOutcome.RoleRequired;
        string? refusal = outcome switch
        {
            AdminReauthOutcome.Verified => null,
            AdminReauthOutcome.LoginRequired => "Sign in to the portal. Nothing was installed.",
            AdminReauthOutcome.RateLimited => "Too many attempts. Wait a minute and try again.",
            _ => "Fleet recovery needs the Admin role.",
        };
        if (refusal is not null)
        {
            return Outcome.Fail(refusal);
        }

        try
        {
            await fleet.InstallAsync(_backup, _secrets);
        }
        catch (FleetRecoveryException ex)
        {
            return Outcome.Fail(FailureText.Show(ex.Message)!);
        }

        _fleetPreview = null;
        _backup = null;
        _secrets = null;
        return null;
    }

    public ValueTask DisposeAsync()
    {
        Restores.Changed -= OnRestoreChanged;
        if (Fleet is { } fleet)
        {
            fleet.Changed -= OnFleetChanged;
        }

        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }
}
