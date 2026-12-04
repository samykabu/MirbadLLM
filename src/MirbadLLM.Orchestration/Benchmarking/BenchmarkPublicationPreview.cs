using System.Text.Json;
using MirbadLLM.Core;

namespace MirbadLLM.Orchestration.Benchmarking;

/// <summary>Build the operator's local JSON preview from a completed run and its saved settings.</summary>
public static class BenchmarkPublicationPreview
{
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
            ModelName = settings.ServedName,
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
