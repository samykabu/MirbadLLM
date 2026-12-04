using System.IO.Compression;
using MirbadLLM.Core;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MirbadLLM.Orchestration.Benchmarking;

public sealed record ScenarioFile(string Name, string Content);
public static partial class ScenarioPublication
{
    // Structured chat output is data only. A filename never resolves against the host filesystem.
    [GeneratedRegex(@"\A(?!.*\.\.)(?!(?:con|prn|aux|nul|com[1-9]|lpt[1-9])(?:\.|$))[a-z0-9][a-z0-9._-]{0,95}(?<!\.)\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SafeName();

    public static IReadOnlyList<ScenarioFile> Files(string output)
    {
        if (!output.AsSpan().TrimStart().StartsWith("{", StringComparison.Ordinal)) return [];
        try
        {
            using var doc = JsonDocument.Parse(output);
            if (!doc.RootElement.TryGetProperty("files", out var files) || files.ValueKind != JsonValueKind.Array || files.GetArrayLength() > 16) return [];
            var found = new List<ScenarioFile>();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in files.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object || !entry.TryGetProperty("name", out var n) || n.ValueKind != JsonValueKind.String ||
                    !entry.TryGetProperty("content", out var c) || c.ValueKind != JsonValueKind.String ||
                    n.GetString() is not { } name || !SafeName().IsMatch(name) || !names.Add(name)) return [];
                found.Add(new(name, c.GetString()!));
            }
            return found;
        }
        catch (JsonException) { return []; }
    }

    public static byte[] Zip(IReadOnlyList<ScenarioFile> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        using var bytes = new MemoryStream();
        using (var zip = new ZipArchive(bytes, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var file in files)
            {
                if (!SafeName().IsMatch(file.Name)) throw new InvalidDataException("Invalid filename.");
                using var writer = new StreamWriter(zip.CreateEntry(file.Name).Open());
                writer.Write(file.Content);
            }
        }
        return bytes.ToArray();
    }

    public static string Preview(ScenarioExecution run, ScenarioTrial trial, bool shareOutput, bool shareFiles)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(trial);
        var s = trial.Sample ?? throw new ArgumentException("Select a completed trial.", nameof(trial));
        var model = run.Model;
        var source = model.Sources.FirstOrDefault(item => item.Folder == model.ModelPath);
        return JsonSerializer.Serialize(new { SchemaVersion = 1, Kind = "scenario", Recipe = DeploymentRecipe.From(model, run.Provenance, trial.Window), ModelName = model.ServedName,
            Family = model.AlmanacFamily, MaximumContext = model.AdvertisedContext,
            ConfiguredContext = trial.Window, Artifact = Path.GetFileName(model.LlamaCpp?.ModelFile),
            Repository = source?.RepoId, RequestedRevision = source?.Revision, OnlineQuantization = model.Quantization,
            model.Runtime, Hardware = run.Provenance?.Gpus.Select(g => g.Name), run.StartedAt, run.FinishedAt,
            ProtocolVersion = 1, run.Scenario.Revision, run.Scenario.Title, run.Scenario.Description, run.Scenario.Prompt,
            trial.Window, trial.Repetition, s.ElapsedSeconds, s.FirstTokenSeconds, s.InputTokens, s.OutputTokens,
            DecodeTokS = s.DecodeTokensPerSecond, Output = shareOutput ? s.Output : null,
            Files = shareFiles ? Files(s.Output) : [] }, BenchmarkStore.JsonOptions);
    }
}
