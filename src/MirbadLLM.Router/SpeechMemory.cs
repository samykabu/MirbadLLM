using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;

namespace MirbadLLM.Router;

/// <summary>One fixed speech checkpoint. An unread worker is distinct from a stopped checkpoint.</summary>
public sealed record SpeechCheckpoint(ModelDefinition Definition, string ApiName, string? Voice,
    bool Online, SpeechResident? Resident, bool Busy)
{
    public SpeechPolicy Policy { get; init; } = new();
    public string? PolicyError { get; init; }
    public ModelState? State => !Online ? null : Resident is null ? ModelState.Stopped : ModelState.Ready;
}

/// <summary>Private worker inventory and controls. Only idle residents go to the eviction scheduler.</summary>
public sealed class SpeechMemory(IOptions<RouterOptions> settings, IHttpClientFactory factory,
    TimeProvider clock, IOptions<MirbadLLMOptions> host, IMaintenanceMode? maintenance = null, IAuditLog? audit = null)
    : ISpeechMemory, IDisposable
{
    private readonly SpeechPolicies _policies = new(host.Value.DataPath);
    private readonly SemaphoreSlim _gate = new(1, 1);
    public void Dispose() => _gate.Dispose();

    public int? DefaultIdleMinutes => settings.Value.SpeechIdleMinutes > 0 ? settings.Value.SpeechIdleMinutes : null;
    private int? IdleLimit(SpeechPolicy policy) => policy.KeepLoaded ? null : policy.IdleMinutes ?? DefaultIdleMinutes;

    private sealed record Entry(string Key, Guid Epoch, double Gib, bool Busy, double Age);

    private static IReadOnlyList<SpeechModel> Catalog => SpeechModel.Catalog;

    private async Task<Entry[]?> ReadAsync(Uri endpoint, CancellationToken ct)
    {
        using var client = factory.CreateClient("speech");
        client.Timeout = TimeSpan.FromSeconds(3);
        try
        {
            var entries = await client.GetFromJsonAsync<Entry[]>(new Uri(endpoint, "/scheduler/state"), ct).ConfigureAwait(false);
            return entries is not null && entries.All(e => e is { Gib: > 0 and < 16, Age: >= 0 and < 315360000 }
                && e.Epoch != Guid.Empty && Catalog.Any(c => c.Key == e.Key))
                && entries.DistinctBy(e => e.Key).Count() == entries.Length ? entries : null;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is HttpRequestException or JsonException or OperationCanceledException)
        {
            return null;
        }
    }

    public async Task<IReadOnlyList<SpeechCheckpoint>> InventoryAsync(CancellationToken ct)
    {
        var options = settings.Value;
        if (options.SpeechEndpoint is not { } endpoint || string.IsNullOrWhiteSpace(options.SpeechNodeId)) return [];
        var entries = await ReadAsync(endpoint, ct).ConfigureAwait(false);
        return Catalog.Select(c =>
        {
            var item = entries?.FirstOrDefault(e => e.Key == c.Key);
            var policy = _policies.Get(c.Key);
            var model = new ModelDefinition
            {
                Id = "speech-" + c.Key, ServedName = c.Name, ModelPath = c.Key,
                Tags = ["speech", c.Voice is null ? "asr" : "tts"],
                Placement = new ModelPlacement(options.SpeechNodeId),
                MemoryBudgetGiB = c.BudgetGiB, StopToMakeRoom = !policy.KeepLoaded, StartOnRequest = true,
                IdleStopMinutes = IdleLimit(policy),
            };
            var resident = item is null ? null : new SpeechResident(model with { MemoryBudgetGiB = item.Gib },
                clock.GetUtcNow().AddSeconds(-item.Age), item.Epoch);
            return new SpeechCheckpoint(model, c.Voice is null ? c.Key : "harf-arabic", c.Voice,
                entries is not null, resident, item?.Busy == true) { Policy = policy, PolicyError = _policies.Error };
        }).ToArray();
    }

    private async Task RestoreAsync(SpeechCheckpoint item, CancellationToken ct)
    {
        if (item.Resident is not null || !item.Online || !item.Policy.KeepLoaded) return;
        var options = settings.Value;
        if (maintenance?.Active.Any(w => w.IsGlobal || w.NodeId == options.SpeechNodeId) == true) return;
        await LoadAsync(options.SpeechEndpoint!, item.Definition.ModelPath, ct).ConfigureAwait(false);
    }

    public async Task<string?> SavePolicyAsync(SpeechCheckpoint item, SpeechPolicy policy, string actor, CancellationToken ct)
    {
        RoleGate.Demand(UserRole.Operator);
        string key = item.Definition.ModelPath;
        if (settings.Value.SpeechEndpoint is null || string.IsNullOrWhiteSpace(settings.Value.SpeechNodeId)
            || !Catalog.Any(c => c.Key == key)) return "This speech model is not configured.";
        string? error;
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            error = _policies.Save(key, item.Policy, policy);
            if (audit is not null)
                await audit.WriteAsync(new AuditRecord
                {
                    Time = clock.GetUtcNow(), Actor = actor, NodeId = settings.Value.SpeechNodeId, ModelId = "speech-" + key,
                    Action = AuditActions.ModelUpdate, Result = error is null ? AuditResults.Succeeded : AuditResults.Refused,
                    Detail = error ?? (policy.KeepLoaded ? "Keep loaded" : policy.IdleMinutes is { } minutes
                        ? $"Idle stop after {minutes} min" : "Use server idle timeout"),
                }, CancellationToken.None).ConfigureAwait(false);
            // The preference survives a rejected start. The periodic sweep will retry through admission.
            if (error is null && policy.KeepLoaded)
                await RestoreAsync(item with { Policy = policy }, ct).ConfigureAwait(false);
        }
        finally { _gate.Release(); }
        return error;
    }

    private static SpeechResident[] Evictable(IReadOnlyList<SpeechCheckpoint> inventory) =>
        inventory.Where(c => !c.Busy && !c.Policy.KeepLoaded && c.PolicyError is null && c.Resident is not null)
            .Select(c => c.Resident!).ToArray();

    public async Task<IReadOnlyList<SpeechResident>> ListAsync(CancellationToken ct) =>
        Evictable(await InventoryAsync(ct).ConfigureAwait(false));

    public async Task<IReadOnlyList<SpeechResident>> ReconcileAsync(CancellationToken ct)
    {
        var inventory = await InventoryAsync(ct).ConfigureAwait(false);
        foreach (var item in inventory.Where(c => c.Policy.KeepLoaded && c.Resident is null && c.Online))
        {
            await _gate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                if (_policies.Get(item.Definition.ModelPath).KeepLoaded)
                    await RestoreAsync(item, ct).ConfigureAwait(false);
            }
            finally { _gate.Release(); }
        }
        return Evictable(inventory);
    }

    public async Task<bool> UnloadAsync(SpeechResident resident, CancellationToken ct)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            // An idle sweep, memory-pressure decision or Stop dialog may predate a policy edit.
            var policy = _policies.Get(resident.Model.ModelPath);
            if (_policies.Error is not null || policy.KeepLoaded || IdleLimit(policy) != resident.Model.IdleStopMinutes)
                return false;
            return await ReleaseAsync(resident, ct).ConfigureAwait(false);
        }
        finally { _gate.Release(); }
    }

    private async Task<bool> ReleaseAsync(SpeechResident resident, CancellationToken ct)
    {
        if (settings.Value.SpeechEndpoint is not { } endpoint || !Catalog.Any(c => c.Key == resident.Model.ModelPath))
            return false;
        using var client = factory.CreateClient("speech");
        client.Timeout = TimeSpan.FromSeconds(10);
        var uri = new Uri(endpoint, $"/scheduler/unload/{resident.Model.ModelPath}/{resident.Epoch:D}");
        try
        {
            using var response = await client.PostAsync(uri, null, ct).ConfigureAwait(false);
            return response.StatusCode == HttpStatusCode.NoContent;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is HttpRequestException or OperationCanceledException)
        {
            return false;
        }
    }

    /// <summary>Use the displayed epoch for Stop so a later request always wins. Return a refusal for the dialog.</summary>
    public async Task<string?> ChangeAsync(SpeechCheckpoint checkpoint, bool start, string actor, CancellationToken ct)
    {
        RoleGate.Demand(UserRole.Operator);
        var options = settings.Value;
        string key = checkpoint.Definition.ModelPath;
        if (options.SpeechEndpoint is not { } endpoint || string.IsNullOrWhiteSpace(options.SpeechNodeId)
            || !Catalog.Any(c => c.Key == key)) return "This speech model is not configured.";
        string? error;
        if (maintenance?.Active.Any(w => w.IsGlobal || w.NodeId == options.SpeechNodeId) == true)
            error = "The speech node is in maintenance.";
        else if (!checkpoint.Online || checkpoint.Busy)
            error = "The speech model is busy or unavailable. Refresh the list.";
        else if (!start && _policies.Get(key).KeepLoaded)
            error = "Turn off Keep loaded before stopping this model.";
        else if (start)
            error = await LoadAsync(endpoint, key, ct).ConfigureAwait(false);
        else
            error = checkpoint.Resident is { } resident && resident.Model.ModelPath == key
                && await UnloadAsync(resident, ct).ConfigureAwait(false)
                ? null : "The model was used again or the worker is unavailable. Refresh before stopping it.";
        if (audit is not null)
            await audit.WriteAsync(new AuditRecord
            {
                Time = clock.GetUtcNow(), Actor = actor, NodeId = options.SpeechNodeId, ModelId = "speech-" + key,
                Action = start ? AuditActions.ModelStart : AuditActions.ModelStop,
                Result = error is null ? AuditResults.Succeeded : AuditResults.Refused, Detail = error,
            }, CancellationToken.None).ConfigureAwait(false);
        return error;
    }

    private async Task<string?> LoadAsync(Uri endpoint, string key, CancellationToken ct)
    {
        using var client = factory.CreateClient("speech");
        client.Timeout = TimeSpan.FromSeconds(60);
        try
        {
            using var response = await client.PostAsync(new Uri(endpoint, "/scheduler/load/" + key), null, ct).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NoContent) return null;
            if (response.StatusCode == HttpStatusCode.Conflict) return "Not enough free memory. Stop an idle model and try again.";
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is HttpRequestException or OperationCanceledException)
        {
            // No acknowledgement. The next inventory read will reconcile a late load.
        }
        return "Start was not confirmed. Check the speech worker and its admission agent.";
    }
}
