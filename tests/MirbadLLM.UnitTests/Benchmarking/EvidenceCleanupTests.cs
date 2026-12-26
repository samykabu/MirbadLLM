using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.Orchestration.Recovery;
using MirbadLLM.UnitTests.Benchmarking.Fakes;
using MirbadLLM.UnitTests.Web;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using FakeModelRegistry = MirbadLLM.UnitTests.Orchestration.Fakes.FakeModelRegistry;

#pragma warning disable CA1707 // underscore test names

namespace MirbadLLM.UnitTests.Benchmarking;

/// <summary>
/// Deleting results, jobs, the board and scenarios for good, with what goes with them; archiving scenarios and saved runs;
/// what is in use is refused; one audit line each; a delete a crash cut short is finished by the next start.
/// </summary>
public sealed class EvidenceCleanupTests : IDisposable
{
    private static readonly ModelDefinition Model = new() { Id = "alpha", ServedName = "Alpha", ModelPath = "Alpha", MemoryBudgetGiB = 20 };

    private readonly string _dataPath = Path.Combine(Path.GetTempPath(), "mirbadllm-cleanup-" + Guid.NewGuid().ToString("N"));
    private readonly BenchmarkStore _store;
    private readonly PerNodeApiTests.RecordingAuditLog _audit = new();
    private readonly ServiceProvider _services;

    public EvidenceCleanupTests()
    {
        var options = Options.Create(new MirbadLLMOptions { DataPath = _dataPath, VllmImage = "default-image" });
        _store = new BenchmarkStore(options);
        var cluster = new FakeCluster();
        var jobs = new ModelJobService(new FakeModelRegistry().Add(Model), cluster, cluster, new FakeSuite(cluster), _store, new MaintenanceModeService(options),
            new FakeMetricsHistory(), new FakeGpu(0), new StartupTimeTracker(), options, new ModelJobOptions(), NullLogger<ModelJobService>.Instance, new ContainerNetworkTargets());
        _services = new ServiceCollection().AddSingleton(_store).AddSingleton(jobs).AddSingleton<IAuditLog>(_audit).BuildServiceProvider();
    }

