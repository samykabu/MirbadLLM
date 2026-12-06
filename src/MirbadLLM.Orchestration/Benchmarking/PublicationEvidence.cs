using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MirbadLLM.Orchestration.Benchmarking;

/// <summary>
/// What an operator chose to add to a public benchmark snapshot beyond the v1 fields. Every flag defaults to off, and with
/// all of them off the snapshot is exactly the v1 payload. Each section is an allowlisted projection: counts, sizes,
/// timings and fixed method labels, never error text, node identities, paths or raw responses.
/// </summary>
/// <param name="Protocol">How the run was measured (<see cref="BenchmarkProtocol"/>).</param>
/// <param name="PrefillSweep">The repeated cold/warm prefill sweep, per size.</param>
/// <param name="Coverage">Planned and completed batches per level, failed requests and output accounting.</param>
public sealed record BenchmarkEvidenceOptions(bool Protocol = false, bool PrefillSweep = false, bool Coverage = false)
{
    public static BenchmarkEvidenceOptions None { get; } = new();

    public bool Any => Protocol || PrefillSweep || Coverage;

    /// <summary>The sections <paramref name="run"/> can supply: a legacy run without a recorded protocol offers none of it.</summary>
    public static BenchmarkEvidenceOptions Available(BenchmarkRun run)
    {
        ArgumentNullException.ThrowIfNull(run);
        var result = run.Result;
        return new(result?.Protocol is not null, result?.PrefillSweep is { Points.Count: > 0 }, result is { Levels.Count: > 0 });
    }
}

/// <summary>As <see cref="BenchmarkEvidenceOptions"/> for one scenario trial: the planned sweep and its per-window coverage.</summary>
public sealed record ScenarioEvidenceOptions(bool Protocol = false, bool Coverage = false)
{
    public static ScenarioEvidenceOptions None { get; } = new();

    public bool Any => Protocol || Coverage;
}

/// <summary>
/// The versioned, opt-in <c>evidence</c> section of a public snapshot (evidence version 1). It sits beside the v1 fields
/// so a portal that does not know it yet drops it as an unrecognized field rather than rejecting the snapshot; the
/// portal allowlists it field by field once it does.
/// </summary>
public static class PublicationEvidence
{
    public const int Version = 1;

    /// <summary>Public result states of a planned cell (measurement plan, "Reading result states").</summary>
    public const string Measured = "measured", Partial = "partial", Failed = "failed", Skipped = "skipped", NotRun = "not-run";

    internal static string Attach(string json, JsonObject? evidence)
    {
        if (evidence is null) return json;
        var snapshot = JsonNode.Parse(json)!.AsObject();
        snapshot["evidence"] = evidence;
        return snapshot.ToJsonString(BenchmarkStore.JsonOptions);
    }

    internal static JsonObject? For(BenchmarkRun run, BenchmarkEvidenceOptions options)
    {
        if (!options.Any || run.Result is not { } result) return null;
        var evidence = new JsonObject { ["version"] = Version };
        if (options.Protocol && result.Protocol is { } protocol)
            evidence["protocol"] = Node(new
            {
                protocol.Version, protocol.Suite, protocol.WarmupRequests, protocol.Repetitions, protocol.ConcurrencyLevels,
                protocol.OutputTokens, protocol.OutputControl, protocol.PromptSet, protocol.Temperature, protocol.Thinking,
                protocol.Clock, protocol.PerStreamRate, protocol.AggregateRate, protocol.LongPromptTokens, protocol.PrefillTokens,
                protocol.PrefillSweepTokens, protocol.SharedPrefixTokens, protocol.MixedLongTokens, protocol.UnreportedUsageRequests,
            });
        if (options.PrefillSweep && result.PrefillSweep is { Points.Count: > 0 } sweep)
            evidence["prefillSweep"] = Node(new
            {
                sweep.PairsPerSize,
                sweep.SkippedTargets,
                Points = sweep.Points.Select(p => new
                {
                    p.TargetTokens,
                    p.PromptTokens,
                    Pairs = p.Pairs.Count,
                    Errors = p.Errors,
                    ColdTtftSeconds = p.Pairs.Select(x => x.ColdTtftSeconds).OfType<double>(),
                    WarmTtftSeconds = p.Pairs.Select(x => x.WarmTtftSeconds).OfType<double>(),
                    ColdTtftMedianSeconds = p.ColdTtftMedian,
                    WarmTtftMedianSeconds = p.WarmTtftMedian,
                    p.CacheVerified,
                    WarmArm = p.CacheVerified switch { true => "cache-verified", false => "cache-not-observed", null => "repeat-cache-unverified" },
                    // End to end: the client's time to first token includes queueing and the network, not only the engine's prefill.
                    // A rate is published only when every completed cold arm reported its prompt tokens; otherwise the basis says why not.
                    EffectiveColdTokS = p.UnreportedUsagePairs == 0 && p.PromptTokens is { } tokens && p.ColdTtftMedian is > 0 and var cold ? tokens / cold : (double?)null,
                    EffectiveRateBasis = RateBasis(p),
                }),
            });
        if (options.Coverage)
            evidence["coverage"] = Node(new
            {
                Generation = result.Levels.Select(l => new
                {
                    l.Concurrency,
                    l.OutputTokens,
                    PlannedBatches = result.Protocol?.Repetitions,
                    CompletedBatches = l.Runs.Count,
                    FailedRequests = l.Errors,
                    UnreportedUsageRequests = l.Runs.Sum(r => r.UnreportedUsage),
                    FinishReasons = Merge(l.Runs.Select(r => r.FinishReasons)),
                    State = l.Runs.Count == 0 ? NotRun : l.Errors > 0 ? Partial : result.Protocol is { } p && l.Runs.Count < p.Repetitions ? Partial : Measured,
                }),
                LongPrompts = result.LongPrompts?.Select(l => new
                {
                    l.TargetTokens,
                    Completed = l.TtftRuns.Count,
                    l.Errors,
                    State = l.TtftRuns.Count == 0 ? Failed : l.Errors > 0 ? Partial : Measured,
                }),
                SkippedPrefillTargets = result.PrefillSweep?.SkippedTargets,
            });
        return evidence.Count > 1 ? evidence : null;
    }

