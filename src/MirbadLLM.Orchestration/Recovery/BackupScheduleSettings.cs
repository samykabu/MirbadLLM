using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;

namespace MirbadLLM.Orchestration.Recovery;

/// <summary>What the Backups page saves for the schedule (redesign changes.md 7.2).</summary>
/// <param name="DailyAt">Daily run time, <c>HH:mm</c>, controller time.</param>
/// <param name="Keep">How many scheduled files to keep.</param>
/// <param name="HostName">The name in file names; empty = the machine name.</param>
/// <param name="IncludeCa">Put the CA in the encrypted part (only with a passphrase).</param>
/// <param name="NewPassphrase">A new scheduled passphrase; null or empty keeps the current one.</param>
/// <param name="RemovePassphrase">Scheduled files carry no secrets from now on (wins over <paramref name="NewPassphrase"/>).</param>
public sealed record BackupScheduleChange(string DailyAt, int Keep, string? HostName, bool IncludeCa, string? NewPassphrase = null, bool RemovePassphrase = false)
{
    /// <summary>Never prints the passphrase (records print every member otherwise).</summary>
    public override string ToString() =>
        $"BackupScheduleChange {{ DailyAt = {DailyAt}, Keep = {Keep}, HostName = {HostName}, IncludeCa = {IncludeCa}, " +
        $"NewPassphrase = {(string.IsNullOrEmpty(NewPassphrase) ? "none" : "***")}, RemovePassphrase = {RemovePassphrase} }}";
}

/// <summary>
/// The schedule of scheduled backups as the Backups page edits it (changes.md 7.2): configuration
/// (<c>MirbadLLM:Backup</c>) is the default, and what an admin saves on the page is kept in
/// <c>{DataPath}/backup-schedule.json</c>, as the other settings edited in the portal are kept in the data folder
/// (<c>agent-updates.json</c>, <c>backup-destination.json</c>). The scheduled passphrase is encrypted with ASP.NET Data
/// Protection, as the backup share's password is. <see cref="Value"/> is configuration with the saved values on top, so
/// <see cref="BackupService"/> and <see cref="BackupScheduler"/> read it like the options they had. A master that never
/// saved (no file, or a file it cannot read) runs on configuration alone.
/// </summary>
public sealed partial class BackupScheduleSettings : IOptions<BackupOptions>
{
    public const string FileName = "backup-schedule.json";

    /// <summary>Data Protection purpose of the scheduled passphrase.</summary>
    public const string ProtectionPurpose = "MirbadLLM.BackupSchedule.Passphrase.v1";

    /// <summary>Most files a schedule may keep.</summary>
    public const int MaxKeep = 365;

    /// <summary>Shortest scheduled passphrase, as for a downloaded copy.</summary>
    public const int MinPassphraseLength = 8;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private readonly IOptions<BackupOptions> _configured;
    private readonly string? _path;
    private readonly IDataProtector? _protector;
    private readonly Lock _gate = new();
    private BackupOptions? _effective;

    /// <param name="configured">The options bound from configuration (the defaults).</param>
    /// <param name="dataPath">The master's data folder; null = nothing can be saved (configuration only).</param>
    /// <param name="protection">Encrypts the passphrase; null = nothing can be saved.</param>
    public BackupScheduleSettings(IOptions<BackupOptions> configured, string? dataPath, IDataProtectionProvider? protection)
    {
        ArgumentNullException.ThrowIfNull(configured);
        _configured = configured;
        _path = string.IsNullOrEmpty(dataPath) ? null : Path.Combine(dataPath, FileName);
        _protector = protection?.CreateProtector(ProtectionPurpose);
    }

    /// <summary>Raised after a save.</summary>
    public event Action? Changed;

    /// <summary>False without a data folder or Data Protection: the page then says the schedule comes from configuration only.</summary>
    public bool CanSave => _path is not null && _protector is not null;

    /// <summary>True when a saved schedule is in force.</summary>
    public bool Saved
    {
        get
        {
            lock (_gate)
            {
                return Load() is not null;
            }
        }
    }

