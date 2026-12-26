using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.UnitTests.Web;
using MirbadLLM.Web;
using MirbadLLM.Web.Api;

#pragma warning disable CA1707 // underscore test names

namespace MirbadLLM.UnitTests.Benchmarking;

/// <summary>
/// Deleting one saved run (owner decision, phase 4): the store deletes exactly that run's file and nothing else, refuses an
/// id that is not a plain file name and a run that is not there, keeps the publication ledger; the delete is audited
/// (<see cref="AuditActions.RunDelete"/>) and reachable over <c>DELETE /api/models/{id}/benchmarks|tuning/{runId}</c>.
/// </summary>
public sealed class SavedRunDeleteTests : IAsyncDisposable
{
    private static readonly ModelDefinition Model = new() { Id = "qwen", ServedName = "Qwen", ModelPath = "Qwen", MemoryBudgetGiB = 44 };

    private readonly string _dataPath = Path.Combine(Path.GetTempPath(), "mirbadllm-rundelete-" + Guid.NewGuid().ToString("N"));
    private WebApplication? _app;

    public async ValueTask DisposeAsync()
    {
        if (_app is not null)
        {
            await _app.StopAsync(TestContext.Current.CancellationToken);
            await _app.DisposeAsync();
        }

        if (Directory.Exists(_dataPath))
        {
            Directory.Delete(_dataPath, recursive: true);
        }
    }

    private BenchmarkStore Store() => new(Options.Create(new MirbadLLMOptions { DataPath = _dataPath }));

    private static BenchmarkRun Bench(string id, string model = "qwen") =>
        new(id, model, BenchmarkOrigin.OnDemand, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, Model, null, null, "failed", false);

    private static TuningRun Tune(string id, string model = "qwen") =>
        new(id, model, TuningGoal.Balanced, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, TuningRunStatus.Completed, Model, [], null, null, null, []);

    private async Task<BenchmarkStore> SeedAsync()
    {
        var store = Store();
        var ct = TestContext.Current.CancellationToken;
        await store.SaveBenchmarkAsync(Bench("20261209T214000Z"), ct);
        await store.SaveBenchmarkAsync(Bench("20261202T100500Z"), ct);
        await store.SaveBenchmarkAsync(Bench("20261209T214000Z", "other"), ct);
        await store.SaveTuningAsync(Tune("20261209T221000Z"), ct);
        await store.RecordPublicationAsync("benchmark\nqwen\n20261209T214000Z", Guid.NewGuid(), DateTimeOffset.UtcNow, ct);
        return store;
    }

    [Fact]
    public async Task DeleteBenchmark_RemovesThatRunOnly_AndKeepsTheLedger()
    {
        var store = await SeedAsync();
        var ct = TestContext.Current.CancellationToken;

        Assert.True(store.DeleteBenchmark("qwen", "20261209T214000Z"));

        Assert.Equal(["20261202T100500Z"], (await store.ListBenchmarksAsync("qwen", ct)).Select(r => r.Id));
        Assert.Single(await store.ListBenchmarksAsync("other", ct));
        Assert.Single(await store.ListTuningAsync("qwen", ct));
        Assert.NotNull(await store.PublicationAsync("benchmark\nqwen\n20261209T214000Z", ct));
        Assert.False(store.DeleteBenchmark("qwen", "20261209T214000Z")); // already gone
    }

    [Fact]
    public async Task DeleteTuning_RemovesTheTuningRun_NotABenchmarkOfTheSameId()
    {
        var store = await SeedAsync();
        await store.SaveBenchmarkAsync(Bench("20261209T221000Z"), TestContext.Current.CancellationToken);

        Assert.True(store.DeleteTuning("qwen", "20261209T221000Z"));

        Assert.Empty(await store.ListTuningAsync("qwen", TestContext.Current.CancellationToken));
        Assert.Contains(await store.ListBenchmarksAsync("qwen", TestContext.Current.CancellationToken), r => r.Id == "20261209T221000Z");
        Assert.False(store.DeleteTuning("qwen", "20261209T221000Z"));
    }

