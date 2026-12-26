using MirbadLLM.Core;

namespace MirbadLLM.Orchestration.Benchmarking;

public sealed record ScenarioRevision(Guid Id, Guid Revision, DateTimeOffset SavedAt, string Title, string Description, string Prompt, IReadOnlyList<ScenarioInput>? Inputs = null, string? Expected = null, IReadOnlyList<ReviewCriterion>? Rubric = null)
{
    public string TrialPrompt(int window, int repetition) =>
        ScenarioCatalog.Find(Id)?.PromptFor(window, repetition, Prompt) ?? Prompt;
}
public sealed record ScenarioSample(double ElapsedSeconds, double? FirstTokenSeconds, int? InputTokens, int? OutputTokens, string Output, string? FinishReason = null)
{
    public string? FixtureHash { get; init; }
    public int? CachedTokens { get; init; }
    public bool? Noisy { get; init; }
    public double? LastTokenSeconds { get; init; }
    // Older scenario records only timed the end of the response stream.
    public double? DecodeTokensPerSecond => FirstTokenSeconds is { } first && (LastTokenSeconds ?? ElapsedSeconds) > first && OutputTokens is > 1
        ? (OutputTokens - 1) / ((LastTokenSeconds ?? ElapsedSeconds) - first) : null;
}
public sealed record ScenarioTrial(int Window, int Repetition, ScenarioSample? Sample, string? Error, BenchmarkProvenance? Provenance = null, IReadOnlyList<AnswerCheck>? Checks = null, string? QualityScore = null);
public sealed record ScenarioExecution(Guid Id, ScenarioRevision Scenario, ModelDefinition Model, DateTimeOffset StartedAt,
    IReadOnlyList<ScenarioTrial> Trials, string Status, DateTimeOffset? FinishedAt = null, string? Note = null, BenchmarkProvenance? Provenance = null, bool RestorePending = false, bool UnloadAfterJob = false, Guid? JobId = null)
{
    /// <summary>The sweep this execution planned; null on executions recorded before it was stored.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ScenarioProtocol? Protocol { get; init; }
}

/// <summary>
/// How a scenario execution was measured: the planned context windows and repetitions (so missing trials read as
/// queued or not run rather than vanishing), one request at a time, temperature 0 with thinking off requested.
/// </summary>
/// <param name="Windows">Planned context windows, in run order.</param>
/// <param name="Repetitions">Planned trials per window.</param>
/// <param name="OutputLimit">The built-in scenario's output cap; null = min(window ÷ 2, 2048) tokens.</param>
/// <param name="PresetProtocol">The built-in scenario's recommended windows and three trials replaced the custom plan.</param>
public sealed record ScenarioProtocol(IReadOnlyList<int> Windows, int Repetitions, int? OutputLimit, bool PresetProtocol)
{
    public const int CurrentVersion = 1;
    public int Version { get; init; } = CurrentVersion;
    public int Concurrency { get; init; } = 1;
    public double Temperature { get; init; }
    public string Thinking { get; init; } = "off-requested";
    public string Clock { get; init; } = BenchmarkProtocol.ClientClock;
}

public sealed partial class BenchmarkStore
{
    /// <summary>Every revision of the scenarios that are not archived.</summary>
    public async Task<IReadOnlyList<ScenarioRevision>> ScenarioRevisionsAsync(CancellationToken ct = default)
    {
        var all = await AllScenarioRevisionsAsync(ct).ConfigureAwait(false);
        return [.. all.Where(s => !IsScenarioArchived(s.Id))];
    }

    public void ArchiveScenario(Guid id)
    {
        RoleGate.Demand(UserRole.Operator);
        var directory = Directory.CreateDirectory(Path.Combine(_root, "scenario-archive"));
        using var marker = File.Open(Path.Combine(directory.FullName, id.ToString("N")), FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite);
    }

    public Task<ScenarioRevision> SaveRevisionAsync(Guid? id, string title, string description, string prompt, CancellationToken ct = default) =>
        SaveRevisionAsync(id,title,description,prompt,null,null,null,ct);

    public async Task<ScenarioRevision> SaveRevisionAsync(Guid? id, string title, string description, string prompt, IReadOnlyList<ScenarioInput>? inputs, string? expected, IReadOnlyDictionary<Guid,ScenarioInputData>? pending = null, CancellationToken ct = default)
    {
        return await SaveReviewedRevisionAsync(id,title,description,prompt,inputs,expected,pending,null,ct).ConfigureAwait(false);
    }

    public async Task<ScenarioRevision> SaveReviewedRevisionAsync(Guid? id, string title, string description, string prompt, IReadOnlyList<ScenarioInput>? inputs,
        string? expected, IReadOnlyDictionary<Guid,ScenarioInputData>? pending, IReadOnlyList<ReviewCriterion>? rubric, CancellationToken ct = default)
    {
        RoleGate.Demand(UserRole.Operator);
        ValidateRubric(rubric);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        ArgumentException.ThrowIfNullOrWhiteSpace(prompt);
        if (title.Length > 90 || description.Length > 400 || prompt.Length > 7000)
            throw new ArgumentException("Use up to 90 characters for the title, 400 for the description and 7000 for the prompt.");
        ScenarioInputs.ValidateExpected(expected);
        if (inputs is { Count: > 4 } || inputs?.DistinctBy(i => i.Name,StringComparer.OrdinalIgnoreCase).Count() != inputs?.Count) throw new ArgumentException("Choose up to four uniquely named inputs.");
        foreach (var input in inputs ?? [])
        {
            var directory = Path.Combine(_root, "scenario-inputs");
            if (pending?.TryGetValue(input.Id, out var data) == true)
                await WriteAsync(directory,input.Id.ToString("N"),data,ct).ConfigureAwait(false);
            else if (!File.Exists(Path.Combine(directory,input.Id.ToString("N")+".json")))
                throw new IOException("A saved input could not be found.");
        }
        var revision = new ScenarioRevision(id ?? Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, title.Trim(), description.Trim(), prompt, inputs is {Count: > 0} ? inputs.ToArray() : null, expected, rubric is {Count: > 0} ? rubric.ToArray() : null);
        await WriteAsync(Path.Combine(_root, "scenario-revisions"), revision.Revision.ToString("N"), revision, ct).ConfigureAwait(false);
        return revision;
    }

    public Task<IReadOnlyList<ScenarioExecution>> ScenarioExecutionsAsync(CancellationToken ct = default) =>
        ReadAllAsync<ScenarioExecution>(Path.Combine(_root, "scenario-executions"), ct);

    internal Task SaveExecutionAsync(ScenarioExecution run) =>
        WriteAsync(Path.Combine(_root, "scenario-executions"), run.Id.ToString("N"), run, CancellationToken.None);
}
