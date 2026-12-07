using Microsoft.Extensions.Logging.Abstractions;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;

namespace MirbadLLM.UnitTests.Benchmarking;

public sealed class FirstReadySweepIsolationTests
{
    [Fact]
    public async Task StatusTimeoutDoesNotEscapeAndNextSweepRuns()
    {
        var runtime = new InterruptibleRuntime();
        using var qualifier = new FirstReadyQualifier(
            new Orchestration.Fakes.FakeModelRegistry(), runtime, null!, null!, new(),
            NullLogger<FirstReadyQualifier>.Instance);
        var ct = TestContext.Current.CancellationToken;

        await qualifier.SweepAsync(ct);
        await qualifier.SweepAsync(ct);

        Assert.Equal(2, runtime.ListCalls);
    }

    private sealed class InterruptibleRuntime : IModelRuntime
    {
        public int ListCalls { get; private set; }

        public Task<IReadOnlyList<ModelStatus>> ListStatusAsync(CancellationToken ct = default) =>
            ++ListCalls == 1
                ? Task.FromException<IReadOnlyList<ModelStatus>>(new TaskCanceledException("Agent transport timed out."))
                : Task.FromResult<IReadOnlyList<ModelStatus>>([]);

        public Task<ModelStatus> GetStatusAsync(string id, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<ModelStatus> StartAsync(string id, bool force = false, CancellationToken ct = default) => throw new NotSupportedException();
        public Task StopAsync(string id, CancellationToken ct = default) => throw new NotSupportedException();
        public IAsyncEnumerable<string> StreamLogsAsync(string id, int tail = 200, bool follow = true, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }
}
