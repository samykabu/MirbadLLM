using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;

#pragma warning disable CA1707 // underscore test names

namespace MirbadLLM.UnitTests.Benchmarking;

/// <summary>A failed trial's reason on the job page never shows the runtime's raw response body (review XC-05).</summary>
public sealed class PlainReasonTests
{
    [Theory]
    [InlineData("""The model returned HTTP 503: {"error":{"message":"The fake model is still loading","type":"server_error"}}""", "The model returned HTTP 503: The fake model is still loading")]
    [InlineData("""The model returned HTTP 400: {"error":"context too long."}""", "The model returned HTTP 400: context too long.")]
    [InlineData("""The model returned HTTP 422: {"detail":"bad request"}""", "The model returned HTTP 422: bad request")]
    [InlineData("""The model returned HTTP 500: {"code":7}""", "The model returned HTTP 500")]
    [InlineData("The model returned HTTP 502: {not json", "The model returned HTTP 502: {not json")]
    [InlineData("The model returned HTTP 503: Service Unavailable", "The model returned HTTP 503: Service Unavailable")]
    [InlineData("Timed out after 600 s.", "Timed out after 600 s.")]
    [InlineData(null, null)]
    public void A_saved_error_reads_in_plain_words(string? saved, string? shown) =>
        Assert.Equal(shown, BenchmarkJobResults.PlainReason(saved));

