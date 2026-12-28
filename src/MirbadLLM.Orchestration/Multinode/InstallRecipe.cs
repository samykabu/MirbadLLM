using System.Text.Json;
using System.Text.Json.Serialization;
using MirbadLLM.Core;
using MirbadLLM.Agent.Contracts;

namespace MirbadLLM.Orchestration.Multinode;

/// <summary>A versioned, bundled recipe. Install persists its resolved model, so Move uses the saved settings.</summary>
public sealed record InstallRecipe(string Id, string Title, string Source, string Arch, string ComputeCapability,
    MemoryModel MemoryModel, string LocalImage, string BuildScript, IReadOnlyDictionary<string, long> DownloadBytes, ModelDefinition Model)
{
    public string? UpgradeFrom { get; init; }
    public long ImageBytes { get; init; }
    public string RuntimeVersion => LocalImage[(LocalImage.LastIndexOf(':') + 1)..];
    public string? MirrorRepository { get; init; }
    public string? RuntimeVolume => Id == NemoChonkRecipe.Id ? NemoChonkRecipe.Volume : null;

    public static IReadOnlyList<InstallRecipe> Catalog { get; } = Load();

    public static InstallRecipe Find(string id) => Catalog.FirstOrDefault(recipe => recipe.Id == id)
        ?? throw new KeyNotFoundException($"Unknown install recipe '{id}'.");

    internal bool Matches(ModelDefinition model) =>
        model.Runtime == Model.Runtime && PinnedRecipeImage.ImageOf(model) == LocalImage &&
        PinnedRecipeImage.DigestOf(model) == PinnedRecipeImage.DigestOf(Model) &&
        model.Basalt?.ModelFile == Model.Basalt?.ModelFile && (LegacyGemma(model) ||
            model.LlamaCpp?.ModelFile == Model.LlamaCpp?.ModelFile && model.LlamaCpp?.ProjectorFile == Model.LlamaCpp?.ProjectorFile) &&
        model.LlamaCpp?.DraftModelFile == Model.LlamaCpp?.DraftModelFile &&
        model.Sources.Count == Model.Sources.Count &&
        model.Speculative?.Method == Model.Speculative?.Method && model.Speculative?.DraftModel == Model.Speculative?.DraftModel &&
        model.ModelPath == Model.ModelPath && Model.Sources.All(required => model.Sources.Any(s =>
            s.Kind == required.Kind && s.Folder == required.Folder && s.RepoId == required.RepoId && s.Revision == required.Revision &&
            (s.AllowPatterns ?? []).SequenceEqual(required.AllowPatterns ?? [], StringComparer.Ordinal)));

    // Stage a separate profile. The previous release keeps its placement, routing and lifecycle policy.
    public InstallRecipe WithSettingsFrom(ModelDefinition previous)
    {
        if (UpgradeFrom != previous.Id || previous.Runtime != Model.Runtime || previous.Id == Id)
            throw new MoveRefusedException("This release does not support an upgrade from that profile.");
        var candidate = previous with
        {
            Id = Model.Id, ServedName = Model.ServedName, InstallRecipeId = Id, Placement = null,
            AutoStart = false, StartOnRequest = false, StopToMakeRoom = false,
            Image = Model.Image, ImageDigest = Model.ImageDigest,
            Container = previous.Container is { } container && Model.Container is { } next
                ? container with { Image = next.Image, ImageDigest = next.ImageDigest, PinnedImageId = null, RegistryLogin = next.RegistryLogin }
                : Model.Container,
            LlamaCpp = previous.LlamaCpp is { } llama && Model.LlamaCpp is { } release
                ? llama with { Image = release.Image, ImageDigest = release.ImageDigest, Delivery = release.Delivery }
                : Model.LlamaCpp,
        };
        if (!Matches(candidate))
            throw new MoveRefusedException("The saved checkpoint or draft settings do not match this release. Install the bundled defaults separately.");
        return this with { Model = candidate };
    }

    private static bool LegacyGemma(ModelDefinition model) => model.Id == "midad-gemma4-12b" &&
        model.LlamaCpp is { ModelFile: "Midad-Gemma4-12B/gemma4-12b-it-qat.gguf", ProjectorFile: "Midad-Gemma4-12B/gemma4-12b-mmproj.gguf" };

    // Keep the running source on its short filenames until the verified target placement commits.
    internal static ModelDefinition OnTarget(ModelDefinition model)
    {
        if (model.InstallRecipeId != "midad-gemma4-12b" || !LegacyGemma(model)) return model;
        var files = Find(model.InstallRecipeId).Model.LlamaCpp!;
        return model with { LlamaCpp = model.LlamaCpp! with { ModelFile = files.ModelFile, ProjectorFile = files.ProjectorFile } };
    }

    internal static ModelDefinition AttachExisting(ModelDefinition model)
    {
        if (model.InstallRecipeId is not null || model.Id != NemoChonkRecipe.Id && !PinnedRecipeImage.Catalog.ContainsKey(model.Id))
            return model;

        var recipe = Find(model.Id);
        var candidate = model;
        if (model.Id is "midad-gemma4-12b" or "midad-bge-m3" && model.Sources.Count == 0)
            candidate = model with { Sources = recipe.Model.Sources };
        if (model.Id is "qwen38-27b-nvidia-nvfp4" or "muse-glimmer-15-30b-nvfp4-dflash2" && model.ImageDigest is null)
            candidate = model with { ImageDigest = recipe.Model.ImageDigest };
        return recipe.Matches(candidate) ? candidate with { InstallRecipeId = recipe.Id } : model;
    }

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
