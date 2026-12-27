using System.Text.Json;
using System.Text.Json.Serialization;
using MirbadLLM.Core;
using MirbadLLM.Agent.Contracts;

namespace MirbadLLM.Orchestration.Multinode;

/// <summary>A versioned, bundled recipe. Install persists its resolved model, so Move uses the saved settings.</summary>
public sealed record InstallRecipe(string Id, string Title, string Source, string Arch, string ComputeCapability,
    MemoryModel MemoryModel, string LocalImage, string BuildScript, IReadOnlyDictionary<string, long> DownloadBytes, ModelDefinition Model)
{
    public string? MirrorRepository { get; init; }
    public string? RuntimeVolume => Id == NemoChonkRecipe.Id ? NemoChonkRecipe.Volume : null;

    public static IReadOnlyList<InstallRecipe> Catalog { get; } = Load();

    public static InstallRecipe Find(string id) => Catalog.FirstOrDefault(recipe => recipe.Id == id)
        ?? throw new KeyNotFoundException($"Unknown install recipe '{id}'.");

    internal bool Matches(ModelDefinition model) =>
        model.Runtime == Model.Runtime && PinnedRecipeImage.ImageOf(model) == LocalImage &&
        PinnedRecipeImage.DigestOf(model) == PinnedRecipeImage.DigestOf(Model) &&
        model.Basalt?.ModelFile == Model.Basalt?.ModelFile && model.LlamaCpp?.ModelFile == Model.LlamaCpp?.ModelFile &&
        model.Sources.Count == Model.Sources.Count &&
        model.Speculative?.Method == Model.Speculative?.Method && model.Speculative?.DraftModel == Model.Speculative?.DraftModel &&
        model.ModelPath == Model.ModelPath && Model.Sources.All(required => model.Sources.Any(s =>
            s.Kind == required.Kind && s.Folder == required.Folder && s.RepoId == required.RepoId && s.Revision == required.Revision &&
            (s.AllowPatterns ?? []).SequenceEqual(required.AllowPatterns ?? [], StringComparer.Ordinal)));

    // The original benchmark profile predates the recipe. Preserve all its operator settings and placement.
    internal static ModelDefinition AttachExisting(ModelDefinition model) =>
        model.InstallRecipeId is null && (model.Id == NemoChonkRecipe.Id || PinnedRecipeImage.Catalog.ContainsKey(model.Id)) &&
        Find(model.Id).Matches(model) ? model with { InstallRecipeId = model.Id } : model;

    private static InstallRecipe[] Load()
    {
        // The standalone agent build includes Contracts but has no Orchestration sources.
        var assemblies = new[] { typeof(InstallRecipe).Assembly, typeof(PinnedRecipeImage).Assembly };
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
        return assemblies.SelectMany(assembly => assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith("install-recipe.", StringComparison.Ordinal))
            .Select(name => (assembly, name)))
            .OrderBy(resource => resource.name, StringComparer.Ordinal).Select(resource =>
            {
                using var stream = resource.assembly.GetManifestResourceStream(resource.name)!;
                return JsonSerializer.Deserialize<InstallRecipe>(stream, json) ?? throw new InvalidDataException(resource.name);
            }).ToArray();
    }
}

public sealed record RecipeRequirement(string Item, string State, string Detail, bool Blocks = false);
public sealed record RecipePreview(string RecipeId, string NodeId, IReadOnlyList<RecipeRequirement> Requirements)
{
    public bool CanPrepare => Requirements.All(item => !item.Blocks);
}
