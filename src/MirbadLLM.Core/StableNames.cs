using System.Text.RegularExpressions;

namespace MirbadLLM.Core;

/// <summary>How a stable name places a request on the models of its list.</summary>
public enum StableNameMode
{
    /// <summary>The first model in the list that is Ready answers.</summary>
    Failover,

    /// <summary>Requests are spread over every model in the list that is Ready.</summary>
    Balance,
}

/// <summary>How <see cref="StableNameMode.Balance"/> picks among the Ready models.</summary>
public enum StableNameBalancing
{
    /// <summary>The model with the fewest requests in flight through the router; ties go to list order.</summary>
    LeastBusy,

    /// <summary>Each Ready model in turn.</summary>
    RoundRobin,
}

/// <summary>
/// A stable name: a model name clients are configured with once (<c>home</c>), answered by one of the models of its
/// ordered list. The router resolves it per request and sends the request on under the real model's served name, so
/// which model answers changes in MirbadLLM and never in the client.
/// </summary>
public sealed record StableName
{
    /// <summary>What clients send as <c>model</c>. Matched case-insensitively, as served names are.</summary>
    public required string Name { get; init; }

    /// <summary>Model ids, in order. Never empty in a saved name.</summary>
    public IReadOnlyList<string> Models { get; init; } = [];

    public StableNameMode Mode { get; init; }

    /// <summary>Used in <see cref="StableNameMode.Balance"/> only.</summary>
    public StableNameBalancing Balancing { get; init; }

    /// <summary>
    /// <see cref="StableNameMode.Balance"/> only: requests whose conversation starts the same way go to the same Ready
    /// model while it stays Ready, so that model's prompt cache is reused. Embeddings are never kept.
    /// </summary>
    public bool KeepConversation { get; init; } = true;
}

/// <summary>The saved stable names, read per request by the router (so a change applies to the next request).</summary>
public interface IStableNames
{
    IReadOnlyList<StableName> List();
}

/// <summary>What a stable name may be called and hold, checked when one is saved and when a model is.</summary>
public static partial class StableNameRules
{
    public static StableName? Find(IReadOnlyList<StableName> names, string name) =>
        names.FirstOrDefault(n => string.Equals(n.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Why <paramref name="candidate"/> cannot be saved next to <paramref name="others"/> (the other stable names) on a
    /// fleet with <paramref name="models"/>; null when it can.
    /// </summary>
    public static string? Refusal(StableName candidate, IEnumerable<StableName> others, IReadOnlyList<ModelDefinition> models)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        string name = candidate.Name ?? "";
        if (!NameShape().IsMatch(name))
        {
            return "A stable name is 1 to 100 letters, digits, '.', '_', '-' or '/', starting with a letter or digit.";
        }

        if (NoThinking.BaseName(name) is not null)
        {
            return $"A stable name can't end in '{NoThinking.Suffix}': that ending asks a model to answer without thinking.";
        }

        if (others.Any(o => string.Equals(o.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            return $"There is already a stable name '{name}'.";
        }

        if (models.FirstOrDefault(m => string.Equals(m.ServedName, name, StringComparison.OrdinalIgnoreCase)) is { } served)
        {
            return $"'{name}' is the served name of model '{served.Id}'. A stable name must differ from every served name.";
        }

        if (candidate.Models is not { Count: > 0 } list)
        {
            return "A stable name needs at least one model in its list.";
        }

        if (list.FirstOrDefault(id => models.All(m => m.Id != id)) is { } unknown)
        {
            return $"There is no model with the id '{unknown}'.";
        }

        return list.Distinct(StringComparer.Ordinal).Count() != list.Count ? "A model can be in the list only once." : null;
    }

    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9._/-]{0,99}$", RegexOptions.CultureInvariant)]
    private static partial Regex NameShape();
}
