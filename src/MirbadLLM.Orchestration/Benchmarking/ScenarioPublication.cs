using System.IO.Compression;
using MirbadLLM.Core;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MirbadLLM.Orchestration.Benchmarking;

public sealed record ScenarioFile(string Name,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? Content,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? Base64 = null);
public static partial class ScenarioPublication
{
    // Structured chat output is data only. A filename never resolves against the host filesystem.
    [GeneratedRegex(@"\A(?!.*\.\.)(?!(?:con|prn|aux|nul|com[1-9]|lpt[1-9])(?:\.|$))[a-z0-9][a-z0-9._-]{0,95}(?<!\.)\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SafeName();

    public static bool ValidName(string name) => SafeName().IsMatch(name);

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
                    n.GetString() is not { } name || !SafeName().IsMatch(name) || !names.Add(name)) return [];
                bool text = entry.TryGetProperty("content", out var c);
                bool binary = entry.TryGetProperty("base64", out var b);
                if (text == binary) return [];
                if (text && c.ValueKind == JsonValueKind.String) found.Add(new(name, c.GetString()));
                else if (binary && b.ValueKind == JsonValueKind.String && b.GetString() is { } encoded &&
                    encoded == Convert.ToBase64String(Convert.FromBase64String(encoded))) found.Add(new(name,null,encoded));
                else return [];
            }
            return found;
        }
        catch (Exception ex) when (ex is JsonException or FormatException) { return []; }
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
                using var entry = zip.CreateEntry(file.Name).Open();
                if (file.Base64 is { } encoded) entry.Write(Convert.FromBase64String(encoded));
                else { using var writer = new StreamWriter(entry); writer.Write(file.Content); }
            }
        }
        return bytes.ToArray();
    }

    public static string Preview(ScenarioExecution run, ScenarioTrial trial, bool shareOutput, bool shareFiles, IReadOnlyList<ScenarioFile>? sharedInputs = null, bool shareChecks = false, ReviewSummary? humanReview = null, string? conclusion = null) =>
        Preview(run, trial, shareOutput, shareFiles, ScenarioEvidenceOptions.None, sharedInputs, shareChecks, humanReview, conclusion);

    /// <summary>As the v1 preview, plus the opt-in <c>evidence</c> section; with <see cref="ScenarioEvidenceOptions.None"/> it is unchanged.</summary>
    public static string Preview(ScenarioExecution run, ScenarioTrial trial, bool shareOutput, bool shareFiles, ScenarioEvidenceOptions evidence,
        IReadOnlyList<ScenarioFile>? sharedInputs = null, bool shareChecks = false, ReviewSummary? humanReview = null, string? conclusion = null)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(trial);
        var s = trial.Sample ?? throw new ArgumentException("Select a completed trial.", nameof(trial));
        conclusion = string.IsNullOrWhiteSpace(conclusion) ? null : conclusion.Trim();
        if (conclusion?.Length > 512) throw new ArgumentException("Use up to 512 characters for the public conclusion.", nameof(conclusion));
        bool inputsShared = run.Scenario.Inputs?.All(input => sharedInputs?.Any(file => file.Name == input.Name) == true) != false;
        var comparison = !inputsShared || s.FixtureHash is null ? null : new
        {
            s.FixtureHash, Effort = "off-requested", Load = 1, s.Noisy,
            Truncated = s.FinishReason switch { "length" => (bool?)true, "stop" => false, _ => null },
            Trials = run.Trials.Count(t => t.Window == trial.Window && t.Sample is not null),
        };
        var model = run.Model;
        var provenance = trial.Provenance ?? run.Provenance;
        var source = model.Sources.FirstOrDefault(item => item.Folder == model.ModelPath);
        var snapshot = JsonSerializer.SerializeToNode(new { SchemaVersion = 1, Kind = "scenario", Recipe = DeploymentRecipe.From(model, provenance, trial.Window), ModelName = model.ServedName,
            Family = model.AlmanacFamily, MaximumContext = model.AdvertisedContext,
            ConfiguredContext = trial.Window, Artifact = Path.GetFileName(model.LlamaCpp?.ModelFile),
            Repository = source?.RepoId, RequestedRevision = source?.Revision, OnlineQuantization = model.Quantization,
            model.Runtime, Hardware = provenance?.Gpus.Select(g => g.Name), run.StartedAt, run.FinishedAt,
            ProtocolVersion = 1, run.Scenario.Revision, run.Scenario.Title, run.Scenario.Description, run.Scenario.Prompt,
            trial.Window, trial.Repetition, s.ElapsedSeconds, s.FirstTokenSeconds, s.InputTokens, s.OutputTokens,
            DecodeTokS = s.DecodeTokensPerSecond, Output = shareOutput ? s.Output : null,
            HumanReview = humanReview, FieldResults = shareChecks ? trial.Checks : null, Inputs = sharedInputs, CorrectFields = trial.Checks?.Count(c => c.Passed), CheckedFields = trial.Checks?.Count,
            Files = shareFiles ? Files(s.Output) : [] }, BenchmarkStore.JsonOptions)!.AsObject();
        if (comparison is not null) snapshot["comparison"] = JsonSerializer.SerializeToNode(comparison, BenchmarkStore.JsonOptions);
        if (conclusion is not null) snapshot["conclusion"] = conclusion;
        if (PublicationEvidence.For(run, trial.Window, evidence) is { } section) snapshot["evidence"] = section;
        return snapshot.ToJsonString(BenchmarkStore.JsonOptions);
    }
}