    public void Dispose()
    {
        _services.Dispose();
        if (Directory.Exists(_dataPath)) Directory.Delete(_dataPath, recursive: true);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly ReviewCriterion Layout = new("Layout", "Broken", "Fine", "Clear");

    private static ScenarioTrial Ok(int repetition) => new(4096, repetition, new ScenarioSample(4, 0.5, 900, 351, "answer", "stop"), null);

    private Task<ScenarioRevision> ScenarioAsync(string title, Guid? id = null, ScenarioInput? input = null) =>
        _store.SaveReviewedRevisionAsync(id, title, "What it tests", "Do it", input is null ? null : [input], null,
            input is null ? null : new Dictionary<Guid, ScenarioInputData> { [input.Id] = new([1, 2, 3], new PreparedInput("text", null)) }, [Layout], Ct);

    private async Task<ScenarioJob> JobAsync(string evaluation, params ScenarioRevision[] revisions)
    {
        var job = new ScenarioJob(Guid.NewGuid(), new ScenarioPlan([.. revisions.Select(r => r.Revision)], ["alpha"], [4096], 2, PresetProtocol: false), [], DateTimeOffset.UtcNow, evaluation, "Verified", "node-a");
        await _store.SaveScenarioJobAsync(job);
        return job;
    }

    private async Task<ScenarioExecution> RunAsync(ScenarioRevision revision, ScenarioJob? job, int trials = 2)
    {
        var run = new ScenarioExecution(Guid.NewGuid(), revision, Model, DateTimeOffset.UtcNow, [.. Enumerable.Range(1, trials).Select(Ok)], "Completed", DateTimeOffset.UtcNow, JobId: job?.Id);
        await _store.SaveExecutionAsync(run);
        return run;
    }

    private Task<EvidenceRemoval> DeleteAsync(EvidenceKind kind, Guid id = default) =>
        EvidenceCleanup.DeleteAsync(_services, "admin:abc", new EvidenceTarget(kind, id), "the item", Ct);

    private Task<EvidenceRemoval> PreviewAsync(EvidenceKind kind, Guid id = default) =>
        _services.GetRequiredService<ModelJobService>().PreviewRemovalAsync(new EvidenceTarget(kind, id), Ct);

    private int Files(string folder) => Directory.EnumerateFiles(_dataPath, "*.json", SearchOption.AllDirectories).Count(f => f.Split(Path.DirectorySeparatorChar).Contains(folder));

    [Fact]
    public async Task DeletingAJob_TakesItsResultsAndReviews_AndNothingElse_WithOneAuditLine()
    {
        var scenario = await ScenarioAsync("Bakery");
        var job = await JobAsync("Completed", scenario);
        var other = await JobAsync("Completed", scenario);
        var run = await RunAsync(scenario, job);
        var kept = await RunAsync(scenario, other);
        await _store.RecordReviewAsync(run, run.Trials[0], "Reviewer", [4], "", false, ct: Ct);

        Assert.Equal(new EvidenceRemoval(1, 3, 1, 0, 0, 0, 0), await PreviewAsync(EvidenceKind.Job, job.Id));
        Assert.Equal(2, (await _store.ScenarioJobsAsync(Ct)).Count); // the preview changes nothing
        var removed = await DeleteAsync(EvidenceKind.Job, job.Id);

        Assert.Equal((1, 3, 1), (removed.Results, removed.Evidence, removed.Jobs));
        Assert.Equal(other.Id, Assert.Single(await _store.ScenarioJobsAsync(Ct)).Id);
        Assert.Equal(kept.Id, Assert.Single(await _store.ScenarioExecutionsAsync(Ct)).Id);
        Assert.Equal(0, Files("scenario-reviews"));
        Assert.Equal(0, Files("deletions"));
        Assert.Single(await _store.ScenarioRevisionsAsync(Ct));
        var line = Assert.Single(_audit.Lines);
        Assert.Equal((AuditActions.EvidenceDelete, AuditResults.Succeeded, "admin:abc", job.Id.ToString("N")), (line.Action, line.Result, line.Actor, line.Target));
        Assert.Equal("the item: 1 result, 3 evidence items, 1 job", line.Detail);

        Assert.True((await DeleteAsync(EvidenceKind.Job, job.Id)).Nothing); // already gone
        Assert.Equal(AuditResults.Refused, _audit.Lines[^1].Result);
    }

    [Fact]
    public async Task DeletingOneResult_KeepsItsJob_UntilTheLastOneGoes()
    {
        var first = await ScenarioAsync("First");
        var second = await ScenarioAsync("Second");
        var job = await JobAsync("Completed", first, second);
        var one = await RunAsync(first, job);
        var two = await RunAsync(second, job);

        var removed = await DeleteAsync(EvidenceKind.Result, one.Id);

        Assert.Equal((1, 2, 0), (removed.Results, removed.Evidence, removed.Jobs));
        Assert.Equal(two.Id, Assert.Single(await _store.ScenarioExecutionsAsync(Ct)).Id);
        var saved = Assert.Single(await _store.ScenarioJobsAsync(Ct));
        // The board does not show the deleted result as a trial that was not reached.
        var group = Assert.Single(BenchmarkJobResults.Build([saved], [two], await _store.ScenarioRevisionsAsync(Ct), [], _ => false, _ => false,
            new Dictionary<string, ModelDefinition> { ["alpha"] = Model }));
        Assert.Equal((2, 2), (group.TrialsDone, group.TrialsTotal));

        Assert.Equal(1, (await DeleteAsync(EvidenceKind.Result, two.Id)).Jobs);
        Assert.Empty(await _store.ScenarioJobsAsync(Ct));
    }

    [Theory]
    [InlineData("Queued")]
    [InlineData("Running")]
    public async Task WhatIsInUse_IsRefused_AndClearingTheBoardKeepsIt(string evaluation)
    {
        var scenario = await ScenarioAsync("Bakery");
        var busy = await JobAsync(evaluation, scenario);
        var run = await RunAsync(scenario, busy, 1);
        var done = await JobAsync("Completed", scenario);
        await RunAsync(scenario, done);
        await RunAsync(scenario, null, 1); // a record without a job

        foreach (var (kind, id) in new[] { (EvidenceKind.Job, busy.Id), (EvidenceKind.Result, run.Id), (EvidenceKind.Scenario, scenario.Id) })
        {
            var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => DeleteAsync(kind, id));
            Assert.Contains("running or waits for recovery", refused.Message, StringComparison.Ordinal);
            Assert.Equal((AuditResults.Refused, "the item: in use"), (_audit.Lines[^1].Result, _audit.Lines[^1].Detail));
        }

        Assert.Equal(3, (await _store.ScenarioExecutionsAsync(Ct)).Count);

        var cleared = await DeleteAsync(EvidenceKind.Board);
        Assert.Equal((2, 3, 1, 1), (cleared.Results, cleared.Evidence, cleared.Jobs, cleared.InUse));
        Assert.Equal(busy.Id, Assert.Single(await _store.ScenarioJobsAsync(Ct)).Id);
        Assert.Equal(run.Id, Assert.Single(await _store.ScenarioExecutionsAsync(Ct)).Id);
        Assert.Equal(AuditActions.EvidenceClear, _audit.Lines[^1].Action);
    }

