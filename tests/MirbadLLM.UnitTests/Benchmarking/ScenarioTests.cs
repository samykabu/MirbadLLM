using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;

namespace MirbadLLM.UnitTests.Benchmarking;

public sealed class ScenarioTests
{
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
            Assert.Null(new ScenarioSample(1, null, null, null, "CSV").DecodeTokensPerSecond);
        }
        finally { root.Delete(true); }
    }
}
