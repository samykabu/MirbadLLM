using System.Text.Json;
using System.Text.Json.Serialization;
using MirbadLLM.Core;

namespace MirbadLLM.Orchestration.Multinode;

/// <summary>A versioned, bundled recipe. Install persists its resolved model, so Move uses the saved settings.</summary>
public sealed record InstallRecipe(string Id, string Title, string Source, string Arch, string ComputeCapability,
    MemoryModel MemoryModel, string LocalImage, string BuildScript, IReadOnlyDictionary<string, long> DownloadBytes, ModelDefinition Model)
{
    public static IReadOnlyList<InstallRecipe> Catalog { get; } = Load();

    public static InstallRecipe Find(string id) => Catalog.FirstOrDefault(recipe => recipe.Id == id)
        ?? throw new KeyNotFoundException($"Unknown install recipe '{id}'.");

    private static InstallRecipe[] Load()
    {
        var assembly = typeof(InstallRecipe).Assembly;
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
        return assembly.GetManifestResourceNames().Where(name => name.StartsWith("install-recipe.", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal).Select(name =>
            {
                using var stream = assembly.GetManifestResourceStream(name)!;
                return JsonSerializer.Deserialize<InstallRecipe>(stream, json) ?? throw new InvalidDataException(name);
            }).ToArray();
    }
}

public sealed record RecipeRequirement(string Item, string State, string Detail, bool Blocks = false);
public sealed record RecipePreview(string RecipeId, string NodeId, IReadOnlyList<RecipeRequirement> Requirements)
{
    public bool CanPrepare => Requirements.All(item => !item.Blocks);
}