    [Fact]
    public async Task DeletingAScenario_TakesItsRevisionsResultsAndEvidence_AndIsTakenOutOfSharedJobsAndSuites()
    {
        var file = new ScenarioInput(Guid.NewGuid(), "own.png", "image", "");
        var doomed = await ScenarioAsync("Doomed", input: file);
        var doomed2 = await ScenarioAsync("Doomed", doomed.Id, new ScenarioInput(Guid.NewGuid(), "next.png", "image", ""));
        var kept = await ScenarioAsync("Kept");
        var own = await JobAsync("Completed", doomed);
        var shared = await JobAsync("Completed", doomed2, kept);
        var run = await RunAsync(doomed, own);
        await RunAsync(doomed2, shared, 1);
        var keptRun = await RunAsync(kept, shared);
        await _store.RecordReviewAsync(run, run.Trials[0], "Reviewer", [4], "", false, ct: Ct);
        await _store.SaveSuiteAsync("Only it", [doomed.Revision], [4096], 1, false, Ct);
        var suite = await _store.SaveSuiteAsync("Both", [doomed2.Revision, kept.Revision], [4096], 1, false, Ct);
        Assert.Equal(2, Files("scenario-inputs"));

        var removed = await DeleteAsync(EvidenceKind.Scenario, doomed.Id);

        Assert.Equal(new EvidenceRemoval(2, 4, 1, 2, 2, 0, 0), removed);
        Assert.Equal(kept.Revision, Assert.Single(await _store.AllScenarioRevisionsAsync(Ct)).Revision);
        Assert.Equal(keptRun.Id, Assert.Single(await _store.ScenarioExecutionsAsync(Ct)).Id);
        Assert.Equal([kept.Revision], Assert.Single(await _store.ScenarioJobsAsync(Ct)).Plan.Revisions);
        var left = Assert.Single(await _store.ScenarioSuitesAsync(Ct));
        Assert.Equal(suite.Id, left.Id);
        Assert.Equal([kept.Revision], left.Revisions);
        Assert.Equal(0, Files("scenario-inputs"));
        Assert.Equal(0, Files("scenario-reviews"));
        Assert.Equal((AuditActions.ScenarioDelete, "the item: 2 results, 4 evidence items, 1 job, 2 revisions"), (Assert.Single(_audit.Lines).Action, _audit.Lines[0].Detail));
    }

    [Fact]
    public async Task ADeletedBuiltInScenario_IsNotInstalledAgainByTheNextStart()
    {
        await _store.InstallScenarioSuiteAsync(Ct);
        var preset = (await _store.ScenarioRevisionsAsync(Ct))[0];
        int before = (await _store.ScenarioRevisionsAsync(Ct)).Select(r => r.Id).Distinct().Count();

        await DeleteAsync(EvidenceKind.Scenario, preset.Id);
        await _store.InstallScenarioSuiteAsync(Ct);

        var after = await _store.AllScenarioRevisionsAsync(Ct);
        Assert.DoesNotContain(after, r => r.Id == preset.Id);
        Assert.Equal(before - 1, after.Select(r => r.Id).Distinct().Count());
    }

    [Fact]
    public async Task ADeleteCutShort_IsFinishedByTheNextStart()
    {
        var scenario = await ScenarioAsync("Bakery");
        var job = await JobAsync("Completed", scenario);
        var run = await RunAsync(scenario, job);
        string root = Path.GetDirectoryName(Path.GetDirectoryName(Directory.EnumerateFiles(_dataPath, job.Id.ToString("N") + ".json", SearchOption.AllDirectories).Single())!)!;
        // The state a crash leaves: the delete is written down, one of its two files is gone.
        string[] files = [Path.Combine("scenario-executions", run.Id.ToString("N") + ".json"), Path.Combine("scenario-jobs", job.Id.ToString("N") + ".json")];
        Directory.CreateDirectory(Path.Combine(root, "deletions"));
        await File.WriteAllTextAsync(Path.Combine(root, "deletions", Guid.NewGuid().ToString("N") + ".json"),
            JsonSerializer.Serialize(new { Files = files, Rewrites = new Dictionary<string, JsonElement>() }, BenchmarkStore.JsonOptions), Ct);
        File.Delete(Path.Combine(root, files[0]));

        await _store.FinishDeletionsAsync(Ct);

        Assert.Empty(await _store.ScenarioJobsAsync(Ct));
        Assert.Empty(await _store.ScenarioExecutionsAsync(Ct));
        Assert.Equal(0, Files("deletions"));
    }