    internal static JsonObject? For(ScenarioExecution run, int window, ScenarioEvidenceOptions options)
    {
        if (!options.Any) return null;
        var evidence = new JsonObject { ["version"] = Version };
        if (options.Protocol && run.Protocol is { } protocol)
            evidence["protocol"] = Node(new
            {
                protocol.Version, protocol.Windows, protocol.Repetitions, protocol.OutputLimit, protocol.PresetProtocol,
                protocol.Concurrency, protocol.Temperature, protocol.Thinking, protocol.Clock,
            });
        if (options.Coverage)
        {
            var windows = (run.Protocol?.Windows ?? []).Concat(run.Trials.Select(t => t.Window)).Distinct().Order();
            evidence["coverage"] = Node(windows.Select(w => Coverage(run, w)).Select(c => new
            {
                c.Window, c.Planned, c.Completed, c.Failed, c.State, Selected = c.Window == window,
            }));
        }
        return evidence.Count > 1 ? evidence : null;
    }

    /// <summary>The public coverage of one window of a scenario execution.</summary>
    public sealed record WindowCoverage(int Window, int? Planned, int Completed, int Failed, string State);

    public static WindowCoverage Coverage(ScenarioExecution run, int window)
    {
        ArgumentNullException.ThrowIfNull(run);
        var trials = run.Trials.Where(t => t.Window == window).ToList();
        int completed = trials.Count(t => t.Sample is not null);
        int failed = trials.Count(t => t.Sample is null && !IsSkip(t));
        int? planned = run.Protocol?.Repetitions;
        string state = trials.Any(IsSkip) ? Skipped
            : completed == 0 ? failed > 0 ? Failed : NotRun
            : failed > 0 || (planned is { } p && completed < p) ? Partial
            : Measured;
        return new(window, planned, completed, failed, state);
    }

    /// <summary>A whole window that never ran because the context or the output room was unsupported.</summary>
    public static bool IsSkip(ScenarioTrial trial)
    {
        ArgumentNullException.ThrowIfNull(trial);
        return trial.Sample is null && trial.Error?.StartsWith("Skipped", StringComparison.Ordinal) == true;
    }

    internal static string RateBasis(PrefillSweepPoint point) =>
        point.CompletedColdPairs == 0 ? "unavailable: no cold pair produced a first token"
        : point.UnreportedUsagePairs == point.CompletedColdPairs ? "unavailable: the server reported no prompt token usage"
        : point.UnreportedUsagePairs > 0
            ? $"unavailable: prompt token usage missing for {point.UnreportedUsagePairs.ToString(CultureInfo.InvariantCulture)} of {point.CompletedColdPairs.ToString(CultureInfo.InvariantCulture)} completed pairs"
        : "prompt tokens ÷ median cold time to first token (end to end)";

    /// <summary>
    /// Finish reasons published as-is: the OpenAI-compatible set. Anything else a server reports (a custom string, a
    /// stop sequence echoed back, an engine-specific code) is only counted, under <see cref="OtherFinishReason"/>.
    /// </summary>
    public static readonly IReadOnlySet<string> PublicFinishReasons =
        new HashSet<string>(["stop", "length", "tool_calls", "content_filter"], StringComparer.Ordinal);

    public const string OtherFinishReason = "other";

    internal static Dictionary<string, int>? Merge(IEnumerable<IReadOnlyDictionary<string, int>?> counts)
    {
        var merged = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var count in counts.OfType<IReadOnlyDictionary<string, int>>())
            foreach (var (reason, n) in count)
            {
                if (n <= 0) continue;
                string key = PublicFinishReasons.Contains(reason) ? reason : OtherFinishReason;
                merged[key] = merged.GetValueOrDefault(key) + n;
            }
        return merged.Count == 0 ? null : merged;
    }

    private static JsonNode Node<T>(T value) => JsonSerializer.SerializeToNode(value, BenchmarkStore.JsonOptions)!;
}
