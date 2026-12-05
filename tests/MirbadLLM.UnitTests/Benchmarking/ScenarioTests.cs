using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;

namespace MirbadLLM.UnitTests.Benchmarking;

public sealed class ScenarioTests
{
    [Fact]
    public async Task RevisedRatingReplacesEarlierCommentAndScore()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var store = new BenchmarkStore(Options.Create(new MirbadLLMOptions { DataPath = root.FullName }));
            var now = DateTimeOffset.UtcNow;
            var revision = new ScenarioRevision(Guid.NewGuid(), Guid.NewGuid(), now, "Game", "", "Play", Rubric: [new("Controls", "Broken", "Usable", "Smooth")]);
            var trial = new ScenarioTrial(4096, 1, new ScenarioSample(1, .1, 2, 4, "Game"), null);
            var model = new ModelDefinition { Id = "one", ServedName = "One", ModelPath = "one" };
            var run = new ScenarioExecution(Guid.NewGuid(), revision, model, now, [trial], "Completed", now);
            var ct = TestContext.Current.CancellationToken;
            await store.RecordReviewAsync(run, trial, "Reviewer", [2], "Old", true, ct: ct);
            await store.RecordReviewAsync(run, trial, "reviewer", [5], "Private", false, ct: ct);
            var summary = await store.SummarizeReviewsAsync(run, trial, ct);
            Assert.Equal(1, summary.Reviewers);
            Assert.Equal(5d, Assert.Single(summary.Criteria).Mean);
            Assert.Empty(summary.Comments);
        }
        finally { root.Delete(true); }
    }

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
    public void SharingUsesTrialHardwareAndTheSelectedCatalogFamily()
    {
        var now = DateTimeOffset.UtcNow;
        var first = new BenchmarkProvenance {NodeId = "hidden", Gpus = [new ProvenanceGpu("hidden","GPU A")]};
        var next = first with {Gpus = [new ProvenanceGpu("hidden","GPU B")]};
        var trial = new ScenarioTrial(8192,1,new ScenarioSample(1,.5,10,4,"private response"),null,next);
        var run = new ScenarioExecution(Guid.NewGuid(),new ScenarioRevision(Guid.NewGuid(),Guid.NewGuid(),now,"title","desc","prompt"),
            new ModelDefinition {Id="hidden",ServedName="gemma-q4",ModelPath="hidden"},now,[trial],"Completed",now,Provenance:first);
        string json = BenchmarkPublicationPreview.WithFamily(ScenarioPublication.Preview(run,trial,false,false),"Gemma 3 12B");
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        Assert.Equal("GPU B",doc.RootElement.GetProperty("hardware")[0].GetString());
        Assert.Equal("Gemma 3 12B",doc.RootElement.GetProperty("family").GetString());
        Assert.DoesNotContain("hidden",json);
        Assert.DoesNotContain("private response",json);
        Assert.False(doc.RootElement.TryGetProperty("comparison", out _));
        var measured = trial with { Sample = trial.Sample! with { FixtureHash = new string('a',64), FinishReason = "length" } };
        using var shared = System.Text.Json.JsonDocument.Parse(ScenarioPublication.Preview(
            run with { Trials = [measured] }, measured, false, false, conclusion: "  Check the last field  "));
        var comparison = shared.RootElement.GetProperty("comparison");
        Assert.True(comparison.GetProperty("truncated").GetBoolean());
        Assert.Equal(1, comparison.GetProperty("trials").GetInt32());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, comparison.GetProperty("noisy").ValueKind);
        Assert.Equal("Check the last field", shared.RootElement.GetProperty("conclusion").GetString());
        var privateFixture = run.Scenario with { Inputs = [new(Guid.NewGuid(), "invoice.csv", "text", "")] };
        using var redacted = System.Text.Json.JsonDocument.Parse(ScenarioPublication.Preview(run with { Scenario = privateFixture }, measured, false, false));
        Assert.False(redacted.RootElement.TryGetProperty("comparison", out _));
    }

    [Fact]
    public void OnlySafeStructuredFilesBecomeZipEntries()
    {
        Assert.Empty(ScenarioPublication.Files("""{"files":[{"name":"../outside","content":"x"}]}"""));
        Assert.Empty(ScenarioPublication.Files("""{"files":[{"name":"bad.bin","base64":"!!"}]}"""));
        var binary = ScenarioPublication.Files("""{"files":[{"name":"image.bin","base64":"AP8="}]}""");
        using var binaryZip = new System.IO.Compression.ZipArchive(new MemoryStream(ScenarioPublication.Zip(binary)));
        using var entry = Assert.Single(binaryZip.Entries).Open();
        Assert.Equal(0,entry.ReadByte());
        Assert.Equal(255,entry.ReadByte());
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