    [Theory]
    [InlineData("System.InvalidOperationException: The node refused the start.\n   at MirbadLLM.Orchestration.Benchmarking.ModelJobService.BeginAsync(JobKind kind)\n   at System.Runtime.CompilerServices.TaskAwaiter.ThrowForNonSuccess(Task task)", "The node refused the start.")]
    [InlineData("The serving set was not put back. ---> System.IO.IOException: C:\\data\\x.json is locked\n   at System.IO.File.Open(String path)\n   --- End of inner exception stack trace ---", "The serving set was not put back.")]
    [InlineData("System.Net.Http.HttpRequestException (0x80004005): Connection refused", "Connection refused")]
    [InlineData("Alpha 8B: TaskCanceledException: The operation was canceled.", "Alpha 8B: The operation was canceled.")]
    [InlineData("   at MirbadLLM.Web.Foo.Bar() in /src/Foo.cs:line 12\n--- End of stack trace from previous location ---", "The server log has the details.")]
    [InlineData("System.InvalidOperationException: The model returned HTTP 503: {\"error\":{\"message\":\"Still loading\"}}", "The model returned HTTP 503: Still loading")]
    [InlineData("Alpha 8B did not return to Ready within 300 s. Check it on the Dashboard.", "Alpha 8B did not return to Ready within 300 s. Check it on the Dashboard.")]
    public void A_saved_note_from_before_the_change_shows_no_exception_text(string saved, string shown)
    {
        string? plain = BenchmarkJobResults.PlainReason(saved);

        Assert.Equal(shown, plain);
        Assert.DoesNotContain("Exception", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("   at ", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("--->", plain, StringComparison.Ordinal);
    }

    [Fact]
    public void A_job_saves_the_cause_in_plain_words_never_a_foreign_exceptions_message()
    {
        Assert.Equal("A file on this host could not be read or written.", BenchmarkJobResults.PlainCause(Thrown(new IOException(@"C:\secret\jobs.json is locked"))));
        Assert.Equal("A file on this host could not be read or written.", BenchmarkJobResults.PlainCause(Thrown(new UnauthorizedAccessException("Access to C:\\secret is denied."))));
        Assert.Equal("A call was answered with HTTP 503.", BenchmarkJobResults.PlainCause(Thrown(new HttpRequestException("Response status code does not indicate success: 503", null, System.Net.HttpStatusCode.ServiceUnavailable))));
        Assert.Equal("A node or the model could not be reached.", BenchmarkJobResults.PlainCause(Thrown(new HttpRequestException("No such host is known. (node-a:8080)"))));
        Assert.Equal("A call did not answer in time.", BenchmarkJobResults.PlainCause(Thrown(new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout of 100 seconds elapsing."))));
        Assert.Equal("An answer or a saved record could not be read.", BenchmarkJobResults.PlainCause(Thrown(new System.Text.Json.JsonException("'<' is an invalid start of a value. Path: $ | LineNumber: 0"))));

        // A framework InvalidOperationException is not the product's sentence: it is thrown outside MirbadLLM code.
        var framework = Assert.ThrowsAny<InvalidOperationException>(() => Array.Empty<int>().First());
        Assert.Equal("An unexpected error stopped it. The server log has the details.", BenchmarkJobResults.PlainCause(framework));
        Assert.Equal("An unexpected error stopped it. The server log has the details.", BenchmarkJobResults.PlainCause(new InvalidOperationException("never thrown")));
    }

    [Fact]
    public void The_products_own_refusal_keeps_its_sentence()
    {
        Assert.Equal("A benchmark on node-a is awaiting serving-set recovery.",
            BenchmarkJobResults.PlainCause(Thrown(new InvalidOperationException("A benchmark on node-a is awaiting serving-set recovery."))));
        Assert.Equal("The model returned HTTP 503: Still loading",
            BenchmarkJobResults.PlainCause(Thrown(new BenchmarkRequestException(503, """{"error":{"message":"Still loading"}}"""))));
    }

    private static Exception Thrown(Exception exception)
    {
        try
        {
            throw exception;
        }
        catch (Exception caught)
        {
            return caught;
        }
    }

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
        Assert.Equal("The model returned HTTP 503: Still loading", cell.Reason);
        Assert.Equal(raw, cell.Trial!.Error);
    }

    [Fact]
    public void A_job_saved_before_the_change_reads_through_the_one_shared_cleanup_and_its_file_is_not_rewritten()
    {
        // Owner decision 3 on phase 3: records saved before jobs stopped saving exception text are shown cleaned, never the stack or type name.
        const string stack = "System.IO.IOException: The node did not answer.\n   at MirbadLLM.Orchestration.Benchmarking.ModelJobService.RunAsync()";
        var revision = new ScenarioRevision(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, "S", "S", "Do it.");
        var alpha = new ModelDefinition { Id = "alpha", ServedName = "Alpha 8B", ModelPath = "Alpha", MemoryBudgetGiB = 20, MaxModelLen = 16_384, Placement = new ModelPlacement("node-a") };
        var plan = new ScenarioPlan([revision.Revision], ["alpha"], [4096], 1, false);
        var job = new ScenarioJob(Guid.NewGuid(), plan, [], DateTimeOffset.UtcNow, "Failed", "Recovery required", "node-a", Note: stack, RecoveryNote: stack,
            Baselines: [new ScenarioBaseline("alpha", 4096, null, stack)], Outcomes: [new ScenarioModelOutcome("alpha", "Alpha 8B", "Failed", stack)]);
        var run = new ScenarioExecution(Guid.NewGuid(), revision, alpha, DateTimeOffset.UtcNow, [], "Failed", Note: stack, JobId: job.Id);

        var group = Assert.Single(BenchmarkJobResults.Build([job], [run], [revision], [], _ => false, _ => false));

        var shown = group.Job!;
        Assert.Equal("The node did not answer.", shown.Note);
        Assert.Equal("The node did not answer.", shown.RecoveryNote);
        Assert.Equal("The node did not answer.", Assert.Single(shown.Outcomes!).Reason);
        Assert.Equal("The node did not answer.", Assert.Single(shown.Baselines!).Error);
        Assert.Equal("The node did not answer.", group.Models.Single().Scenarios.Single().Execution!.Note);
        Assert.Equal("The node did not answer.", group.Models.Single().RestorationNote); // the board's restoration line reads the same note
        Assert.Equal(stack, job.Note); // the saved record is not changed
        Assert.Same(job.Plan, shown.Plan);
    }

    [Fact]
    public void A_saved_runs_failure_cause_goes_through_the_same_cleanup()
    {
        Assert.Equal("Connection refused", ModelJobService.FailureCause("System.Net.Http.HttpRequestException (0x80004005): Connection refused\n   at MirbadLLM.Agent.AgentClient.SendAsync()"));
        Assert.Equal("Alpha 8B did not return to Ready within 300 s.", ModelJobService.FailureCause("Alpha 8B did not return to Ready within 300 s."));
        Assert.Equal("no details were reported.", ModelJobService.FailureCause(null));
    }
}
