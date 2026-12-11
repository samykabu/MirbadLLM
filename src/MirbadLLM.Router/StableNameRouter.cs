using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;

namespace MirbadLLM.Router;

/// <summary>One model of a stable name's list, as the router sees it now.</summary>
/// <param name="ModelId">The id in the list.</param>
/// <param name="Endpoint">The model's endpoint; null when no model has that id (it was deleted).</param>
/// <param name="Eligible">It can take a request now: Ready, and no maintenance window pauses it.</param>
public sealed record StableNameTarget(string ModelId, ModelEndpoint? Endpoint, bool Eligible)
{
    /// <summary>The served name, or the id of a model that is gone.</summary>
    public string Label => Endpoint?.ServedName ?? ModelId;

    /// <summary>"Ready", "Stopped", "Failed"…; "Paused" under a maintenance window, "Deleted" when the model is gone.</summary>
    public string StateWord => Endpoint is null ? "Deleted" : Endpoint.State == ModelState.Ready && !Eligible ? "Paused" : Endpoint.State.ToString();
}

/// <summary>A stable name with its list resolved against the fleet's state at one moment.</summary>
/// <param name="StartsFirst">The first model of the list is not Ready and a request starts it (start on request).</param>
public sealed record StableNameView(StableName Name, IReadOnlyList<StableNameTarget> Targets, bool StartsFirst)
{
    /// <summary>The model that stands for the name where one is needed (listings, Ollama's show): the first that can answer now, else the first that exists.</summary>
    public StableNameTarget? Preview => Targets.FirstOrDefault(t => t.Eligible) ?? Targets.FirstOrDefault(t => t.Endpoint is not null);

    /// <summary>"qwen-a (Stopped), qwen-b (Failed)".</summary>
    public string ListText => string.Join(", ", Targets.Select(t => $"{t.Label} ({t.StateWord})"));

    /// <summary>The 503 a request gets when nothing in the list can answer and nothing is started.</summary>
    public string NothingReadyMessage => $"No model behind '{Name.Name}' is ready: {(Targets.Count == 0 ? "its list is empty" : ListText)}.";

    /// <summary>Which model answers right now and why, for the console: "qwen-a: first Ready".</summary>
    public string Describe()
    {
        var ready = Targets.Where(t => t.Eligible).ToArray();
        return ready.Length switch
        {
            0 when StartsFirst => $"Nothing Ready: a request starts {Targets[0].Label}",
            0 when Targets is [{ Endpoint.State: ModelState.Ready } paused, ..] => $"Nothing Ready: {paused.Label} is paused for maintenance",
            0 => "Nothing Ready: requests get 503",
            _ when Name.Mode == StableNameMode.Failover => $"{ready[0].Label}: first Ready",
            1 => $"{ready[0].Label}: the only one Ready",
            _ => $"balancing over {ready.Length} Ready: {string.Join(", ", ready.Select(t => t.Label))}",
        };
    }
}

/// <summary>
/// Resolves stable names (<see cref="StableName"/>) for the router: which of a name's models takes a request. The
/// names are read from <see cref="IStableNames"/> per request and the models' state from the resolver, so a change of
/// the list or of a model's state applies to the next request; a request already placed stays where it is.
/// <para>Kept in memory only, and lost at a restart: the round-robin position of each name and which model each
/// conversation was placed on.</para>
/// </summary>
public sealed class StableNameRouter(RouterStats stats, IStableNames? names = null) : IDisposable
{
    private const int KeptConversations = 10_000;
    private static readonly TimeSpan ConversationIdle = TimeSpan.FromHours(1);

    private readonly ConcurrentDictionary<string, int> _turns = new(StringComparer.OrdinalIgnoreCase);

    // (stable name, conversation key) -> model id. Bounded: the least recently used go first.
    private readonly MemoryCache _conversations = new(new MemoryCacheOptions { SizeLimit = KeptConversations });

    public void Dispose() => _conversations.Dispose();

    /// <summary>Every stable name with its current state, in saved order.</summary>
    public async Task<IReadOnlyList<StableNameView>> ListAsync(IServiceProvider services, IModelEndpointResolver resolver, CancellationToken ct = default)
    {
        var views = new List<StableNameView>();
        foreach (var name in names?.List() ?? [])
        {
            views.Add(await ViewAsync(services, resolver, name, ct).ConfigureAwait(false));
        }

        return views;
    }

    /// <summary>
    /// The stable name a requested model name means: the name itself, or "&lt;stable name&gt;-nothink"
    /// (<paramref name="NoThinking"/>). Null when it means none, or when a model is served under the requested name: a
    /// real model wins, as it does over a "-nothink" name.
    /// </summary>
    public async Task<(StableNameView View, bool NoThinking)?> MatchAsync(
        IServiceProvider services, IModelEndpointResolver resolver, string requested, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(requested);
        if (names?.List() is not { Count: > 0 } all)
        {
            return null;
        }

        var name = StableNameRules.Find(all, requested);
        bool noThinking = false;
        if (name is null && NoThinking.BaseName(requested) is { } baseName)
        {
            name = StableNameRules.Find(all, baseName);
            noThinking = name is not null;
        }

        if (name is null || await resolver.ResolveAsync(requested, ct).ConfigureAwait(false) is not null ||
            (noThinking && await resolver.ResolveAsync(name.Name, ct).ConfigureAwait(false) is not null))
        {
            return null;
        }

        return (await ViewAsync(services, resolver, name, ct).ConfigureAwait(false), noThinking);
    }