    /// <summary>Configuration with the saved values on top.</summary>
    public BackupOptions Value
    {
        get
        {
            lock (_gate)
            {
                return _effective ??= Merge(_configured.Value, Load());
            }
        }
    }

    /// <summary>Checks and keeps <paramref name="change"/>; it applies from the next run.</summary>
    /// <exception cref="ArgumentException">A value is not valid; the message is the sentence for the page.</exception>
    /// <exception cref="InvalidOperationException">This master cannot keep the schedule (<see cref="CanSave"/> is false).</exception>
    /// <exception cref="IOException">The file could not be written.</exception>
    public void Save(BackupScheduleChange change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (Problem(change) is { } problem)
        {
            throw new ArgumentException(problem, nameof(change));
        }

        if (!CanSave)
        {
            throw new InvalidOperationException("This master has no data folder to keep the schedule in, so it comes from configuration (MirbadLLM:Backup).");
        }

        lock (_gate)
        {
            var before = Load();
            string? protectedPassphrase = change.RemovePassphrase ? null
                : !string.IsNullOrEmpty(change.NewPassphrase) ? _protector!.Protect(change.NewPassphrase)
                : before?.ProtectedPassphrase;
            bool removed = change.RemovePassphrase || (before?.PassphraseRemoved == true && string.IsNullOrEmpty(change.NewPassphrase));
            var stored = new Stored(change.DailyAt.Trim(), change.Keep, change.HostName?.Trim() ?? "", change.IncludeCa, protectedPassphrase, removed);
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            string temp = _path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(stored, Json));
            File.Move(temp, _path!, overwrite: true);
            _effective = null;
        }

        Changed?.Invoke();
    }

    /// <summary>The first problem of <paramref name="change"/> as a sentence for the page, or null.</summary>
    public static string? Problem(BackupScheduleChange change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (new BackupOptions { DailyAt = change.DailyAt }.ParsedDailyAt is null)
        {
            return "Daily at must be a time written HH:mm, for example 03:00.";
        }

        if (change.Keep is < 1 or > MaxKeep)
        {
            return $"Keep newest must be a whole number from 1 to {MaxKeep}.";
        }

        if (!string.IsNullOrWhiteSpace(change.HostName) && !HostNamePattern().IsMatch(change.HostName.Trim()))
        {
            return "Name in files may hold letters, digits, dots and hyphens, starts with a letter or digit, and has at most 64 characters.";
        }

        if (!change.RemovePassphrase && !string.IsNullOrEmpty(change.NewPassphrase) && change.NewPassphrase.Length < MinPassphraseLength)
        {
            return $"The scheduled passphrase needs at least {MinPassphraseLength} characters (12 or more is better).";
        }

        return null;
    }

    private Stored? Load()
    {
        if (_path is null || _protector is null)
        {
            return null;
        }

        try
        {
            return File.Exists(_path) ? JsonSerializer.Deserialize<Stored>(File.ReadAllText(_path), Json) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null; // a damaged file: configuration applies until the schedule is saved again
        }
    }

    private BackupOptions Merge(BackupOptions configured, Stored? saved)
    {
        if (saved is null)
        {
            return configured;
        }

        string? passphrase = configured.Passphrase;
        if (saved.PassphraseRemoved)
        {
            passphrase = null;
        }
        else if (saved.ProtectedPassphrase is { } sealedText)
        {
            try
            {
                passphrase = _protector!.Unprotect(sealedText);
            }
            catch (CryptographicException)
            {
                // The Data Protection keys changed: configuration's passphrase (or none) until it is saved again.
            }
        }

        return new BackupOptions
        {
            Directory = configured.Directory,
            DailyAt = saved.DailyAt,
            Keep = saved.Keep,
            HostName = string.IsNullOrEmpty(saved.HostName) ? null : saved.HostName,
            IncludeCa = saved.IncludeCa,
            Passphrase = passphrase,
        };
    }

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9.-]{0,63}$")]
    private static partial Regex HostNamePattern();

    private sealed record Stored(string DailyAt, int Keep, string HostName, bool IncludeCa, string? ProtectedPassphrase, bool PassphraseRemoved);
}
