using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;

namespace MirbadLLM.UnitTests.Benchmarking;

public sealed class ScenarioTests
{
    [Fact]
    public void RecipeRoundTripRequiresPinnedModelAndBuild()
    {
        var model = new ModelDefinition {Id = "private", ServedName = "Gemma", ModelPath = "private-folder",
            Sources = [new ModelSource("org/gemma", "private-folder", new string('a', 40))]};
        var provenance = new BenchmarkProvenance {NodeId = "private-node", ImageDigest = "sha256:" + new string('b', 64)};
        var recipe = Assert.IsType<DeploymentRecipe>(DeploymentRecipe.From(model, provenance));
        var json = System.Text.Json.JsonSerializer.Serialize(recipe, BenchmarkStore.JsonOptions);
        Assert.Equal(recipe, DeploymentRecipe.Parse(json));
        Assert.DoesNotContain("private", json);
        Assert.Null(DeploymentRecipe.From(model with {Sources = [new ModelSource("org/gemma", "private-folder", "main")]}, provenance));
        Assert.Null(DeploymentRecipe.From(model with {ExtraArgs = ["--custom"]}, provenance));
        Assert.Throws<System.Text.Json.JsonException>(() => DeploymentRecipe.Parse(json.Insert(1, "\"extraArgs\": [],")));
    }

    [Fact]
    public void OnlySafeStructuredFilesBecomeZipEntries()
    {
        Assert.Empty(ScenarioPublication.Files("""{"files":[{"name":"../outside","content":"x"}]}"""));
        var files = ScenarioPublication.Files("""{"files":[{"name":"out.csv","content":"invoice,42"}]}""");
        using var stream = new MemoryStream(ScenarioPublication.Zip(files));
        using var zip = new System.IO.Compression.ZipArchive(stream);
        Assert.Equal("out.csv", Assert.Single(zip.Entries).FullName);
    }

    [Fact]
    public async Task SavedRevisionsRetainExactPrompts()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var store = new BenchmarkStore(Options.Create(new MirbadLLMOptions { DataPath = root.FullName }));
            var first = await store.SaveRevisionAsync(null, "CSV", "Extract invoices", "Extract A", TestContext.Current.CancellationToken);
            var second = await store.SaveRevisionAsync(first.Id, first.Title, first.Description, "Extract B", TestContext.Current.CancellationToken);
            var history = await store.ScenarioRevisionsAsync(TestContext.Current.CancellationToken);
            Assert.Contains(first, history);
            Assert.Contains(second, history);
            Assert.NotEqual(first.Revision, second.Revision);
            store.ArchiveScenario(first.Id);
            Assert.Empty(await store.ScenarioRevisionsAsync(TestContext.Current.CancellationToken));
            Assert.Null(new ScenarioSample(1, null, null, null, "CSV").DecodeTokensPerSecond);
        }
        finally { root.Delete(true); }
    }
}