    private static async Task<StableNameView> ViewAsync(IServiceProvider services, IModelEndpointResolver resolver, StableName name, CancellationToken ct)
    {
        var endpoints = await resolver.ListAsync(ct).ConfigureAwait(false);
        var registry = services.GetService<IModelRegistry>();
        var paused = await RouterMaintenance.PausedModelsAsync(
            services.GetService<IMaintenanceMode>(), RouterMaintenance.NodeScoped(services), registry, ct).ConfigureAwait(false);
        var targets = name.Models
            .Select(id => endpoints.FirstOrDefault(e => e.ModelId == id) is { } endpoint
                ? new StableNameTarget(id, endpoint, endpoint.State == ModelState.Ready && paused?.Invoke(id) != true)
                : new StableNameTarget(id, null, false))
            .ToArray();

        // The rule of ProxyHandler.StartsOnRequestAsync: the global switch, or the model's own setting.
        bool startsFirst = targets is [{ Endpoint.State: not ModelState.Ready } first, ..] &&
            (services.GetService<IOptions<MirbadLLMOptions>>()?.Value.AutoStartOnRequest == true ||
             (registry is not null && (await registry.GetAsync(first.ModelId, ct).ConfigureAwait(false))?.StartOnRequest == true));
        return new StableNameView(name, targets, startsFirst);
    }

    /// <summary>
    /// The model a request goes to. Failover: the first that can answer. Balance: the one this conversation was placed
    /// on while it can answer, else the least busy or the next in turn. When none can answer: the first model of the
    /// list if a request starts it (or a maintenance window pauses it, which the normal path answers), else null.
    /// </summary>
    /// <param name="conversation"><see cref="ConversationKey"/> of the request; null places the request on its own.</param>
    /// <param name="exclude">A model id that just failed this request: the pick is among the others, or null.</param>
    public StableNameTarget? Pick(StableNameView view, string? conversation = null, string? exclude = null)
    {
        ArgumentNullException.ThrowIfNull(view);
        var able = view.Targets.Where(t => t.Eligible && t.ModelId != exclude).ToArray();
        if (able.Length == 0)
        {
            return exclude is null && view.Targets is [{ Endpoint: not null } first, ..] && (first.Endpoint.State == ModelState.Ready || view.StartsFirst)
                ? first
                : null;
        }

        if (view.Name.Mode == StableNameMode.Failover)
        {
            return able[0];
        }

        string? kept = view.Name.KeepConversation && conversation is not null ? view.Name.Name.ToUpperInvariant() + "\n" + conversation : null;
        if (kept is not null && _conversations.TryGetValue(kept, out string? modelId) && able.FirstOrDefault(t => t.ModelId == modelId) is { } same)
        {
            return same;
        }

        var chosen = view.Name.Balancing == StableNameBalancing.RoundRobin
            ? able[(int)((uint)_turns.AddOrUpdate(view.Name.Name, 0, static (_, turn) => turn + 1) % (uint)able.Length)]
            : able.MinBy(t => stats.Busy(t.Endpoint!.ServedName))!; // MinBy keeps the first of equals: ties go to list order
        if (kept is not null)
        {
            _conversations.Set(kept, chosen.ModelId, new MemoryCacheEntryOptions { Size = 1, SlidingExpiration = ConversationIdle });
        }

        return chosen;
    }

    /// <summary>
    /// What "keep a conversation on one model" compares: a hash of the first system message and the first user message
    /// of a chat completion, or of the first 2,000 characters of a completion's prompt. Null for any other path
    /// (embeddings are never kept) and for a body that has neither.
    /// </summary>
    /// <param name="path">The <c>/v1</c> path without the prefix.</param>
    public static string? ConversationKey(string path, ReadOnlySpan<byte> body)
    {
        bool chat = string.Equals(path, "chat/completions", StringComparison.OrdinalIgnoreCase);
        if (!chat && !string.Equals(path, "completions", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        try
        {
            var reader = new Utf8JsonReader(body);
            using var document = JsonDocument.ParseValue(ref reader);
            var root = document.RootElement;
            string? start = root.ValueKind != JsonValueKind.Object ? null : chat ? ChatStart(root) : PromptStart(root);
            return start is null ? null : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(start)));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? ChatStart(JsonElement root)
    {
        if (!root.TryGetProperty("messages", out var messages) || messages.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        string? system = null, user = null;
        foreach (var message in messages.EnumerateArray())
        {
            if (message.ValueKind != JsonValueKind.Object || !message.TryGetProperty("role", out var role) || role.ValueKind != JsonValueKind.String ||
                !message.TryGetProperty("content", out var content))
            {
                continue;
            }

            // The raw JSON, so a content given as text and one given as parts both count.
            if (system is null && role.ValueEquals("system"))
            {
                system = content.GetRawText();
            }
            else if (user is null && role.ValueEquals("user"))
            {
                user = content.GetRawText();
            }
        }

        return system is null && user is null ? null : system + "\n" + user;
    }

    private static string? PromptStart(JsonElement root)
    {
        if (!root.TryGetProperty("prompt", out var prompt))
        {
            return null;
        }

        string text = prompt.ValueKind == JsonValueKind.String ? prompt.GetString()! : prompt.GetRawText();
        return text.Length > 2000 ? text[..2000] : text;
    }
}
