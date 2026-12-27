using System.Text.Json;
using System.Text.Json.Serialization;
using MirbadLLM.Core;

namespace MirbadLLM.Agent.Contracts;

/// <summary>Only exact image pairs from shipped recipes qualify for automatic staging.</summary>
public sealed record PinnedRecipeImage(string Id, string LocalImage, string? MirrorRepository, ModelDefinition Model)
{
    public string Digest => DigestOf(Model)!;
    public string Feature => $"recipe.image.{Id}";
    public static string? DigestOf(ModelDefinition model) => model.Runtime switch
    {
        RuntimeKind.Vllm => model.ImageDigest,
        RuntimeKind.LlamaCpp => model.LlamaCpp?.ImageDigest,
        _ => model.Container?.ImageDigest,
    };

    public static string? ImageOf(ModelDefinition model) => model.Runtime switch
    {
        RuntimeKind.Vllm => model.Image,
        RuntimeKind.LlamaCpp => model.LlamaCpp?.Image,
        _ => model.Container?.Image,
    };

    public static IReadOnlyDictionary<string, PinnedRecipeImage> Catalog { get; } = Load();

    private static Dictionary<string, PinnedRecipeImage> Load()
    {
        var assembly = typeof(PinnedRecipeImage).Assembly;
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
        return assembly.GetManifestResourceNames().Where(name => name.StartsWith("install-recipe.runtime-", StringComparison.Ordinal))
            .Select(name =>
            {
                using var stream = assembly.GetManifestResourceStream(name)!;
                var recipe = JsonSerializer.Deserialize<PinnedRecipeImage>(stream, json) ?? throw new InvalidDataException(name);
                if (recipe.Model.Id != recipe.Id || ImageOf(recipe.Model) != recipe.LocalImage || string.IsNullOrWhiteSpace(recipe.Digest))
                    throw new InvalidDataException(name);
                return recipe;
            }).ToDictionary(recipe => recipe.Id, StringComparer.Ordinal);
    }
}
