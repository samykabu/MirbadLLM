using System.Text.Json;
using MirbadLLM.Core;

namespace MirbadLLM.Orchestration.Benchmarking;

/// <summary>Build the operator's local JSON preview from a completed run and its saved settings.</summary>
public static class BenchmarkPublicationPreview
{
    public static string WithFamily(string json, string? family)
    {
        if (string.IsNullOrWhiteSpace(family)) return json;
        if (family.Trim().Length > 120) throw new ArgumentException("Family names are limited to 120 characters.", nameof(family));
        var snapshot = System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();
        snapshot["family"] = family.Trim();
        return snapshot.ToJsonString(BenchmarkStore.JsonOptions);
    }

    public static string CreateJson(TuningRun run)
    {
        ArgumentNullException.ThrowIfNull(run);
        if (run.Status != TuningRunStatus.Completed) throw new ArgumentException("Select a completed tuning run.", nameof(run));
        var m = run.Baseline;
        var source = m.Sources.FirstOrDefault(s => s.Folder == m.ModelPath);
        return JsonSerializer.Serialize(new { SchemaVersion = 1, Kind = "tuning", ModelName = m.ServedName,
            Family = m.AlmanacFamily, MaximumContext = m.AdvertisedContext,
            ConfiguredContext = ModelCapabilities.MaxModelLen(m), Artifact = Path.GetFileName(m.LlamaCpp?.ModelFile),
            Repository = source?.RepoId, RequestedRevision = source?.Revision, OnlineQuantization = m.Quantization,
            m.Runtime, Hardware = run.Provenance?.Gpus.Select(g => g.Name), run.StartedAt, run.FinishedAt, Workload = run.Goal,
            Recipe = run.Candidates.FirstOrDefault(c => c.Index == run.WinnerIndex) is { } winner ? DeploymentRecipe.From(winner.Settings, run.Provenance) : null,
            run.WinnerIndex, Profiles = run.Candidates.Select(c => new { c.Index, c.Label, c.Outcome, c.Score, Context = ModelCapabilities.MaxModelLen(c.Settings), Parallel = c.Settings.LlamaCpp?.Parallel ?? c.Settings.MaxNumSeqs,
                KvCache = c.Settings.LlamaCpp?.CacheTypeK ?? (c.Settings.Runtime == RuntimeKind.Vllm ? c.Settings.KvCacheDtype : null),
                PrefixCaching = c.Settings.Runtime == RuntimeKind.Vllm ? c.Settings.EnablePrefixCaching : null,
                BatchedTokens = c.Settings.MaxNumBatchedTokens, SpeculativeTokens = c.Settings.Speculative?.NumSpeculativeTokens,
                c.BenchmarkSeconds, DecodeTokS = c.Result?.Level(1)?.PerRequestTokS, FirstTokenP95Seconds = c.Result?.Level(1)?.TtftP95 }) },
            BenchmarkStore.JsonOptions);
    }

    /// <summary>
    /// The v1 snapshot plus the sections the operator opted into (<see cref="PublicationEvidence"/>). With
    /// <see cref="BenchmarkEvidenceOptions.None"/> it is exactly <see cref="CreateJson(BenchmarkRun)"/>.
    /// </summary>
    public static string CreateJson(BenchmarkRun run, BenchmarkEvidenceOptions evidence)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        return PublicationEvidence.Attach(CreateJson(run), PublicationEvidence.For(run, evidence));
    }

    public static string CreateJson(BenchmarkRun run)
    {
        ArgumentNullException.ThrowIfNull(run);
        if (run.Cancelled || run.Error is not null || run.Result is not { } result)
        {
            throw new ArgumentException("A completed benchmark is required.", nameof(run));
        }

        var settings = run.Settings;
        var source = settings.Sources.FirstOrDefault(s =>
            string.Equals(s.Folder, settings.ModelPath, StringComparison.Ordinal));
        var snapshot = new
        {
            SchemaVersion = 1,
            Kind = "benchmark",
            Recipe = DeploymentRecipe.From(settings, run.Provenance),
            ModelName = settings.ServedName,
            Family = settings.AlmanacFamily, MaximumContext = settings.AdvertisedContext,
            ConfiguredContext = ModelCapabilities.MaxModelLen(settings), Artifact = Path.GetFileName(settings.LlamaCpp?.ModelFile),
            Repository = source?.RepoId,
            RequestedRevision = source?.Revision,
            OnlineQuantization = settings.Quantization,
            Runtime = run.Provenance?.Runtime ?? settings.Runtime,
            Hardware = run.Provenance?.Gpus.Select(g => g.Name),
            run.StartedAt,
            run.FinishedAt,
            ProtocolVersion = result.SchemaVersion,
            Workload = run.Preset ?? result.Preset,
            Noise = run.Provenance?.Noise ?? BenchmarkNoise.Unknown,
            Generation = result.Levels.Select(level => new
            {
                level.Concurrency,
                level.OutputTokens,
                Repetitions = level.Runs.Count,
                level.PerRequestTokS,
                level.AggregateTokS,
                TtftP95Seconds = level.TtftP95,
                level.Errors,
                level.Noisy,
            }),
            Embeddings = result.Embeddings?.Levels.Select(level => new
            {
                level.Concurrency,
                Repetitions = level.Runs.Count,
                level.InputTokS,
                level.RequestsPerSecond,
                LatencyP95Seconds = level.LatencyP95,
                level.Noisy,
            }),
        };
        return JsonSerializer.Serialize(snapshot, BenchmarkStore.JsonOptions);
    }
}
