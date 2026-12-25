using System.Text.Json;
using System.Text.Json.Serialization;
using MirbadLLM.Core;

namespace MirbadLLM.Orchestration;

/// <summary>
/// The stable names (<see cref="StableName"/>): <c>{DataPath}/stable-names.json</c>, the one reader and writer of that
/// file. The router asks per request, so the names are kept in memory and read again when the file's time changes: a
/// save, a restore or an edit by hand applies to the next request and nothing restarts.
/// </summary>
public sealed class StableNameStore(string? path) : IStableNames
{
    public const string FileName = "stable-names.json";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private readonly Lock _gate = new();
    private IReadOnlyList<StableName> _names = [];
    private DateTime _readAt; // the file's time when _names was read (a missing file has one too: year 1601)

    /// <summary>False when this master has no data folder, so <see cref="Write"/> cannot keep the names.</summary>
    public bool CanPersist => path is not null;

    public IReadOnlyList<StableName> List()
    {
        if (path is null)
        {
            return [];
        }

        lock (_gate)
        {
            try
            {
                DateTime written = File.GetLastWriteTimeUtc(path);
                if (written != _readAt)
                {
                    _readAt = written; // a file that cannot be read is tried once per change, not once per request
                    var names = File.Exists(path) ? JsonSerializer.Deserialize<Document>(File.ReadAllText(path), Json)?.Names : null;
                    _names = [.. (names ?? []).Where(n => !string.IsNullOrWhiteSpace(n?.Name)).Select(n => n with { Models = n.Models ?? [] })];
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                // Keep the names read last: a broken or half-written file must not take routing away.
            }

            return _names;
        }
    }

    /// <summary>Replaces the file as given, unchecked: <see cref="StableNameSettings"/> checks what an admin saves.</summary>
    /// <exception cref="InvalidOperationException">No data folder (<see cref="CanPersist"/> is false).</exception>
    public void Write(IReadOnlyList<StableName> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        if (path is null)
        {
            throw new InvalidOperationException("This master has no data folder to keep stable names in.");
        }

        lock (_gate)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            string part = path + ".tmp";
            File.WriteAllText(part, JsonSerializer.Serialize(new Document(names), Json));
            File.Move(part, path, overwrite: true);
            _names = [.. names];
            _readAt = File.GetLastWriteTimeUtc(path);
        }
    }

    private sealed record Document(IReadOnlyList<StableName>? Names);
}

/// <summary>
/// Saving and deleting stable names for the console, the admin API and MCP: checked against the other names and the
/// models (<see cref="StableNameRules"/>), written by <see cref="StableNameStore"/>, and audited
/// (<see cref="AuditActions.StableNames"/>, refusals included).
/// </summary>
public sealed class StableNameSettings(StableNameStore store, IModelRegistry registry, IAuditLog? audit = null, TimeProvider? time = null) : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public void Dispose() => _gate.Dispose();

    public IReadOnlyList<StableName> List() => store.List();

    /// <summary>Adds <paramref name="name"/>, or replaces the stable name called the same.</summary>
    /// <param name="mustBeNew">Refuse when the name exists (the console's "add"), so it is never overwritten by accident.</param>
    /// <param name="actor">Who, for the audit log (an <see cref="AuditActors"/> value).</param>
    /// <exception cref="ArgumentException">Refused; the message says why.</exception>
    public async Task<StableName> SaveAsync(StableName name, bool mustBeNew, string actor, CancellationToken ct = default)
    {
        RoleGate.Demand(UserRole.Operator);
        ArgumentNullException.ThrowIfNull(name);
        name = name with { Name = name.Name?.Trim() ?? "", Models = name.Models ?? [] };
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var names = store.List();
            var models = await registry.ListAsync(ct).ConfigureAwait(false);
            var others = mustBeNew ? names : [.. names.Where(n => !string.Equals(n.Name, name.Name, StringComparison.OrdinalIgnoreCase))];
            if (StableNameRules.Refusal(name, others, models) is { } refusal)
            {
                await AuditAsync(actor, name.Name, AuditResults.Refused, refusal).ConfigureAwait(false);
                throw new ArgumentException(refusal);
            }

            store.Write([.. others, name]);
            string served = string.Join(", ", name.Models.Select(id => models.First(m => m.Id == id).ServedName));
            await AuditAsync(actor, name.Name, AuditResults.Succeeded, $"saved: {name.Mode.ToString().ToLowerInvariant()} over {served}").ConfigureAwait(false);
            return name;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>False when there is no such name.</summary>
    public async Task<bool> DeleteAsync(string name, string actor, CancellationToken ct = default)
    {
        RoleGate.Demand(UserRole.Operator);
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var names = store.List();
            if (StableNameRules.Find(names, name) is not { } found)
            {
                return false;
            }

            store.Write([.. names.Where(n => n != found)]);
            await AuditAsync(actor, found.Name, AuditResults.Succeeded, "deleted").ConfigureAwait(false);
            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

    private Task AuditAsync(string actor, string name, string result, string detail) =>
        audit?.WriteAsync(new AuditRecord
        {
            Time = (time ?? TimeProvider.System).GetUtcNow(), Actor = actor, Action = AuditActions.StableNames, Target = name, Result = result, Detail = detail,
        }, CancellationToken.None) ?? Task.CompletedTask;
}

/// <summary>
/// The other half of the name rule, run by the model registry on every save: a model's served name may not be an
/// existing stable name. A model that already had the name (a file edited by hand) can still be saved, to rename it.
/// </summary>
public sealed class StableNameClashValidator(IStableNames names) : IModelDefinitionValidator
{
    public Task<ModelDefinition?> ValidateAsync(ModelDefinitionChange change, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Proposed is { } model &&
            !string.Equals(change.Stored?.ServedName, model.ServedName, StringComparison.OrdinalIgnoreCase) &&
            StableNameRules.Find(names.List(), model.ServedName) is { } stable)
        {
            throw new ArgumentException(
                $"ServedName '{model.ServedName}' is the stable name '{stable.Name}'. Pick another served name, or delete that stable name on Models.");
        }

        return Task.FromResult(change.Proposed);
    }
}