    [Fact]
    public async Task AnArchivedScenario_LeavesTheList_KeepsItsResults_AndComesBack_Audited()
    {
        var scenario = await ScenarioAsync("Bakery");
        await RunAsync(scenario, await JobAsync("Completed", scenario));

        await EvidenceCleanup.ArchiveScenarioAsync(_services, "admin:abc", scenario.Id, "Bakery", archive: true);
        Assert.Empty(await _store.ScenarioRevisionsAsync(Ct));
        Assert.True(_store.IsScenarioArchived(scenario.Id));
        Assert.Single(await _store.ScenarioExecutionsAsync(Ct));

        await EvidenceCleanup.ArchiveScenarioAsync(_services, "admin:abc", scenario.Id, "Bakery", archive: false);
        Assert.Single(await _store.ScenarioRevisionsAsync(Ct));
        Assert.Equal([(AuditActions.ScenarioArchive, AuditResults.Succeeded), (AuditActions.ScenarioUnarchive, AuditResults.Succeeded)], _audit.Lines.Select(l => (l.Action, l.Result)));
    }

    [Fact]
    public async Task AnArchivedRun_LeavesTheDefaultList_KeepsItsFields_AndComesBack_Audited()
    {
        const string id = "20261209T214000Z";
        await _store.SaveBenchmarkAsync(new BenchmarkRun(id, "alpha", BenchmarkOrigin.OnDemand, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, Model, null, Results.Make(48.2, 612), null, false), Ct);
        string file = Directory.EnumerateFiles(_dataPath, id + ".json", SearchOption.AllDirectories).Single();
        // A field this version does not know, as a newer one could have saved.
        await File.WriteAllTextAsync(file, (await File.ReadAllTextAsync(file, Ct)).TrimEnd().TrimEnd('}') + ",\"fromTheFuture\":1}", Ct);

        Assert.True(await EvidenceCleanup.ArchiveRunAsync(_services, "admin:abc", "alpha", id, tuning: false, archive: true));
        Assert.Empty(await _store.ListBenchmarksAsync("alpha", Ct));
        var archived = Assert.Single(await _store.ListAllBenchmarksAsync("alpha", Ct));
        Assert.True(archived.Archived);
        Assert.NotNull(archived.Result);
        Assert.Contains("fromTheFuture", await File.ReadAllTextAsync(file, Ct), StringComparison.Ordinal);

        // A backup carries the flag, and a restore on another master keeps the run archived.
        string other = Path.Combine(_dataPath, "restored");
        await BackupHistoryFiles.ImportAsync(other, BackupHistoryFiles.Export(_dataPath, new Dictionary<string, double>()), Ct);
        var restored = new BenchmarkStore(Options.Create(new MirbadLLMOptions { DataPath = other }));
        Assert.Empty(await restored.ListBenchmarksAsync("alpha", Ct));
        Assert.True(Assert.Single(await restored.ListAllBenchmarksAsync("alpha", Ct)).Archived);
        Directory.Delete(other, recursive: true);

        Assert.True(await EvidenceCleanup.ArchiveRunAsync(_services, "admin:abc", "alpha", id, tuning: false, archive: false));
        Assert.Single(await _store.ListBenchmarksAsync("alpha", Ct));
        Assert.DoesNotContain("archived", await File.ReadAllTextAsync(file, Ct), StringComparison.Ordinal);
        Assert.False(await EvidenceCleanup.ArchiveRunAsync(_services, "admin:abc", "alpha", "../alpha/" + id, tuning: false, archive: true));
        Assert.Equal([(AuditActions.RunArchive, AuditResults.Succeeded), (AuditActions.RunUnarchive, AuditResults.Succeeded), (AuditActions.RunArchive, AuditResults.Refused)],
            _audit.Lines.Select(l => (l.Action, l.Result)));
    }

    [Fact]
    public async Task AViewer_IsRefusedByEveryAction_NothingChanges_AndTheRefusalIsAudited()
    {
        var scenario = await ScenarioAsync("Bakery");
        await RunAsync(scenario, await JobAsync("Completed", scenario));

        using (RoleGate.Enter(UserRole.Viewer))
        {
            await Assert.ThrowsAsync<RoleRequiredException>(() => DeleteAsync(EvidenceKind.Board));
            await Assert.ThrowsAsync<RoleRequiredException>(() => DeleteAsync(EvidenceKind.Scenario, scenario.Id));
            await Assert.ThrowsAsync<RoleRequiredException>(() => EvidenceCleanup.ArchiveScenarioAsync(_services, "user:v", scenario.Id, "Bakery", archive: true));
            await Assert.ThrowsAsync<RoleRequiredException>(() => EvidenceCleanup.ArchiveRunAsync(_services, "user:v", "alpha", "x", tuning: false, archive: true));
            await Assert.ThrowsAsync<RoleRequiredException>(() => EvidenceCleanup.ClearModelErrorAsync(_services, "user:v", "alpha"));
        }

        Assert.Single(await _store.ScenarioRevisionsAsync(Ct));
        Assert.Single(await _store.ScenarioJobsAsync(Ct));
        Assert.All(_audit.Lines, l => Assert.Equal(AuditResults.Refused, l.Result));
    }
}