    [Theory]
    [InlineData("qwen", "../other/20261209T214000Z")]
    [InlineData("qwen", "..\\other\\20261209T214000Z")]
    [InlineData("qwen", "")]
    [InlineData("qwen", "..")]
    [InlineData("qwen", "20261209T214000Z:stream")]
    [InlineData("..", "qwen/20261209T214000Z")]
    [InlineData("qwen/../other", "20261209T214000Z")]
    [InlineData("_invalid", "20261209T214000Z")]
    public async Task Delete_RefusesAnIdThatIsNotAPlainName_AndTouchesNothing(string model, string run)
    {
        var store = await SeedAsync();
        Assert.False(store.DeleteBenchmark(model, run));
        Assert.Equal(2, (await store.ListBenchmarksAsync("qwen", TestContext.Current.CancellationToken)).Count);
        Assert.Single(await store.ListBenchmarksAsync("other", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Delete_OfTheLastRun_DropsTheModelFromTheHistoryList()
    {
        var store = Store();
        await store.SaveBenchmarkAsync(Bench("20261209T214000Z", "solo"), TestContext.Current.CancellationToken);
        Assert.Contains("solo", store.ListHistoryModelIds());

        Assert.True(store.DeleteBenchmark("solo", "20261209T214000Z"));

        Assert.DoesNotContain("solo", store.ListHistoryModelIds());
    }

    [Fact]
    public async Task SavedRunDeletion_WritesOneRunDeleteLine_SucceededOrRefused()
    {
        await SeedAsync();
        var audit = new PerNodeApiTests.RecordingAuditLog();
        var services = new ServiceCollection().AddSingleton(Store()).AddSingleton<IAuditLog>(audit).BuildServiceProvider();

        Assert.True(await SavedRunDeletion.DeleteAsync(services, "admin:abc", "qwen", "20261209T221000Z", tuning: true, TestContext.Current.CancellationToken));
        Assert.False(await SavedRunDeletion.DeleteAsync(services, "admin:abc", "qwen", "missing", tuning: false, TestContext.Current.CancellationToken));

        var lines = audit.Lines;
        Assert.Equal(2, lines.Count);
        Assert.All(lines, l => Assert.Equal((AuditActions.RunDelete, "admin:abc", "qwen"), (l.Action, l.Actor, l.ModelId)));
        Assert.Equal((AuditResults.Succeeded, "20261209T221000Z", "tuning run: 0 results, 0 evidence items"), (lines[0].Result, lines[0].Target, lines[0].Detail));
        Assert.Equal((AuditResults.Refused, "missing", "benchmark run not found"), (lines[1].Result, lines[1].Target, lines[1].Detail));
    }

    [Fact]
    public async Task Api_DeletesARun_404sAMissingOne_AndAuditsBoth()
    {
        await SeedAsync();
        var audit = new PerNodeApiTests.RecordingAuditLog();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton(Store());
        builder.Services.AddSingleton<IAuditLog>(audit);
        _app = builder.Build();
        _app.MapJobApi();
        await _app.StartAsync(TestContext.Current.CancellationToken);
        var client = _app.GetTestClient();
        var ct = TestContext.Current.CancellationToken;

        using var deleted = await client.DeleteAsync(new Uri("/api/models/qwen/benchmarks/20261209T214000Z", UriKind.Relative), ct);
        using var again = await client.DeleteAsync(new Uri("/api/models/qwen/benchmarks/20261209T214000Z", UriKind.Relative), ct);
        using var tuning = await client.DeleteAsync(new Uri("/api/models/qwen/tuning/20261209T221000Z", UriKind.Relative), ct);
        using var escape = await client.DeleteAsync(new Uri("/api/models/qwen/benchmarks/..%2Fother%2F20261209T214000Z", UriKind.Relative), ct);

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        // A body, so the app's status-code pages leave the 404 alone (an empty one is re-executed as the Not found page).
        Assert.Contains("no such saved run", await again.Content.ReadAsStringAsync(ct), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NoContent, tuning.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, escape.StatusCode);
        Assert.Single(await Store().ListBenchmarksAsync("other", ct));
        Assert.Equal([AuditResults.Succeeded, AuditResults.Refused, AuditResults.Succeeded, AuditResults.Refused], audit.Lines.Select(l => l.Result));
        Assert.All(audit.Lines, l => Assert.Equal(AuditActions.RunDelete, l.Action));
    }
}
