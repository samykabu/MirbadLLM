using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;

#pragma warning disable CA1707 // underscore test names

namespace MirbadLLM.UnitTests.Benchmarking;

/// <summary>A failed trial's reason on the job page never shows the runtime's raw response body (review XC-05).</summary>
public sealed class PlainReasonTests
{
    [Theory]
    [InlineData("""The model returned HTTP 503: {"error":{"message":"The fake model is still loading","type":"server_error"}}""", "The model returned HTTP 503: The fake model is still loading.")]
    [InlineData("""The model returned HTTP 400: {"error":"context too long."}""", "The model returned HTTP 400: context too long.")]
    [InlineData("""The model returned HTTP 422: {"detail":"bad request"}""", "The model returned HTTP 422: bad request.")]
    [InlineData("""The model returned HTTP 500: {"code":7}""", "The model returned HTTP 500.")]
    [InlineData("The model returned HTTP 502: {not json", "The model returned HTTP 502: {not json")]
    [InlineData("The model returned HTTP 503: Service Unavailable", "The model returned HTTP 503: Service Unavailable")]
    [InlineData("Timed out after 600 s.", "Timed out after 600 s.")]
    [InlineData(null, null)]
    public void A_saved_error_reads_in_plain_words(string? saved, string? shown) =>
        Assert.Equal(shown, BenchmarkJobResults.PlainReason(saved));

    [Fact]
    public void A_failed_trial_cell_carries_the_plain_reason_and_the_record_keeps_the_raw_error()
    {
        const string raw = """The model returned HTTP 503: {"error":{"message":"Still loading"}}""";
        var revision = new ScenarioRevision(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, "S", "S", "Do it.");
        var alpha = new ModelDefinition { Id = "alpha", ServedName = "Alpha 8B", ModelPath = "Alpha", MemoryBudgetGiB = 20, MaxModelLen = 16_384, Placement = new ModelPlacement("node-a") };
        var plan = new ScenarioPlan([revision.Id], ["alpha"], [4096], 1, false);
        var job = new ScenarioJob(Guid.NewGuid(), plan, [], DateTimeOffset.UtcNow, "Failed", "Verified", "node-a");
        var run = new ScenarioExecution(Guid.NewGuid(), revision, alpha, DateTimeOffset.UtcNow, [new ScenarioTrial(4096, 1, null, raw)], "Failed", JobId: job.Id);

        var cell = BenchmarkJobResults.Build([job], [run], [revision], [], _ => false, _ => false)
            .SelectMany(g => g.Models).SelectMany(m => m.Scenarios).SelectMany(sc => sc.Cells).Single(c => c.State == TrialCellState.Failed);

        Assert.Equal(TrialCellState.Failed, cell.State);
        Assert.Equal("The model returned HTTP 503: Still loading.", cell.Reason);
        Assert.Equal(raw, cell.Trial!.Error);
    }
}
