using MirbadLLM.Core;

namespace MirbadLLM.Orchestration.Benchmarking;

public sealed record ScenarioSuite(Guid Id, string Name, IReadOnlyList<Guid> Revisions, IReadOnlyList<int> Windows,
    int Repetitions, bool PresetProtocol)
{
    internal bool IsValid => !string.IsNullOrWhiteSpace(Name) && Name.Length <= 90 &&
        Revisions is { Count: >= 1 and <= 32 } && Revisions.Distinct().Count() == Revisions.Count &&
        ValidSettings(Windows, Repetitions);

    internal static bool ValidSettings(IReadOnlyList<int>? windows, int repetitions) =>
        windows is { Count: >= 1 and <= 8 } && windows.All(w => w is >= 256 and <= 2097152) &&
        repetitions is >= 1 and <= 10;

    public ScenarioPlan Plan(IReadOnlyList<string> targets, bool includeBaseline, bool useMemoryReserve = false) =>
        new(Revisions, targets, Windows, Repetitions, PresetProtocol, useMemoryReserve, Id, includeBaseline);
}

public sealed partial class BenchmarkStore
{
    public Task<IReadOnlyList<ScenarioSuite>> ScenarioSuitesAsync(CancellationToken ct = default) =>
        ReadAllAsync<ScenarioSuite>(Path.Combine(_root, "scenario-suites"), ct);

    public async Task<ScenarioSuite> SaveSuiteAsync(string name, IReadOnlyList<Guid> revisions,
        IReadOnlyList<int> windows, int repetitions, bool presetProtocol, CancellationToken ct = default)
    {
        RoleGate.Demand(UserRole.Operator);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var suite = new ScenarioSuite(Guid.NewGuid(), name.Trim(), revisions.Distinct().ToArray(),
            windows.Distinct().ToArray(), repetitions, presetProtocol);
        if (!suite.IsValid)
            throw new ArgumentException("Enter a suite name (up to 90 characters), select 1–32 scenarios, 1–8 windows of 256–2097152 tokens and 1–10 repetitions.");
        var available = (await ScenarioRevisionsAsync(ct).ConfigureAwait(false)).Select(r => r.Revision).ToHashSet();
        if (!suite.Revisions.All(available.Contains))
            throw new InvalidOperationException("A selected revision is unavailable. Refresh the scenario list.");
        await WriteAsync(Path.Combine(_root, "scenario-suites"), suite.Id.ToString("N"), suite, ct).ConfigureAwait(false);
        return suite;
    }

    /// <summary>Every revision, those of archived scenarios included.</summary>
    public Task<IReadOnlyList<ScenarioRevision>> AllScenarioRevisionsAsync(CancellationToken ct = default) =>
        ReadAllAsync<ScenarioRevision>(Path.Combine(_root, "scenario-revisions"), ct);
}

public sealed record ScenarioBaseline(string ModelId, int Window, BenchmarkResult? Result, string? Error,
    BenchmarkProvenance? Provenance = null);
