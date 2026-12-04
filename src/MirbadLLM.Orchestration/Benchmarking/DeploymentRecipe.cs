using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using MirbadLLM.Core;

namespace MirbadLLM.Orchestration.Benchmarking;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed partial record DeploymentRecipe(int SchemaVersion, string ModelName, string Repository, string Revision,
    RuntimeKind Runtime, string RuntimeDigest, string? Artifact, int Context, int Parallel, string? Quantization,
    string KvCache, bool? PrefixCaching, bool? AsyncScheduling, string? ToolParser, string? ReasoningParser, int? BatchedTokens)
{
    [GeneratedRegex(@"\A[A-Za-z0-9_-]+/[A-Za-z0-9_.-]+\z", RegexOptions.CultureInvariant)]
    private static partial Regex Repo();
    [GeneratedRegex(@"\A[0-9a-f]{40}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Commit();
    [GeneratedRegex(@"\Asha256:[0-9a-f]{64}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Digest();
    [GeneratedRegex(@"\A[A-Za-z0-9][A-Za-z0-9_.-]{0,95}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Word();

    private bool Valid() => SchemaVersion == 1 && !string.IsNullOrWhiteSpace(ModelName) && ModelName.Length <= 128 &&
        Repository is { Length: <= 160 } && Repo().IsMatch(Repository) && !Repository.Contains("..", StringComparison.Ordinal) &&
        Commit().IsMatch(Revision ?? "") && Digest().IsMatch(RuntimeDigest ?? "") && Runtime is RuntimeKind.Vllm or RuntimeKind.LlamaCpp &&
        Context is >= 256 and <= 2097152 && Parallel is >= 1 and <= 4096 && BatchedTokens is null or > 0 &&
        Word().IsMatch(KvCache ?? "") && new[] { Quantization, ToolParser, ReasoningParser }.All(s => s is null || Word().IsMatch(s)) &&
        (Runtime == RuntimeKind.Vllm ? Artifact is null : Artifact is not null && Word().IsMatch(Artifact) &&
            !Artifact.Contains("..", StringComparison.Ordinal) && Artifact.EndsWith(".gguf", StringComparison.OrdinalIgnoreCase));

    public static DeploymentRecipe Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (json.Length > 8192 || JsonSerializer.Deserialize<DeploymentRecipe>(json, BenchmarkStore.JsonOptions) is not { } recipe || !recipe.Valid())
            throw new InvalidDataException("Invalid or unsupported deployment recipe.");
        return recipe;
    }

    public static DeploymentRecipe? From(ModelDefinition model, BenchmarkProvenance? provenance, int? context = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (model.Sources.Count != 1 || model.Sources[0] is not {Kind: ModelSourceKind.HuggingFace, Revision: { } revision} src ||
            src.Folder != model.ModelPath || provenance?.ImageDigest is not { } digest || model.ExtraArgs.Count != 0 ||
            model.Speculative is not null || model.CompilationConfig is not null || model.CudaGraphMode is not null || model.MambaCacheMode is not null)
            return null;
        var llama = model.LlamaCpp;
        string? artifact = null;
        if (model.Runtime == RuntimeKind.LlamaCpp)
        {
            if (llama is null || llama.Delivery != LaunchDelivery.Container || !llama.ModelFile.StartsWith(model.ModelPath + "/", StringComparison.Ordinal)) return null;
            artifact = llama.ModelFile[(model.ModelPath.Length + 1)..];
            var defaults = new LlamaCppSettings {ModelFile = llama.ModelFile, ContextSize = llama.ContextSize, Parallel = llama.Parallel,
                Image = llama.Image, ImageDigest = llama.ImageDigest, ExtraArgs = llama.ExtraArgs};
            if (llama != defaults || llama.ExtraArgs.Count != 0 || artifact.Contains("-of-", StringComparison.OrdinalIgnoreCase)) return null;
        }
        else if (src.AllowPatterns is {Count: > 0} patterns && !patterns.SequenceEqual(HuggingFaceDownloader.DefaultAllowPatterns)) return null;
        var recipe = new DeploymentRecipe(1, model.ServedName, src.RepoId, revision, model.Runtime, digest, artifact,
            context ?? ModelCapabilities.MaxModelLen(model), llama?.Parallel ?? model.MaxNumSeqs, model.Quantization,
            model.KvCacheDtype, model.EnablePrefixCaching, model.AsyncScheduling, model.ToolCallParser, model.ReasoningParser, model.MaxNumBatchedTokens);
        return recipe.Valid() ? recipe : null;
    }
}
