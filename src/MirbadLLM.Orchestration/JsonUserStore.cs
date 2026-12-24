using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;

namespace MirbadLLM.Orchestration;

/// <summary>
/// The console users: <c>{DataPath}/users.json</c>, written atomically (temp file + move) by one writer at a time and read
/// from memory, because every request and every click asks for the user's role.
/// <para>A file that cannot be read is never overwritten (<see cref="LoadError"/>): the store then has no users and refuses
/// changes, so a damaged file cannot turn into "no users yet" and open the first-Admin page.</para>
/// </summary>
public sealed partial class JsonUserStore : IDisposable
{
    public const string FileName = "users.json";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.General)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _filePath;
    private readonly ILogger<JsonUserStore> _logger;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private volatile ConsoleUser[] _users = [];

    public JsonUserStore(IOptions<MirbadLLMOptions> options, ILogger<JsonUserStore> logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        _filePath = Path.Combine(options.Value.DataPath, FileName);
        _logger = logger;
        Load();
    }

    /// <summary>Why <c>users.json</c> could not be read, or null.</summary>
    public string? LoadError { get; private set; }

    /// <summary>True on a master where nobody was ever added.</summary>
    public bool IsEmpty => LoadError is null && _users.Length == 0;

    /// <summary>Raised after a change was saved. Not on any page's thread.</summary>
    public event Action? Changed;

    public void Dispose() => _lock.Dispose();

    public IReadOnlyList<ConsoleUser> List() => _users;

    public ConsoleUser? Get(string? id) => id is null ? null : _users.FirstOrDefault(u => u.Id == id);

    /// <summary>By user name or email, in any case.</summary>
    public ConsoleUser? Find(string? nameOrEmail) => Find(_users, nameOrEmail);

    /// <summary>
    /// Changes the users under the lock. <paramref name="change"/> gets a copy of the list, edits it and returns the
    /// answer; what it throws leaves everything as it was.
    /// </summary>
    /// <exception cref="InvalidOperationException">The file could not be read, so it is not written either.</exception>
    public async Task<T> ChangeAsync<T>(Func<List<ConsoleUser>, T> change, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(change);
        T answer;
        await _lock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (LoadError is not null)
            {
                throw new InvalidOperationException($"{FileName} cannot be read, so no user can be changed. Repair or remove the file on the master and restart MirbadLLM.");
            }

            List<ConsoleUser> next = [.. _users];
            answer = change(next);
            await FlushAsync(next, ct).ConfigureAwait(false);
            _users = [.. next];
        }
        finally
        {
            _lock.Release();
        }

        Changed?.Invoke();
        return answer;
    }

    /// <summary>
    /// Adds the users of a backup that are not here yet, by id, name and email. Their open links are dropped, their stamp is
    /// new (a session of the old master does not work here) and, on a master that has a first Admin, none becomes a second one.
    /// </summary>
    public Task<int> ImportAsync(IReadOnlyList<ConsoleUser> users, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(users);
        return ChangeAsync(
            list =>
            {
                int added = 0;
                foreach (var user in users)
                {
                    if (string.IsNullOrWhiteSpace(user.Id) || string.IsNullOrWhiteSpace(user.Name) || !Enum.IsDefined(user.Role) ||
                        list.Exists(u => u.Id == user.Id) || Find(list, user.Name) is not null || (user.Email is not null && Find(list, user.Email) is not null))
                    {
                        continue;
                    }

                    list.Add(user with { Link = null, Stamp = Guid.NewGuid().ToString("N"), First = user.First && !list.Exists(u => u.First) });
                    added++;
                }

                return added;
            },
            ct);
    }

    private static ConsoleUser? Find(IEnumerable<ConsoleUser> users, string? nameOrEmail)
    {
        string wanted = nameOrEmail?.Trim() ?? "";
        return wanted.Length == 0
            ? null
            : users.FirstOrDefault(u => string.Equals(u.Name, wanted, StringComparison.OrdinalIgnoreCase) || string.Equals(u.Email, wanted, StringComparison.OrdinalIgnoreCase));
    }

    private void Load()
    {
        try
        {
            if (!File.Exists(_filePath))
            {
                return;
            }

            var stored = JsonSerializer.Deserialize<StoredFile>(File.ReadAllText(_filePath), JsonOptions);
            // An empty list is never written, so it is damage and not "no users yet".
            _users = stored?.Users is { Count: > 0 } users ? [.. users] : throw new JsonException("It holds no users.");
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            LoadError = ex.Message;
            LogUnreadable(_logger, _filePath, ex.Message);
        }
    }

    private async Task FlushAsync(List<ConsoleUser> users, CancellationToken ct)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        string temp = _filePath + ".tmp";
        // Only the owner reads the hashes, from the first byte. A file left by a crash would keep its own mode.
        File.Delete(temp);
        var create = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows())
        {
            create.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        await using (var stream = new FileStream(temp, create))
        {
            await JsonSerializer.SerializeAsync(stream, new StoredFile { Users = users }, JsonOptions, ct).ConfigureAwait(false);
            stream.Flush(flushToDisk: true);
        }

        // On Windows a reader or scanner briefly holding the target makes the replace fail; retry (as JsonApiKeyStore does).
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(temp, _filePath, overwrite: true);
                DirectorySync.TryFlushParent(_filePath);
                return;
            }
            catch (Exception ex) when (attempt < 5 && ex is IOException or UnauthorizedAccessException)
            {
                await Task.Delay(20 * attempt, ct).ConfigureAwait(false);
            }
        }
    }

    private sealed class StoredFile
    {
        public int Version { get; set; } = 1;

        public List<ConsoleUser> Users { get; set; } = [];
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The console users ({Path}) cannot be read: {Cause}. The file is left as it is. Only the admin password signs in until the file is repaired and MirbadLLM is restarted. Before you remove the file, set MirbadLLM__AdminPassword: on a master with no users and no admin password, the next visitor becomes the Admin.")]
    private static partial void LogUnreadable(ILogger logger, string path, string cause);
}
