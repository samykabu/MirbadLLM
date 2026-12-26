using Bunit;
using TestContext = Xunit.TestContext;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.Orchestration.Multinode;
using MirbadLLM.UnitTests.Benchmarking.Fakes;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Layout;
using MirbadLLM.Web.Components.Pages;
using FakeModelRegistry = MirbadLLM.UnitTests.Orchestration.Fakes.FakeModelRegistry;

#pragma warning disable CA1707 // underscore test names

namespace MirbadLLM.UnitTests.Benchmarking;

/// <summary>
/// The benchmark/tuning runner with fakes: one job at a time, the maintenance window around every job,
/// restart → Ready → benchmark → next candidate, failed candidates recorded with their cause, cancel restoring
/// the saved definition, persistence, draining and the GPU idle check.
/// </summary>
public sealed class ModelJobServiceTests : IDisposable
{
    private readonly string _dataPath = Path.Combine(Path.GetTempPath(), "mirbadllm-jobs-" + Guid.NewGuid().ToString("N"));

    private static readonly ModelDefinition Saved = new()
    {
        Id = "qwen",
        ServedName = "Qwen",
        ModelPath = "Qwen-NVFP4",
        MemoryBudgetGiB = 44,
        MaxModelLen = 262_144,
        MaxNumSeqs = 16,
        Speculative = new SpeculativeDecoding("mtp", 2),
        CudaGraphMode = "PIECEWISE",
    };

    private static readonly ModelFolderInspection WithMtp = new(
        "Qwen-NVFP4", "Qwen3_5ForConditionalGeneration", 262_144, "NVFP4", 24, MaySupportMtp: true,
        new ModelFolderSuggestion("Qwen", "qwen3_coder", "qwen3", null, 44, ""), KvBytesPerToken: 32_768);

    private sealed record Harness(
        ModelJobService Jobs, FakeCluster Cluster, FakeSuite Suite, FakeModelRegistry Registry,
        MaintenanceModeService Maintenance, BenchmarkStore Store, FakeMetricsHistory History);

    public void Dispose()
    {
        if (Directory.Exists(_dataPath))
        {
            Directory.Delete(_dataPath, recursive: true);
        }
    }

    private Harness Create(double? gpu = 2, ModelFolderInspection? inspection = null, TimeSpan? drainTimeout = null, double? free = null,
        Func<string, NodeFitRequest, CancellationToken, Task<NodeFitResult?>>? fit = null, IRouterStats? routerStats = null, IOwnershipStore? ownership = null,
        TimeSpan? settle = null, ILogger<ModelJobService>? logger = null)
    {
        var registry = new FakeModelRegistry().Add(Saved);
        var cluster = new FakeCluster().Running(Saved);
        var suite = new FakeSuite(cluster);
        var options = Options.Create(new MirbadLLMOptions { DataPath = _dataPath, UseContainerNetwork = true, VllmImage = "default-image" });
        var maintenance = new MaintenanceModeService(options);
        var store = new BenchmarkStore(options);
        var history = new FakeMetricsHistory();
        var jobs = new ModelJobService(
            registry, cluster, cluster, suite, store, maintenance, history, new FakeGpu(gpu), new StartupTimeTracker(), options,
            new ModelJobOptions
            {
                PollInterval = TimeSpan.FromMilliseconds(1),
                DrainTimeout = drainTimeout ?? TimeSpan.FromMilliseconds(30),
                GpuIdleSampleDuration = TimeSpan.FromMilliseconds(3),
                GpuIdleSampleInterval = TimeSpan.FromMilliseconds(1),
                CandidateStartTimeout = TimeSpan.FromSeconds(10),
                MemorySettleTimeout = settle ?? TimeSpan.FromSeconds(5),
            },
            logger ?? NullLogger<ModelJobService>.Instance,
            new ContainerNetworkTargets(),
            _ => inspection ?? WithMtp,
            scenarioFit: fit ?? ((node, request, _) => Task.FromResult<NodeFitResult?>(free is { } available ? new()
            {
                NodeId = node, Model = MemoryModel.Unified, FreeGiB = available, NeedGiB = request.Definition!.MemoryBudgetGiB,
                Fits = available >= request.Definition.MemoryBudgetGiB, FitsPhysicalCapacity = true, Message = $"{available} GiB free"
            } : null)),
            scenarioRouterStats: routerStats ?? new IdleRouter(),
            ownership: ownership);
        return new Harness(jobs, cluster, suite, registry, maintenance, store, history);
    }

    private sealed class IdleRouter : IRouterStats
    {
        public IReadOnlyList<RouterModelStats> Snapshot() => [];
    }

    private sealed class ContendedRouter : IRouterStats
    {
        public bool InFlight { get; set; }
        public IReadOnlyList<RouterModelStats> Snapshot() => [new("Serving chat", 0, 0, InFlight ? 1 : 0)];
    }

    private static BunitContext RenderConsole(Harness h)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(h.Store);
        ctx.Services.AddSingleton(h.Jobs);
        ctx.Services.AddSingleton<IModelRegistry>(h.Registry);
        ctx.Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        ctx.Services.AddHttpClient();
        ctx.Services.AddSingleton<AlmanacPublisher>();
        return ctx;
    }

    [Fact]
    public async Task BenchmarkLibraryFiltersTheSameFamilyByMeasuredHardware()
    {
        var h = Create();
        var ct = TestContext.Current.CancellationToken;
        var revision = await h.Store.SaveRevisionAsync(null, "Literacy", "Read the sample", "One", ct);
        var a = Saved with { AlmanacFamily = "Qwen family", ServedName = "Qwen A", Placement = new ModelPlacement("a") };
        var b = a with { Id = "qwen-b", ServedName = "Qwen B", Placement = new ModelPlacement("b") };
        await h.Store.SaveExecutionAsync(new(Guid.NewGuid(), revision, a, DateTimeOffset.UtcNow, [], "Completed",
            Provenance: new() { NodeId = "a", Gpus = [new("a0", "GPU Alpha")] }));
        await h.Store.SaveExecutionAsync(new(Guid.NewGuid(), revision, b, DateTimeOffset.UtcNow, [], "Completed",
            Provenance: new() { NodeId = "b", Gpus = [new("b0", "GPU Beta")] }));

        using var ctx = RenderConsole(h);
        var page = ctx.Render<BenchmarkLibrary>();
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("tbody tr").Count));
        // One family (the Almanac family both deployments share) in the list beside the one table (changes.md 5.2).
        Assert.Single(page.FindAll("[data-testid=library-families] .c-ocard"), b => b.TextContent.Contains("Qwen family", StringComparison.Ordinal));
        await page.InvokeAsync(() => page.FindAll("button").Single(b => b.TextContent.Trim() == "GPU Beta · 1").Click());
        Assert.Equal("true", page.FindAll("button").Single(b => b.TextContent.Trim() == "GPU Beta · 1").GetAttribute("aria-pressed"));
        Assert.Contains("Qwen B", Assert.Single(page.FindAll("tbody tr")).TextContent, StringComparison.Ordinal);
        await page.InvokeAsync(() => page.FindAll("button").Single(b => b.TextContent.Trim() == "All hardware").Click());
        Assert.Equal(2, page.FindAll("tbody tr").Count);
    }

    [Fact]
    public async Task BenchmarkJobsRequiresPerRunConsentAndCancelsAfterThePageReconnects()
    {
        var router = new ContendedRouter { InFlight = true };
        var h = Create(free: 5, routerStats: router);
        var ct = TestContext.Current.CancellationToken;
        var serving = Saved with { ServedName = "Serving chat", Placement = new ModelPlacement("node-a"), StopToMakeRoom = true };
        var target = serving with { Id = "target", ServedName = "Benchmark target", StopToMakeRoom = false };
        await h.Registry.UpsertAsync(serving, ct);
        h.Registry.Add(target);
        h.Cluster.Running(serving);
        await h.Store.SaveRevisionAsync(null, "First", "First task", "One", ct);
        h.Suite.ScenarioEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        h.Suite.ScenarioGate = new(TaskCreationOptions.RunContinuationsAsynchronously);

        static AngleSharp.Dom.IElement Button(IRenderedComponent<BenchmarkJobs> page, string text) =>
            page.FindAll("button").Single(b => b.TextContent.Trim() == text);

        await using (var firstView = RenderConsole(h))
        {
            var page = firstView.Render<BenchmarkJobs>();
            page.WaitForAssertion(() => Assert.Contains("First", page.Markup, StringComparison.Ordinal));
            page.FindAll("label").Single(label => label.TextContent.Trim().StartsWith("First", StringComparison.Ordinal)).QuerySelector("input")!.Change(true);
            page.Find("input[data-target='target']").Change(true);

            Button(page, "Check serving impact").Click();
            page.WaitForAssertion(() => Assert.Contains("Eligible idle deployments cannot free enough memory", page.Find("[data-testid=runner-blocker-node-a]").TextContent, StringComparison.Ordinal));
            Assert.True(Button(page, "Queue job").HasAttribute("disabled"));
            Assert.Contains("node-a reports a blocker", page.Find("[data-testid=runner-queue-why]").TextContent, StringComparison.Ordinal);
            Assert.Empty(h.Cluster.Stops);

            router.InFlight = false;
            Button(page, "Check again").Click();
            page.WaitForAssertion(() => Assert.Contains("Serving chat", page.Find("[data-testid=runner-impact-node-a]").TextContent, StringComparison.Ordinal));
            Assert.True(Button(page, "Queue job").HasAttribute("disabled"));
            Assert.Contains("until the pauses are allowed", page.Find("[data-testid=runner-queue-why]").TextContent, StringComparison.Ordinal);
            page.Find("[data-testid=runner-allow-pauses]").Change(true);
            page.WaitForAssertion(() => Assert.False(Button(page, "Queue job").HasAttribute("disabled")));
            await Button(page, "Queue job").ClickAsync(new MouseEventArgs());
            await Task.WhenAny(h.Suite.ScenarioEntered.Task, h.Jobs.WhenIdleAsync()).WaitAsync(TimeSpan.FromSeconds(15), ct);
            var job = Assert.Single(await h.Store.ScenarioJobsAsync(ct));
            Assert.True(h.Suite.ScenarioEntered.Task.IsCompleted, job.Note ?? job.Evaluation);

            // While its runner is live the top bar counts the job on Evaluate (redesign shell item 1).
            Assert.Equal(1, h.Jobs.ScenarioPlansRunning);
            // The runner lists it under Current jobs, with Cancel… and the count the top bar uses.
            Assert.Equal("Job queued. You can close this page while it runs.", page.Find("[data-testid=runner-queue-result]").TextContent.Trim());
            page.WaitForAssertion(() => Assert.NotNull(page.Find($"[data-testid=runner-job-cancel-{job.Id:N}]")));
            Assert.Matches("^(Queued|Running)$", page.Find($"[data-testid=runner-job-state-{job.Id:N}]").TextContent.Trim());
            Assert.StartsWith("1 job running or queued", page.Find("[data-testid=runner-jobs-note]").TextContent, StringComparison.Ordinal);
            Assert.Equal("1 job running", firstView.Render<TopBarLive>().Find("[data-testid=goal-count-evaluate]").GetAttribute("title"));
            // On the job's Evidence Board the second bar counts it too and names it as the board does.
            var bar = firstView.Render<SubNav>(p => p.Add(x => x.Address, $"jobs?job={job.Id:N}"));
            bar.WaitForAssertion(() => Assert.Equal(JobRecovery.Title(job), bar.Find(".c-here b").TextContent));
            Assert.Equal("1", bar.Find("[data-testid=subnav-count-evidence]").TextContent);
        }

        Assert.Equal(ModelState.Stopped, (await h.Cluster.GetStatusAsync(serving.Id, ct)).State);
        await using var secondView = RenderConsole(h);
        var reconnected = secondView.Render<BenchmarkJobs>();
        var key = (await h.Store.ScenarioJobsAsync(ct)).Single().Id.ToString("N");
        // Cancel asks first: the row's Cancel… opens the dialog and nothing is cancelled until it is confirmed.
        reconnected.WaitForAssertion(() => Assert.NotNull(reconnected.Find($"[data-testid=runner-job-cancel-{key}]")));
        await reconnected.Find($"[data-testid=runner-job-cancel-{key}]").ClickAsync(new MouseEventArgs());
        Assert.Equal(1, h.Jobs.ScenarioPlansRunning);
        Assert.Equal("true", reconnected.Find("[data-testid=runner-cancel-dialog]").GetAttribute("data-open"));
        await reconnected.Find("[data-testid=runner-cancel-dialog-confirm]").ClickAsync(new MouseEventArgs());
        await h.Jobs.WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(5), ct);
        Assert.Equal(0, h.Jobs.ScenarioPlansRunning);
        Assert.Empty(secondView.Render<TopBarLive>().FindAll("[data-testid=goal-count-evaluate]"));
        var cancelled = (await h.Store.ScenarioJobsAsync(ct)).Single();
        Assert.Equal(("Cancelled", "Verified"), (cancelled.Evaluation, cancelled.Restoration));
        // A finished job leaves the runner's Current jobs; it is on the Evidence Board under All jobs.
        reconnected.Find("[data-testid=runner-jobs-refresh]").Click();
        reconnected.WaitForAssertion(() => Assert.NotNull(reconnected.Find("[data-testid=runner-jobs-empty]")));
        Assert.Equal(ModelState.Ready, (await h.Cluster.GetStatusAsync(serving.Id, ct)).State);
        Assert.Equal(ModelState.Stopped, (await h.Cluster.GetStatusAsync(target.Id, ct)).State);
    }

    [Fact]
    public async Task DurableScenarioPlanReusesWarmTargetAndRunsEachDeploymentOnItsOwnEndpoint()
    {
        var h = Create(free: 80);
        var ct = TestContext.Current.CancellationToken;
        var warm = Saved with { Placement = new ModelPlacement("node-a"), MaxModelLen = 4096, KeepServingDuringJobs = true };
        var cold = warm with { Id = "cold", ServedName = "Cold", KeepServingDuringJobs = false };
        var other = cold with { Id = "other", ServedName = "Other", Placement = new ModelPlacement("node-b") };
        await h.Registry.UpsertAsync(warm, ct);
        h.Registry.Add(cold).Add(other);
        h.Cluster.Running(warm);
        var a = await h.Store.SaveRevisionAsync(null, "First", "First task", "One", ct);
        var b = await h.Store.SaveRevisionAsync(null, "Second", "Second task", "Two", ct);
        var plan = new ScenarioPlan([a.Revision, b.Revision], [other.Id, warm.Id, cold.Id], [4096], 1, false);

        var id = await h.Jobs.QueueScenarioPlanAsync(plan, [], ct);
        await h.Jobs.WhenIdleAsync().WaitAsync(ct);

        var job = Assert.Single(await h.Store.ScenarioJobsAsync(ct));
        Assert.Equal(id, job.Id);
        Assert.Equal("Completed", job.Evaluation);
        Assert.Equal("Verified", job.Restoration);
        Assert.Equal([warm.Id, warm.Id, cold.Id, cold.Id, other.Id, other.Id], h.Suite.ScenarioTargets);
        Assert.Equal([cold.Id, other.Id], h.Cluster.Launches.Select(l => l.Definition.Id));
        Assert.DoesNotContain(warm.Id, h.Cluster.Stops);
        Assert.Equal(6, (await h.Store.ScenarioExecutionsAsync(ct)).Count(r => r.JobId == id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SavedSuiteReplaysPinnedRevisionsOnDifferentDeployments(bool baseline)
    {
        var h = Create(free: 120);
        var ct = TestContext.Current.CancellationToken;
        var first = Saved with { Placement = new ModelPlacement("node-a"), MaxModelLen = 4096 };
        var second = first with { Id = "second", ServedName = "Second" };
        await h.Registry.UpsertAsync(first, ct);
        h.Registry.Add(second);
        h.Cluster.Running(first);
        var revision = await h.Store.SaveRevisionAsync(null, "Refund", "Check policy", "Original policy", ct);
        var saved = await h.Store.SaveSuiteAsync("Support", [revision.Revision], [4096], 1, false, ct);
        await h.Store.SaveRevisionAsync(revision.Id, "Refund", "Check policy", "Changed policy", ct);
        h.Store.ArchiveScenario(revision.Id);
        var suite = Assert.Single(await h.Store.ScenarioSuitesAsync(ct));
        Assert.Equal(saved.Id, suite.Id);
        var plan = suite.Plan([first.Id, second.Id], baseline);
        var archived = await Assert.ThrowsAsync<InvalidOperationException>(() => h.Jobs.QueueScenarioPlanAsync(plan, [], ct));
        Assert.Contains("is archived. Unarchive it in Scenarios", archived.Message, StringComparison.Ordinal);
        Assert.Empty(await h.Store.ScenarioJobsAsync(ct));
        h.Store.UnarchiveScenario(revision.Id);
        await Assert.ThrowsAsync<InvalidOperationException>(() => h.Jobs.PreviewScenarioPlanAsync(plan with { Repetitions = 2 }, ct));
        var id = await h.Jobs.QueueScenarioPlanAsync(plan, [], ct);
        await h.Jobs.WhenIdleAsync().WaitAsync(ct);
        var job = Assert.Single(await h.Store.ScenarioJobsAsync(ct));
        Assert.Equal("Completed", job.Evaluation);
        Assert.Equal("Verified", job.Restoration);
        var executions = await h.Store.ScenarioExecutionsAsync(ct);
        Assert.Equal(2, executions.Count);
        Assert.All(executions, r =>
        {
            Assert.Equal(id, r.JobId);
            Assert.Equal(revision.Revision, r.Scenario.Revision);
            var sample = Assert.Single(r.Trials).Sample!;
            Assert.Contains("Original policy", sample.Output, StringComparison.Ordinal);
            Assert.True(sample.DecodeTokensPerSecond > 0);
        });
        Assert.Equal(baseline ? 2 : 0, h.Suite.Runs);
        Assert.Equal(baseline ? 2 : 0, job.Baselines?.Count ?? 0);
        Assert.All(job.Baselines ?? [], b => Assert.NotEmpty(b.Result!.Levels));
    }

    [Fact]
    public async Task TechnicalBaselineRunsWithoutScenarioTrials()
    {
        var h = Create(free: 120);
        var ct = TestContext.Current.CancellationToken;
        var model = Saved with { Placement = new ModelPlacement("node-a"), MaxModelLen = 4096 };
        await h.Registry.UpsertAsync(model, ct);
        h.Cluster.Running(model);
        var plan = new ScenarioPlan([], [model.Id], [4096], 1, false, IncludeBaseline: true);
        await h.Jobs.QueueScenarioPlanAsync(plan, [], ct);
        await h.Jobs.WhenIdleAsync().WaitAsync(ct);
        var job = Assert.Single(await h.Store.ScenarioJobsAsync(ct));
        Assert.Equal("Completed", job.Evaluation);
        Assert.Empty(await h.Store.ScenarioExecutionsAsync(ct));
        Assert.NotNull(Assert.Single(job.Baselines!).Result);
        Assert.True(Assert.Single(h.Suite.Targets).PrefillSweep);
    }

    [Fact]
    public async Task DurableScenarioPlanRequiresConsentAndRestoresDisplacedDeploymentAfterCancellation()
    {
        var h = Create(free: 5);
        var ct = TestContext.Current.CancellationToken;
        var victim = Saved with { Placement = new ModelPlacement("node-a"), StopToMakeRoom = true };
        var target = victim with { Id = "target", ServedName = "Target", StopToMakeRoom = false };
        await h.Registry.UpsertAsync(victim, ct);
        h.Registry.Add(target);
        h.Cluster.Running(victim);
        var revision = await h.Store.SaveRevisionAsync(null, "First", "First task", "One", ct);
        var plan = new ScenarioPlan([revision.Revision], [target.Id], [4096], 2, false);

        var preview = Assert.Single(await h.Jobs.PreviewScenarioPlanAsync(plan, ct));
        Assert.Null(preview.Blocker);
        Assert.Equal(victim.Id, Assert.Single(preview.Pauses).Id);
        await Assert.ThrowsAsync<InvalidOperationException>(() => h.Jobs.QueueScenarioPlanAsync(plan, [], ct));
        Assert.Empty(h.Cluster.Stops);

        h.Suite.ScenarioEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        h.Suite.ScenarioGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var id = await h.Jobs.QueueScenarioPlanAsync(plan, preview.Pauses, ct);
        await h.Suite.ScenarioEntered.Task.WaitAsync(ct);
        Assert.Equal(ModelState.Stopped, (await h.Cluster.GetStatusAsync(victim.Id, ct)).State);
        Assert.True(h.Jobs.CancelScenarioPlan(id));
        await h.Jobs.WhenIdleAsync().WaitAsync(ct);

        var job = Assert.Single(await h.Store.ScenarioJobsAsync(ct));
        Assert.Equal("Cancelled", job.Evaluation);
        Assert.Equal("Verified", job.Restoration);
        Assert.Equal(ModelState.Ready, (await h.Cluster.GetStatusAsync(victim.Id, ct)).State);
        Assert.Equal(FakeCluster.Hash(victim), await h.Cluster.GetLaunchedConfigHashAsync(victim.Id, ct));
        Assert.Equal(ModelState.Stopped, (await h.Cluster.GetStatusAsync(target.Id, ct)).State);
        Assert.All(h.Cluster.Launches, launch => Assert.False(launch.Options.Force));
    }

    [Fact]
    public async Task SelectedServingDeploymentCanRestartWithReserveConsentAndRestoresItsSettings()
    {
        var h = Create(fit: (node, request, _) => Task.FromResult<NodeFitResult?>(new()
        {
            NodeId = node, Model = MemoryModel.Unified, FreeGiB = request.UseMemoryReserve ? 120 : 10,
            NeedGiB = request.Definition!.MemoryBudgetGiB, Fits = request.UseMemoryReserve,
            FitsPhysicalCapacity = true, Message = "Current fit"
        }));
        var ct = TestContext.Current.CancellationToken;
        var running = Saved with { Placement = new ModelPlacement("node-a"), MaxModelLen = 524288,
            StopToMakeRoom = false, KeepServingDuringJobs = true };
        await h.Registry.UpsertAsync(running, ct);
        h.Cluster.Running(running);
        var revision = await h.Store.SaveRevisionAsync(null, "First", "First task", "One", ct);
        var plan = new ScenarioPlan([revision.Revision], [running.Id], [4096], 1, false, UseMemoryReserve: true);
        var withoutReserve = Assert.Single(await h.Jobs.PreviewScenarioPlanAsync(plan with { UseMemoryReserve = false }, ct));
        Assert.NotNull(withoutReserve.Blocker);

        var preview = Assert.Single(await h.Jobs.PreviewScenarioPlanAsync(plan, ct));
        Assert.Null(preview.Blocker);
        Assert.Equal(running.Id, Assert.Single(preview.Pauses).Id);
        await Assert.ThrowsAsync<InvalidOperationException>(() => h.Jobs.QueueScenarioPlanAsync(plan, [], ct));
        Assert.Empty(h.Cluster.Stops);

        await h.Jobs.QueueScenarioPlanAsync(plan, preview.Pauses, ct);
        await h.Jobs.WhenIdleAsync().WaitAsync(ct);

        var job = Assert.Single(await h.Store.ScenarioJobsAsync(ct));
        Assert.Equal("Completed", job.Evaluation);
        Assert.Equal("Verified", job.Restoration);
        Assert.Equal(running.Id, h.Cluster.Stops[0]);
        Assert.Equal(FakeCluster.Hash(running), await h.Cluster.GetLaunchedConfigHashAsync(running.Id, ct));
        Assert.Collection(h.Cluster.Launches,
            candidate => { Assert.True(candidate.Options.UseMemoryReserve); Assert.False(candidate.Options.Force); },
            restore => Assert.False(restore.Options.UseMemoryReserve));
    }

    [Fact]
    public async Task CandidateStartupFailureStillRestoresTheOriginalServingSet()
    {
        var h = Create(free: 5);
        var ct = TestContext.Current.CancellationToken;
        var victim = Saved with { Placement = new ModelPlacement("node-a"), StopToMakeRoom = true };
        var target = victim with { Id = "target", ServedName = "Target" };
        await h.Registry.UpsertAsync(victim, ct);
        h.Registry.Add(target);
        h.Cluster.Running(victim);
        h.Cluster.FailWith = model => model.Id == target.Id ? "out of memory" : null;
        var revision = await h.Store.SaveRevisionAsync(null, "First", "First task", "One", ct);
        var plan = new ScenarioPlan([revision.Revision], [target.Id], [4096], 1, false);

        var preview = Assert.Single(await h.Jobs.PreviewScenarioPlanAsync(plan, ct));
        await h.Jobs.QueueScenarioPlanAsync(plan, preview.Pauses, ct);
        await h.Jobs.WhenIdleAsync().WaitAsync(ct);

        var job = Assert.Single(await h.Store.ScenarioJobsAsync(ct));
        Assert.Equal("Failed", job.Evaluation); // its only deployment never started
        Assert.Equal("Verified", job.Restoration);
        var outcome = Assert.Single(job.Outcomes!);
        Assert.Equal("Failed", outcome.State);
        Assert.Contains("out of memory", outcome.Reason, StringComparison.OrdinalIgnoreCase);
        var execution = Assert.Single(await h.Store.ScenarioExecutionsAsync(ct));
        Assert.Contains("out of memory", Assert.Single(execution.Trials).Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(ModelState.Ready, (await h.Cluster.GetStatusAsync(victim.Id, ct)).State);
        Assert.Equal(ModelState.Stopped, (await h.Cluster.GetStatusAsync(target.Id, ct)).State);
    }

    /// <summary>
    /// A node with <paramref name="capacity"/> GiB whose memory reading lags: for the first two fit checks after each
    /// stop it still returns the sample taken while the stopped deployment was loaded (<paramref name="loadedFree"/> GiB
    /// free), as the 2 s telemetry does.
    /// </summary>
    private static Func<string, NodeFitRequest, CancellationToken, Task<NodeFitResult?>> LaggingNode(Func<Harness> harness, double capacity, double loadedFree,
        Func<double, double>? afterStop = null)
    {
        int seenStops = 0, lag = 0;
        (double Free, DateTimeOffset At) reading = (capacity, DateTimeOffset.UtcNow);
        return async (node, request, ct) =>
        {
            var cluster = harness().Cluster;
            double loaded = (await cluster.ListStatusAsync(ct)).Where(s => s.State != ModelState.Stopped)
                .Sum(s => cluster.CurrentDefinition(s.Id)!.MemoryBudgetGiB);
            if (cluster.Stops.Count != seenStops)
            {
                seenStops = cluster.Stops.Count;
                lag = 2;
                reading = (loadedFree, DateTimeOffset.UtcNow.AddSeconds(-1));
            }
            if (lag > 0) lag--;
            else
            {
                double free = capacity - loaded;
                reading = (seenStops > 0 && afterStop is not null ? afterStop(free) : free, DateTimeOffset.UtcNow);
            }
            double need = request.Definition!.MemoryBudgetGiB;
            return new NodeFitResult
            {
                NodeId = node, Model = MemoryModel.Unified, FreeGiB = reading.Free, NeedGiB = need, Fits = reading.Free >= need,
                FitsPhysicalCapacity = true, Message = $"needs {need} GiB, {reading.Free} GiB free", MeasuredAt = reading.At
            };
        };
    }

    [Fact]
    public async Task ScenarioJobWaitsForMemoryAfterAnUnloadBeforeStartingTheNextDeployment()
    {
        Harness? harness = null;
        var h = harness = Create(fit: LaggingNode(() => harness!, capacity: 60, loadedFree: 16));
        var ct = TestContext.Current.CancellationToken;
        var first = Saved with { Id = "a-first", ServedName = "First", Placement = new ModelPlacement("node-a"), MaxModelLen = 4096 };
        var second = first with { Id = "b-second", ServedName = "Second" };
        h.Registry.Add(first).Add(second);
        h.Cluster.Stops.Clear();
        await h.Cluster.StopAsync(Saved.Id, ct);
        h.Cluster.Stops.Clear();
        h.Cluster.LaunchThrows = model => h.Cluster.ListStatusAsync(ct).Result.Any(s => s.Id != model.Id && s.State != ModelState.Stopped)
            ? new InvalidOperationException("Two deployments were loaded at once.") : null;
        var revision = await h.Store.SaveRevisionAsync(null, "First", "First task", "One", ct);

        await h.Jobs.QueueScenarioPlanAsync(new ScenarioPlan([revision.Revision], [first.Id, second.Id], [4096], 1, false), [], ct);
        await h.Jobs.WhenIdleAsync().WaitAsync(ct);

        var job = Assert.Single(await h.Store.ScenarioJobsAsync(ct));
        Assert.Equal("Completed", job.Evaluation);
        Assert.Null(job.Note);
        Assert.Equal(["Completed", "Completed"], job.Outcomes!.Select(o => o.State));
        Assert.Equal([first.Id, second.Id], h.Cluster.Launches.Select(l => l.Definition.Id));
        Assert.Equal([first.Id, second.Id], h.Suite.ScenarioTargets);
    }

    [Fact]
    public async Task ScenarioJobRecordsADeploymentThatHasNoRoomAndRunsTheRest()
    {
        Harness? harness = null;
        // After the first unload the node only ever reports 16 GiB free: too little for the second deployment, enough for the third.
        var h = harness = Create(fit: LaggingNode(() => harness!, capacity: 60, loadedFree: 16, afterStop: _ => 16), settle: TimeSpan.FromMilliseconds(40));
        var ct = TestContext.Current.CancellationToken;
        var first = Saved with { Id = "a-first", ServedName = "First", Placement = new ModelPlacement("node-a"), MaxModelLen = 4096 };
        var second = first with { Id = "b-second", ServedName = "Second" };
        var third = first with { Id = "c-third", ServedName = "Third", MemoryBudgetGiB = 10 };
        h.Registry.Add(first).Add(second).Add(third);
        await h.Cluster.StopAsync(Saved.Id, ct);
        h.Cluster.Stops.Clear();
        var revision = await h.Store.SaveRevisionAsync(null, "First", "First task", "One", ct);

        await h.Jobs.QueueScenarioPlanAsync(new ScenarioPlan([revision.Revision], [first.Id, second.Id, third.Id], [4096], 1, false), [], ct);
        await h.Jobs.WhenIdleAsync().WaitAsync(ct);

        var job = Assert.Single(await h.Store.ScenarioJobsAsync(ct));
        Assert.Equal("Partial", job.Evaluation);
        Assert.Equal("Verified", job.Restoration);
        Assert.Equal("1 of 3 deployments did not complete: Second.", job.Note);
        Assert.Equal(["Completed", "Failed", "Completed"], job.Outcomes!.Select(o => o.State));
        var blocked = job.Outcomes![1];
        Assert.Contains("cannot free enough memory for Second", blocked.Reason, StringComparison.Ordinal);
        Assert.Contains("needs 44 GiB, 16 GiB free (memory reading from", blocked.Reason, StringComparison.Ordinal);
        Assert.Contains("Nothing was loaded for Second", blocked.Next, StringComparison.Ordinal);
        Assert.Equal([first.Id, third.Id], h.Cluster.Launches.Select(l => l.Definition.Id));
        Assert.Equal([first.Id, third.Id], h.Suite.ScenarioTargets);
    }

    [Fact]
    public async Task ScenarioJobRemovesADeploymentThatFailsToStartAndRunsTheRest()
    {
        var h = Create(free: 120);
        var ct = TestContext.Current.CancellationToken;
        var first = Saved with { Id = "a-first", ServedName = "First", Placement = new ModelPlacement("node-a"), MaxModelLen = 4096 };
        var second = first with { Id = "b-second", ServedName = "Second" };
        var third = first with { Id = "c-third", ServedName = "Third" };
        h.Registry.Add(first).Add(second).Add(third);
        await h.Cluster.StopAsync(Saved.Id, ct);
        h.Cluster.Stops.Clear();
        h.Cluster.FailWith = model => model.Id == second.Id ? "CUDA out of memory" : null;
        h.Cluster.LaunchThrows = model => h.Cluster.ListStatusAsync(ct).Result.Any(s => s.Id != model.Id && s.State != ModelState.Stopped)
            ? new InvalidOperationException("Two deployments were loaded at once.") : null;
        var a = await h.Store.SaveRevisionAsync(null, "First", "First task", "One", ct);
        var b = await h.Store.SaveRevisionAsync(null, "Second", "Second task", "Two", ct);

        var id = await h.Jobs.QueueScenarioPlanAsync(new ScenarioPlan([a.Revision, b.Revision], [first.Id, second.Id, third.Id], [4096], 1, false), [], ct);
        await h.Jobs.WhenIdleAsync().WaitAsync(ct);

        var job = Assert.Single(await h.Store.ScenarioJobsAsync(ct));
        Assert.Equal("Partial", job.Evaluation);
        Assert.Equal("Verified", job.Restoration);
        Assert.Equal(["Completed", "Failed", "Completed"], job.Outcomes!.Select(o => o.State));
        Assert.Contains("CUDA out of memory", job.Outcomes![1].Reason, StringComparison.Ordinal);
        Assert.Contains("Check the log of Second", job.Outcomes![1].Next, StringComparison.Ordinal);
        // The failed start is tried once, removed, and the scenarios that could only repeat it are left unrun.
        Assert.Single(h.Cluster.Launches, l => l.Definition.Id == second.Id);
        Assert.Contains(second.Id, h.Cluster.Stops);
        Assert.Equal(ModelState.Stopped, (await h.Cluster.GetStatusAsync(second.Id, ct)).State);
        Assert.Equal([first.Id, first.Id, third.Id, third.Id], h.Suite.ScenarioTargets);
        Assert.Equal(5, (await h.Store.ScenarioExecutionsAsync(ct)).Count(r => r.JobId == id));
    }

    [Fact]
    public async Task AContextWindowThatFailsToStartIsNotStartedAgainAndTheOtherWindowsStillRun()
    {
        var h = Create(free: 120);
        var ct = TestContext.Current.CancellationToken;
        var target = Saved with { Id = "a-target", ServedName = "Target", Placement = new ModelPlacement("node-a") };
        h.Registry.Add(target);
        await h.Cluster.StopAsync(Saved.Id, ct);
        h.Cluster.Stops.Clear();
        h.Cluster.FailWith = model => model.MaxModelLen == 8192 ? "CUDA out of memory" : null;
        var a = await h.Store.SaveRevisionAsync(null, "First", "First task", "One", ct);
        var b = await h.Store.SaveRevisionAsync(null, "Second", "Second task", "Two", ct);

        await h.Jobs.QueueScenarioPlanAsync(new ScenarioPlan([a.Revision, b.Revision], [target.Id], [4096, 8192], 1, false), [], ct);
        await h.Jobs.WhenIdleAsync().WaitAsync(ct);

        var job = Assert.Single(await h.Store.ScenarioJobsAsync(ct));
        Assert.Equal("Partial", job.Evaluation);
        Assert.Equal("Partial", Assert.Single(job.Outcomes!).State);
        // The second scenario relaunches at 4096 over the failed 8192 start and does not try 8192 again.
        Assert.Equal([4096, 8192, 4096], h.Cluster.Launches.Select(l => l.Definition.MaxModelLen));
        Assert.Equal([target.Id, target.Id], h.Suite.ScenarioTargets);
        Assert.Equal(ModelState.Stopped, (await h.Cluster.GetStatusAsync(target.Id, ct)).State);
    }

    [Fact]
    public async Task ANodeThatThrowsSavesAPlainSentenceAndLogsTheException()
    {
        // Owner decision 3 on phase 3: an exception's message never reaches the job's record; the server log keeps it.
        int checksOnA = 0;
        var thrown = new IOException(@"C:\secret\fit.json is locked by another process");
        var log = new ExceptionLogger();
        var h = Create(logger: log, fit: (node, request, _) =>
        {
            if (node == "node-a" && ++checksOnA > 1)
            {
                throw thrown;
            }

            return Task.FromResult<NodeFitResult?>(new()
            {
                NodeId = node, Model = MemoryModel.Unified, FreeGiB = 120, NeedGiB = request.Definition!.MemoryBudgetGiB,
                Fits = true, FitsPhysicalCapacity = true, Message = "120 GiB free"
            });
        });
        var ct = TestContext.Current.CancellationToken;
        var onA = Saved with { Id = "on-a", ServedName = "On A", Placement = new ModelPlacement("node-a"), MaxModelLen = 4096 };
        var onB = onA with { Id = "on-b", ServedName = "On B", Placement = new ModelPlacement("node-b") };
        h.Registry.Add(onA).Add(onB);
        await h.Cluster.StopAsync(Saved.Id, ct);
        var revision = await h.Store.SaveRevisionAsync(null, "First", "First task", "One", ct);

        await h.Jobs.QueueScenarioPlanAsync(new ScenarioPlan([revision.Revision], [onA.Id, onB.Id], [4096], 1, false), [], ct);
        await h.Jobs.WhenIdleAsync().WaitAsync(ct);

        var job = Assert.Single(await h.Store.ScenarioJobsAsync(ct));
        Assert.Equal("The job could not start on node-a. A file on this host could not be read or written.", job.Outcomes![0].Reason);
        string saved = await File.ReadAllTextAsync(Directory.GetFiles(_dataPath, $"{job.Id:N}*", SearchOption.AllDirectories).Single(), ct);
        Assert.DoesNotContain("secret", saved, StringComparison.Ordinal);
        Assert.DoesNotContain("IOException", saved, StringComparison.Ordinal);
        Assert.Contains(log.Exceptions, e => ReferenceEquals(e, thrown));
    }

    /// <summary>Keeps the exceptions logged, so a test can see the log has what the record does not.</summary>
    private sealed class ExceptionLogger : ILogger<ModelJobService>
    {
        private readonly List<Exception> _exceptions = [];

        public IReadOnlyList<Exception> Exceptions
        {
            get
            {
                lock (_exceptions) return [.. _exceptions];
            }
        }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (exception is not null)
            {
                lock (_exceptions) _exceptions.Add(exception);
            }
        }
    }

    [Fact]
    public async Task ANodeThatCannotStartIsRecordedAndTheJobRunsTheNextNode()
    {
        int checksOnA = 0;
        // node-a has room when the plan is queued and none when the job reaches it; node-b always has room.
        var h = Create(fit: (node, request, _) =>
        {
            double free = node == "node-a" && ++checksOnA > 1 ? 5 : 120;
            return Task.FromResult<NodeFitResult?>(new()
            {
                NodeId = node, Model = MemoryModel.Unified, FreeGiB = free, NeedGiB = request.Definition!.MemoryBudgetGiB,
                Fits = free >= request.Definition.MemoryBudgetGiB, FitsPhysicalCapacity = true, Message = $"{free} GiB free"
            });
        });
        var ct = TestContext.Current.CancellationToken;
        var onA = Saved with { Id = "on-a", ServedName = "On A", Placement = new ModelPlacement("node-a"), MaxModelLen = 4096 };
        var onB = onA with { Id = "on-b", ServedName = "On B", Placement = new ModelPlacement("node-b") };
        h.Registry.Add(onA).Add(onB);
        await h.Cluster.StopAsync(Saved.Id, ct);
        h.Cluster.Stops.Clear();
        var revision = await h.Store.SaveRevisionAsync(null, "First", "First task", "One", ct);

        await h.Jobs.QueueScenarioPlanAsync(new ScenarioPlan([revision.Revision], [onA.Id, onB.Id], [4096], 1, false), [], ct);
        await h.Jobs.WhenIdleAsync().WaitAsync(ct);

        var job = Assert.Single(await h.Store.ScenarioJobsAsync(ct));
        Assert.Equal("Partial", job.Evaluation);
        Assert.Equal("1 of 2 deployments did not complete: On A.", job.Note);
        Assert.Equal(["Failed", "Completed"], job.Outcomes!.Select(o => o.State));
        Assert.Contains("could not start on node-a", job.Outcomes![0].Reason, StringComparison.Ordinal);
        Assert.Contains("5 GiB free", job.Outcomes![0].Reason, StringComparison.Ordinal);
        Assert.Equal([onB.Id], h.Cluster.Launches.Select(l => l.Definition.Id));
        Assert.Equal([onB.Id], h.Suite.ScenarioTargets);
    }

    [Fact]
    public async Task CancellingWhileAScenarioJobWaitsForMemoryStopsItCleanly()
    {
        Harness? harness = null;
        var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var lagging = LaggingNode(() => harness!, capacity: 60, loadedFree: 16, afterStop: _ => 16);
        var h = harness = Create(settle: TimeSpan.FromMinutes(5), fit: async (node, request, ct) =>
        {
            if (harness!.Cluster.Stops.Count > 0) waiting.TrySetResult();
            return await lagging(node, request, ct);
        });
        var ct = TestContext.Current.CancellationToken;
        var first = Saved with { Id = "a-first", ServedName = "First", Placement = new ModelPlacement("node-a"), MaxModelLen = 4096 };
        var second = first with { Id = "b-second", ServedName = "Second" };
        h.Registry.Add(first).Add(second);
        await h.Cluster.StopAsync(Saved.Id, ct);
        h.Cluster.Stops.Clear();
        var revision = await h.Store.SaveRevisionAsync(null, "First", "First task", "One", ct);

        var id = await h.Jobs.QueueScenarioPlanAsync(new ScenarioPlan([revision.Revision], [first.Id, second.Id], [4096], 1, false), [], ct);
        await waiting.Task.WaitAsync(ct);
        Assert.True(h.Jobs.CancelScenarioPlan(id));
        await h.Jobs.WhenIdleAsync().WaitAsync(ct);

        var job = Assert.Single(await h.Store.ScenarioJobsAsync(ct));
        Assert.Equal("Cancelled", job.Evaluation);
        Assert.Equal("Verified", job.Restoration);
        Assert.Equal("Completed", Assert.Single(job.Outcomes!).State);
        Assert.Equal([first.Id], h.Cluster.Launches.Select(l => l.Definition.Id));
        Assert.All(await h.Cluster.ListStatusAsync(ct), status => Assert.Equal(ModelState.Stopped, status.State));
    }

    [Fact]
    public async Task ASelectedWarmTargetCanMakeRoomForTheNextTargetAfterItsTrials()
    {
        var h = Create(free: 5);
        var ct = TestContext.Current.CancellationToken;
        var warm = Saved with { Placement = new ModelPlacement("node-a"), MaxModelLen = 4096, StopToMakeRoom = true };
        var cold = warm with { Id = "cold", ServedName = "Cold", StopToMakeRoom = false };
        await h.Registry.UpsertAsync(warm, ct);
        h.Registry.Add(cold);
        h.Cluster.Running(warm);
        var revision = await h.Store.SaveRevisionAsync(null, "First", "First task", "One", ct);
        var plan = new ScenarioPlan([revision.Revision], [cold.Id, warm.Id], [4096], 1, false);

        var preview = Assert.Single(await h.Jobs.PreviewScenarioPlanAsync(plan, ct));
        Assert.Null(preview.Blocker);
        Assert.Equal(warm.Id, Assert.Single(preview.Pauses).Id);
        await Assert.ThrowsAsync<InvalidOperationException>(() => h.Jobs.QueueScenarioPlanAsync(plan, [], ct));
        await h.Jobs.QueueScenarioPlanAsync(plan, preview.Pauses, ct);
        await h.Jobs.WhenIdleAsync().WaitAsync(ct);

        var job = Assert.Single(await h.Store.ScenarioJobsAsync(ct));
        Assert.Equal("Completed", job.Evaluation);
        Assert.Equal("Verified", job.Restoration);
        Assert.Equal([warm.Id, cold.Id], h.Suite.ScenarioTargets);
        Assert.Equal([warm.Id, cold.Id], h.Cluster.Stops);
        Assert.Equal([cold.Id, warm.Id], h.Cluster.Launches.Select(l => l.Definition.Id));
    }

    [Fact]
    public async Task PreflightChecksDiscreteGpuAndHostDeficitsSeparately()
    {
        bool knownPhysicalLimit = true;
        var h = Create(fit: (node, request, _) =>
        {
            var model = request.Definition!;
            var gpus = model.Placement!.GpuUuids!.Select(uuid => new GpuFit(uuid, uuid == "gpu-a" ? 0 : 1,
                model.MemoryBudgetGiB, uuid == "gpu-a" ? 50 : 10, 2, uuid == "gpu-a")).ToArray();
            return Task.FromResult<NodeFitResult?>(new()
            {
                NodeId = node, Model = MemoryModel.Discrete, NeedGiB = model.MemoryBudgetGiB, Fits = false,
                FitsPhysicalCapacity = knownPhysicalLimit ? true : null, Message = "Physical pool readings",
                Host = new(model.HostMemoryBudgetGiB ?? 8, 12, model.HostMemoryBudgetGiB is null, true), Gpus = gpus
            });
        });
        var ct = TestContext.Current.CancellationToken;
        var wrong = Saved with { Placement = new ModelPlacement("node-a", ["gpu-a"]), StopToMakeRoom = true };
        var right = wrong with { Id = "right", ServedName = "Right", Placement = new ModelPlacement("node-a", ["gpu-b"]) };
        var target = right with { Id = "target", ServedName = "Target", HostMemoryBudgetGiB = 16, StopToMakeRoom = false };
        await h.Registry.UpsertAsync(wrong, ct);
        h.Registry.Add(right).Add(target);
        h.Cluster.Running(wrong).Running(right);
        var revision = await h.Store.SaveRevisionAsync(null, "First", "First task", "One", ct);
        var plan = new ScenarioPlan([revision.Revision], [target.Id], [4096], 1, false);

        var blocked = Assert.Single(await h.Jobs.PreviewScenarioPlanAsync(plan, ct));
        Assert.NotNull(blocked.Blocker);
        Assert.Equal(right.Id, Assert.Single(blocked.Pauses).Id);
        Assert.Empty(h.Cluster.Stops);

        right = right with { HostMemoryBudgetGiB = 6 };
        await h.Registry.UpsertAsync(right, ct);
        h.Cluster.Running(right);
        var allowed = Assert.Single(await h.Jobs.PreviewScenarioPlanAsync(plan, ct));
        Assert.Null(allowed.Blocker);
        Assert.Equal(right.Id, Assert.Single(allowed.Pauses).Id);

        knownPhysicalLimit = false;
        var unknown = Assert.Single(await h.Jobs.PreviewScenarioPlanAsync(plan, ct));
        Assert.NotNull(unknown.Blocker);
        Assert.Empty(unknown.Pauses);
    }

    [Fact]
    public async Task InterruptedRosterIsRetriedWithoutForceAndKeepsUnrecoveredNodeReserved()
    {
        var h = Create(free: 80);
        var ct = TestContext.Current.CancellationToken;
        var victim = Saved with { Placement = new ModelPlacement("node-a") };
        await h.Registry.UpsertAsync(victim, ct);
        h.Cluster.Running(victim with { MaxModelLen = 4096 }, tuning: true);
        var revision = await h.Store.SaveRevisionAsync(null, "First", "First task", "One", ct);
        var plan = new ScenarioPlan([revision.Revision], [victim.Id], [4096], 1, false);
        var id = Guid.NewGuid();
        await h.Store.SaveScenarioJobAsync(new(id, plan, [], DateTimeOffset.UtcNow, "Running", "Pending", "node-a",
            Roster: new([victim], [victim], [victim.Id])));

        h.Cluster.StopThrows = new IOException("Agent offline");
        await h.Jobs.RecoverNodeAsync("node-b", ct);
        Assert.Equal("Pending", Assert.Single(await h.Store.ScenarioJobsAsync(ct)).Restoration);
        await h.Jobs.RecoverNodeAsync("node-a", ct);
        Assert.Empty(h.Cluster.Launches);
        var pending = Assert.Single(await h.Store.ScenarioJobsAsync(ct));
        Assert.Equal("Interrupted", pending.Evaluation);
        Assert.Equal("Recovery required", pending.Restoration);
        Assert.NotNull(pending.Roster);
        Assert.NotNull(h.Maintenance.ForModel(victim.Id));

        h.Cluster.StopThrows = null;
        await h.Jobs.RetryScenarioRecoveryAsync(id);
        var restored = Assert.Single(await h.Store.ScenarioJobsAsync(ct));
        Assert.Equal("Verified", restored.Restoration);
        Assert.False(Assert.Single(h.Cluster.Launches).Options.Force);
        Assert.Null(h.Maintenance.ForModel(victim.Id));
    }

    [Fact]
    public async Task RecoveryReleasesVerifiedRoutesEvenIfAnotherDeploymentNeedsRetry()
    {
        var h = Create();
        var ct = TestContext.Current.CancellationToken;
        var failing = Saved with { Placement = new ModelPlacement("node-a") };
        var healthy = failing with { Id = "healthy", ServedName = "Healthy" };
        await h.Registry.UpsertAsync(failing, ct);
        await h.Cluster.StopAsync(failing.Id, ct);
        h.Registry.Add(healthy);
        h.Cluster.LaunchThrows = model => model.Id == failing.Id ? new IOException("Capacity unavailable") : null;
        var id = Guid.NewGuid();
        await h.Store.SaveScenarioJobAsync(new(id, new([], [], [], 1, false), [], DateTimeOffset.UtcNow,
            "Failed", "Pending", "node-a", Roster: new([failing, healthy], [failing, healthy], [failing.Id, healthy.Id])));

        await h.Jobs.RetryScenarioRecoveryAsync(id);
        var pending = Assert.Single(await h.Store.ScenarioJobsAsync(ct));
        Assert.Equal("Recovery required", pending.Restoration);
        Assert.Equal(failing.Id, Assert.Single(pending.Roster!.Unverified!));
        Assert.Equal(ModelState.Ready, (await h.Cluster.GetStatusAsync(healthy.Id, ct)).State);
        Assert.Null(h.Maintenance.ForModel(healthy.Id));
        Assert.NotNull(h.Maintenance.ForModel(failing.Id));

        h.Cluster.LaunchThrows = _ => null;
        await h.Jobs.RetryScenarioRecoveryAsync(id);
        Assert.Equal("Verified", Assert.Single(await h.Store.ScenarioJobsAsync(ct)).Restoration);
        Assert.Equal([healthy.Id, failing.Id], h.Cluster.Launches.Select(l => l.Definition.Id));
    }

    [Fact]
    public async Task RecoveryRestartsAnUntouchedOwnedWarmTargetAndKeepsUnrelatedDriftInformational()
    {
        var h = Create();
        var ct = TestContext.Current.CancellationToken;
        var warm = Saved with { Placement = new ModelPlacement("node-a") };
        var unrelated = warm with { Id = "unrelated", ServedName = "Unrelated" };
        await h.Registry.UpsertAsync(warm, ct);
        h.Registry.Add(unrelated);
        await h.Cluster.StopAsync(warm.Id, ct);
        var id = Guid.NewGuid();
        await h.Store.SaveScenarioJobAsync(new(id, new([], [], [], 1, false), [], DateTimeOffset.UtcNow,
            "Running", "Pending", "node-a", Roster: new([warm, unrelated], [warm], [])));

        await h.Jobs.RetryScenarioRecoveryAsync(id);

        var job = Assert.Single(await h.Store.ScenarioJobsAsync(ct));
        Assert.Equal("Interrupted", job.Evaluation);
        Assert.Equal("Verified", job.Restoration);
        Assert.Contains("Unrelated", job.RecoveryNote, StringComparison.Ordinal);
        Assert.Equal(warm.Id, Assert.Single(h.Cluster.Launches).Definition.Id);
    }

    [Fact]
    public async Task RecoveryWaitsForABaselineAlreadyStartingWithoutRestartingIt()
    {
        var h = Create();
        var ct = TestContext.Current.CancellationToken;
        var warm = Saved with { Placement = new ModelPlacement("node-a") };
        await h.Registry.UpsertAsync(warm, ct);
        h.Cluster.StartingForever(warm);
        var id = Guid.NewGuid();
        await h.Store.SaveScenarioJobAsync(new(id, new([], [], [], 1, false), [], DateTimeOffset.UtcNow,
            "Interrupted", "Pending", "node-a", Roster: new([warm], [warm], [warm.Id])));

        var recovery = h.Jobs.RetryScenarioRecoveryAsync(id);
        await Task.Delay(TimeSpan.FromMilliseconds(80), ct);
        Assert.False(recovery.IsCompleted);
        Assert.Empty(h.Cluster.Launches);
        Assert.Empty(h.Cluster.Stops);
        h.Cluster.MarkReady(warm.Id);
        await recovery.WaitAsync(TimeSpan.FromSeconds(5), ct);
        Assert.Equal("Verified", Assert.Single(await h.Store.ScenarioJobsAsync(ct)).Restoration);
    }

    [Fact]
    public async Task ChangedLegacyPlacementIsNeverRetriedOrStopped()
    {
        var h = Create();
        var ct = TestContext.Current.CancellationToken;
        var revision = await h.Store.SaveRevisionAsync(null, "First", "First task", "One", ct);
        var incompatible = Saved with { MaxModelLen = 4096 };
        await h.Store.SaveExecutionAsync(new(Guid.NewGuid(), revision, incompatible, DateTimeOffset.UtcNow, [], "Running",
            RestorePending: true, UnloadAfterJob: true));

        await h.Jobs.RecoverAsync(ct);
        var ticket = Assert.Single(await h.Store.ScenarioExecutionsAsync(ct));
        Assert.Equal("Restore required", ticket.Status);
        Assert.False(ticket.RestorePending);

        await h.Registry.UpsertAsync(incompatible, ct);
        h.Cluster.Running(incompatible);
        await h.Jobs.RecoverAsync(ct);
        Assert.Equal(ticket.FinishedAt, Assert.Single(await h.Store.ScenarioExecutionsAsync(ct)).FinishedAt);
        Assert.Empty(h.Cluster.Stops);
    }

    [Fact]
    public async Task ScenarioJournalWriteFailureDoesNotSkipIndependentTuningRecovery()
    {
        var h = Create();
        var ct = TestContext.Current.CancellationToken;
        var tuning = Saved with { Id = "tuning", ServedName = "Tuning" };
        h.Registry.Add(tuning);
        h.Cluster.Running(tuning with { MaxModelLen = 4096 }, tuning: true);
        var id = Guid.NewGuid();
        await h.Store.SaveScenarioJobAsync(new(id, new([], [], [], 1, false), [], DateTimeOffset.UtcNow,
            "Running", "Pending", h.Jobs.NodeOf(Saved), Roster: new([Saved], [Saved], [])));

        using var invalidTemp = File.Open(Path.Combine(_dataPath, "scenario-jobs", id.ToString("N") + ".json.tmp"),
            FileMode.Create, FileAccess.Write, FileShare.None);
        using var hosted = new ModelJobRecoveryService(h.Jobs);
        await hosted.StartAsync(ct);
        await hosted.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5), ct);

        Assert.Equal(tuning.Id, Assert.Single(h.Cluster.Launches).Definition.Id);
        Assert.Equal(FakeCluster.Hash(tuning), await h.Cluster.GetLaunchedConfigHashAsync(tuning.Id, ct));
        Assert.True(h.Jobs.HasRecovered(h.Jobs.NodeOf(tuning)));
    }

    [Fact]
    public async Task AJobBetweenNodesRemainsRunningAndTheNextNodeCanPreflightReadOnly()
    {
        var reachedSecond = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finishSecond = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        bool firstEvaluated = false;
        var h = Create(fit: async (node, request, token) =>
        {
            if (node == "node-b" && firstEvaluated)
            {
                reachedSecond.TrySetResult();
                await finishSecond.Task.WaitAsync(token);
            }

            return new NodeFitResult
            {
                NodeId = node, Model = MemoryModel.Unified, FreeGiB = 100, NeedGiB = request.Definition!.MemoryBudgetGiB,
                Fits = true, FitsPhysicalCapacity = true, Message = "Known capacity"
            };
        });
        var ct = TestContext.Current.CancellationToken;
        var first = Saved with { Id = "first", Placement = new ModelPlacement("node-a") };
        var second = first with { Id = "second", Placement = new ModelPlacement("node-b") };
        h.Registry.Add(first).Add(second);
        var revision = await h.Store.SaveRevisionAsync(null, "First", "First task", "One", ct);
        h.Suite.ScenarioEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        h.Suite.ScenarioGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var id = await h.Jobs.QueueScenarioPlanAsync(new([revision.Revision], [first.Id, second.Id], [4096], 1, false), [], ct);
        try
        {
            await h.Suite.ScenarioEntered.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            firstEvaluated = true;
            h.Suite.ScenarioGate.TrySetResult();
            await reachedSecond.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            var betweenNodes = Assert.Single(await h.Store.ScenarioJobsAsync(ct));
            Assert.Equal(id, betweenNodes.Id);
            Assert.Equal("Running", betweenNodes.Evaluation);
            Assert.Equal("Verified", betweenNodes.Restoration);
        }
        finally
        {
            finishSecond.TrySetResult();
            h.Suite.ScenarioGate.TrySetResult();
            await h.Jobs.WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(5), ct);
        }

        Assert.Equal("Completed", Assert.Single(await h.Store.ScenarioJobsAsync(ct)).Evaluation);
    }

    [Fact]
    public async Task VictimDroppedByTheFinalCapacityCheckKeepsItsRouteOpen()
    {
        int inspections = 0;
        var h = Create(fit: (node, request, _) =>
        {
            double available = Interlocked.Increment(ref inspections) >= 5 ? 80 : 5;
            return Task.FromResult<NodeFitResult?>(new()
            {
                NodeId = node, Model = MemoryModel.Unified, FreeGiB = available, NeedGiB = request.Definition!.MemoryBudgetGiB,
                Fits = available >= request.Definition.MemoryBudgetGiB, FitsPhysicalCapacity = true, Message = "Known capacity"
            });
        });
        var ct = TestContext.Current.CancellationToken;
        var serving = Saved with { Placement = new ModelPlacement("node-a"), StopToMakeRoom = true };
        var target = serving with { Id = "target", ServedName = "Target" };
        await h.Registry.UpsertAsync(serving, ct);
        h.Registry.Add(target);
        h.Cluster.Running(serving);
        var revision = await h.Store.SaveRevisionAsync(null, "First", "First task", "One", ct);
        var plan = new ScenarioPlan([revision.Revision], [target.Id], [4096], 1, false);
        var preview = Assert.Single(await h.Jobs.PreviewScenarioPlanAsync(plan, ct));
        Assert.Single(preview.Pauses);

        h.Suite.ScenarioEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        h.Suite.ScenarioGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await h.Jobs.QueueScenarioPlanAsync(plan, preview.Pauses, ct);
        try
        {
            await h.Suite.ScenarioEntered.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            Assert.Null(h.Maintenance.ForModel(serving.Id));
            Assert.DoesNotContain(serving.Id, h.Cluster.Stops);
        }
        finally
        {
            h.Suite.ScenarioGate.TrySetResult();
            await h.Jobs.WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(5), ct);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RecoveryReleasesATakenOverDeploymentAndStopsOnlyItsBenchmarkCandidate(bool tuning)
    {
        var ct = TestContext.Current.CancellationToken;
        using var ownership = new OwnershipStore(Options.Create(new MirbadLLMOptions { DataPath = _dataPath }));
        var h = Create(ownership: ownership);
        var original = Saved with { Placement = new ModelPlacement("node-a") };
        var changed = original with { MaxModelLen = 8192 };
        await h.Registry.UpsertAsync(changed, ct);
        h.Cluster.Running(changed, tuning: tuning);
        var id = Guid.NewGuid();
        await h.Store.SaveScenarioJobAsync(new(id, new([], [], [], 1, false), [], DateTimeOffset.UtcNow,
            "Interrupted", "Pending", "node-a", Roster: new([original], [original], [original.Id])));
        var acquired = await ownership.TryAcquireAsync(new OwnershipRecord
        {
            Id = $"scenario-{id:N}-{original.Id}", ModelId = original.Id, Kind = OwnershipKind.Job,
            Stage = "benchmark", StartedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
        }, ct);
        Assert.True(acquired.Acquired);

        await h.Jobs.RecoverNodeAsync("node-a", ct);

        var job = Assert.Single(await h.Store.ScenarioJobsAsync(ct));
        Assert.Equal("Operator takeover", job.Restoration);
        Assert.Contains("changed since the reservation", job.RecoveryNote, StringComparison.Ordinal);
        Assert.Null(await ownership.GetForModelAsync(original.Id, ct));
        Assert.Empty(h.Cluster.Launches);
        Assert.Equal(tuning ? ModelState.Stopped : ModelState.Ready, (await h.Cluster.GetStatusAsync(original.Id, ct)).State);
        Assert.Equal(tuning, h.Cluster.Stops.Contains(original.Id));
    }

    [Fact]
    public async Task WindowsTrialJournalRetriesWhenAnExternalReaderTemporarilyBlocksReplacement()
    {
        if (!OperatingSystem.IsWindows()) return;
        var h = Create();
        var ct = TestContext.Current.CancellationToken;
        var scenario = await h.Store.SaveRevisionAsync(null, "First", "First task", "One", ct);
        var run = new ScenarioExecution(Guid.NewGuid(), scenario, Saved, DateTimeOffset.UtcNow, [], "Running");
        await h.Store.SaveExecutionAsync(run);

        Task write;
        using (File.OpenRead(Path.Combine(_dataPath, "scenario-executions", run.Id.ToString("N") + ".json")))
        {
            write = h.Store.SaveExecutionAsync(run with { Status = "Completed" });
            await Task.Delay(TimeSpan.FromMilliseconds(50), ct);
            Assert.False(write.IsCompleted);
        }

        await write.WaitAsync(TimeSpan.FromSeconds(5), ct);
        Assert.Equal("Completed", Assert.Single(await h.Store.ScenarioExecutionsAsync(ct)).Status);
    }

    [Fact]
    public async Task SharingAndRemovingAnOriginalKeepsOneWithdrawalReceipt()
    {
        var h = Create();
        var input = new ScenarioInput(Guid.NewGuid(),"Private scan.png","image","");
        var revision = await h.Store.SaveRevisionAsync(null,"Scan","Extract invoice","Return JSON",[input],null,
            new Dictionary<Guid,ScenarioInputData> {{input.Id,new([1,2,3],new(null,"data:image/png;base64,AQID"))}},TestContext.Current.CancellationToken);
        var now = DateTimeOffset.UtcNow;
        var trial = new ScenarioTrial(4096,1,new(1,null,null,null,"private output"),null);
        var run = new ScenarioExecution(Guid.NewGuid(),revision,Saved,now,[trial],"Completed",now);
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(h.Store);
        ctx.Services.AddHttpClient();
        ctx.Services.AddSingleton<Microsoft.Extensions.Configuration.IConfiguration>(new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());
        ctx.Services.AddSingleton<AlmanacPublisher>();
        // The share dialog of the job page (option C): the options on the left, the public snapshot on the right.
        var cut = ctx.Render<global::MirbadLLM.Web.Components.Ui.CScope>(s => s.AddChildContent<global::MirbadLLM.Web.Components.Ui.ScenarioShare>(p=>p.Add(c=>c.Run,run).Add(c=>c.Trial,trial)));
        cut.Find("[data-testid=share-open]").Click();
        cut.WaitForAssertion(()=>Assert.NotNull(cut.Find("[data-testid=share-publish-json]")));
        var source=cut.FindComponent<global::MirbadLLM.Web.Components.Ui.AlmanacSubmit>().Instance.Source;
        Assert.DoesNotContain(input.Name,cut.Find("[data-testid=share-publish-json]").TextContent);
        cut.FindAll("[data-testid=share-options] input[type=checkbox]")[^1].Change(true);
        cut.WaitForAssertion(()=>Assert.Contains(input.Name,cut.Find("[data-testid=share-publish-json]").TextContent));
        Assert.Equal(source,cut.FindComponent<global::MirbadLLM.Web.Components.Ui.AlmanacSubmit>().Instance.Source);
        cut.FindAll("[data-testid=share-options] input[type=checkbox]")[^1].Change(false);
        cut.WaitForAssertion(()=>Assert.DoesNotContain(input.Name,cut.Find("[data-testid=share-publish-json]").TextContent));
        Assert.Equal(source,cut.FindComponent<global::MirbadLLM.Web.Components.Ui.AlmanacSubmit>().Instance.Source);
    }

    [Fact]
    public async Task StudioSavesImageRevisionAndOffersVisionTensorFold()
    {
        var h = Create();
        h.Registry.Add(Saved with {Id = "vision", ServedName = "Inkling Vision", Runtime = RuntimeKind.TensorFold, Tags = [ModelTags.Vision]});
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(h.Store);
        ctx.Services.AddSingleton(h.Jobs);
        ctx.Services.AddSingleton<IModelRegistry>(h.Registry);
        ctx.Services.AddSingleton(new global::MirbadLLM.Web.Components.Ui.Toasts());
        var cut = ctx.Render<global::MirbadLLM.Web.Components.Pages.Scenarios>();
        Task Click(string testId) => cut.WaitForElement($"[data-testid={testId}]").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        await Click("scenarios-first-example"); // no scenario yet: start from the invoice example, which asks first
        await Click("scenario-example-dialog-confirm");
        cut.FindComponent<Microsoft.AspNetCore.Components.Forms.InputFile>().UploadFiles(InputFileContent.CreateFromBinary(
            Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jP1sAAAAASUVORK5CYII="), "invoice.png", contentType: "image/png"));
        await Click("input-add");
        cut.WaitForAssertion(() => Assert.Contains("invoice.png", cut.Find("[data-testid=scenario-inputs]").TextContent));
        Assert.Empty(await h.Store.ScenarioRevisionsAsync(TestContext.Current.CancellationToken));
        await Click("scenario-save");
        cut.WaitForAssertion(() => Assert.StartsWith("Revision 1 saved at ", cut.Find("[data-testid=scenario-save-result]").TextContent.Trim(), StringComparison.Ordinal));
        Assert.DoesNotContain("Qwen · qwen", cut.Markup);
        var revision = Assert.Single(await h.Store.ScenarioRevisionsAsync(TestContext.Current.CancellationToken));
        Assert.Equal("invoice.png",Assert.Single(revision.Inputs!).Name);
    }

    [Fact]
    public async Task ScenarioSweepPersistsEveryModelAndWindowAndRestoresBoth()
    {
        var h = Create();
        var other = Saved with { Id = "second", ServedName = "Second" };
        h.Registry.Add(other);
        h.Cluster.Running(other);
        var ct = TestContext.Current.CancellationToken;
        var revision = await h.Store.SaveRevisionAsync(null, "CSV", "Extract data", "Invoice", ct);
        await h.Jobs.ExecuteScenariosAsync(revision, [Saved.Id,other.Id], [4096,8192], 2, ct);
        var runs = await h.Store.ScenarioExecutionsAsync(ct);
        Assert.Equal(2,runs.Count);
        foreach (var run in runs)
        {
            Assert.Equal("Completed",run.Status);
            Assert.Equal([4096,4096,8192,8192],run.Trials.Select(t=>t.Window));
            Assert.All(run.Trials,t=>Assert.Equal($"Invoice:{t.Window}",t.Sample?.Output));
            Assert.Equal(FakeCluster.Hash(run.Model),await h.Cluster.GetLaunchedConfigHashAsync(run.Model.Id,ct));
        }
        Assert.Empty(await h.Cluster.ListTuningContainersAsync(ct));
        Assert.Null(h.Maintenance.Current);
    }

    [Fact]
    public async Task BatchRunsBothScenariosOnEachTargetAndUnloads()
    {
        var h = Create();
        var ct = TestContext.Current.CancellationToken;
        var first = Saved with { Id = "batch-a", Placement = new ModelPlacement("node-a") };
        var second = first with { Id = "batch-b", Placement = new ModelPlacement("node-b") };
        h.Registry.Add(first);
        h.Registry.Add(second);
        var a = await h.Store.SaveRevisionAsync(null, "First", "First task", "One", ct);
        var b = await h.Store.SaveRevisionAsync(null, "Second", "Second task", "Two", ct);
        await h.Jobs.ExecuteScenarioPlanAsync([a,b], [second.Id,first.Id], [4096], 1, true, ct);
        var runs = (await h.Store.ScenarioExecutionsAsync(ct)).OrderBy(r => r.StartedAt).ToList();
        Assert.Equal([first.Id,first.Id,second.Id,second.Id], runs.Select(r => r.Model.Id));
        Assert.All(runs, r => Assert.Equal("Completed", r.Status));
        Assert.Equal(ModelState.Stopped, (await h.Cluster.GetStatusAsync(first.Id, ct)).State);
        Assert.Equal(ModelState.Stopped, (await h.Cluster.GetStatusAsync(second.Id, ct)).State);
    }

    [Fact]
    public async Task InterruptedContextSweepRestoresEvenWhenCandidateContainerIsGone()
    {
        var h = Create();
        var ct = TestContext.Current.CancellationToken;
        var scenario = await h.Store.SaveRevisionAsync(null, "CSV", "Extract data", "Invoice", ct);
        var run = new ScenarioExecution(Guid.NewGuid(),scenario,Saved,DateTimeOffset.UtcNow,[],"Running",RestorePending:true);
        await h.Store.SaveExecutionAsync(run);
        await h.Cluster.StopAsync(Saved.Id,ct);
        await h.Jobs.RecoverAsync(ct);
        var recovered = Assert.Single(await h.Store.ScenarioExecutionsAsync(ct));
        Assert.False(recovered.RestorePending);
        Assert.Equal("Interrupted",recovered.Status);
        Assert.Equal(FakeCluster.Hash(Saved),await h.Cluster.GetLaunchedConfigHashAsync(Saved.Id,ct));
    }

    // ------------------------------------------------------------ on-demand benchmark

    [Fact]
    public async Task Benchmark_HoldsMaintenanceWhileRunning_PersistsWithSettingsAndHash_ThenClearsIt()
    {
        var h = Create();
        h.Suite.Gate = new TaskCompletionSource();

        var job = await h.Jobs.StartBenchmarkAsync("qwen", TestContext.Current.CancellationToken);

        Assert.Equal(JobKind.Benchmark, job.Kind);
        Assert.NotNull(h.Maintenance.Current);
        Assert.Equal("benchmark", h.Maintenance.Current!.JobKind);
        Assert.True(File.Exists(Path.Combine(_dataPath, "maintenance.json")));

        h.Suite.Gate.SetResult();
        await h.Jobs.WhenIdleAsync();

        Assert.Null(h.Maintenance.Current);
        Assert.False(File.Exists(Path.Combine(_dataPath, "maintenance.json")));
        Assert.Null(h.Jobs.Current);
        Assert.Equal("Completed", h.Jobs.LastOutcome!.Status);
        Assert.Empty(h.Cluster.Launches); // no restart, no setting change

        var runs = await h.Store.ListBenchmarksAsync("qwen", TestContext.Current.CancellationToken);
        var run = Assert.Single(runs);
        Assert.Equal(BenchmarkOrigin.OnDemand, run.Origin);
        Assert.Equal(Saved.Speculative, run.Settings.Speculative);
        Assert.Equal(FakeCluster.Hash(Saved), run.ConfigHash);
        Assert.NotNull(run.Result);
        Assert.True(File.Exists(Path.Combine(_dataPath, "benchmarks", "qwen", run.Id + ".json")));
        Assert.Equal(new Uri("http://ss-qwen:8000/"), h.Suite.Targets[0].BaseUri);
    }

    [Fact]
    public async Task Benchmark_RefusedWhenModelIsNotReady()
    {
        var h = Create();
        await h.Cluster.StopAsync("qwen", TestContext.Current.CancellationToken);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => h.Jobs.StartBenchmarkAsync("qwen", TestContext.Current.CancellationToken));
        Assert.Contains("not Ready", ex.Message, StringComparison.Ordinal);
        Assert.Null(h.Maintenance.Current);
    }

    [Fact]
    public async Task Benchmark_RefusedWhileTuningRuns_WithAClearMessage()
    {
        var h = Create();
        h.Suite.Gate = new TaskCompletionSource();
        await h.Jobs.StartTuningAsync("qwen", TuningGoal.Balanced, [TuningDimension.MaxNumSeqs], TestContext.Current.CancellationToken);

        var ex = await Assert.ThrowsAsync<JobConflictException>(() => h.Jobs.StartBenchmarkAsync("qwen", TestContext.Current.CancellationToken));
        Assert.Equal("A tuning run on qwen is in progress, so a benchmark can't start. Wait for it to finish or cancel it first.", ex.Message);

        h.Jobs.Cancel();
        h.Suite.Gate.SetResult();
        await h.Jobs.WhenIdleAsync();
    }

    [Fact]
    public async Task Tuning_RefusedWhileBenchmarkRuns()
    {
        var h = Create();
        h.Suite.Gate = new TaskCompletionSource();
        await h.Jobs.StartBenchmarkAsync("qwen", TestContext.Current.CancellationToken);

        var ex = await Assert.ThrowsAsync<JobConflictException>(() => h.Jobs.StartTuningAsync("qwen", TuningGoal.Balanced, null, TestContext.Current.CancellationToken));
        Assert.Contains("A benchmark on qwen is in progress", ex.Message, StringComparison.Ordinal);

        h.Suite.Gate.SetResult();
        await h.Jobs.WhenIdleAsync();
    }

    [Fact]
    public async Task Benchmark_Cancelled_ClearsMaintenance_AndIsNotPersisted()
    {
        var h = Create();
        h.Suite.Gate = new TaskCompletionSource();
        await h.Jobs.StartBenchmarkAsync("qwen", TestContext.Current.CancellationToken);

        Assert.True(h.Jobs.Cancel(JobKind.Benchmark));
        await h.Jobs.WhenIdleAsync();

        Assert.Null(h.Maintenance.Current);
        Assert.Equal("Cancelled", h.Jobs.LastOutcome!.Status);
        Assert.Empty(await h.Store.ListBenchmarksAsync("qwen", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Benchmark_SuiteFailure_IsRecorded_AndMaintenanceCleared()
    {
        var h = Create();
        h.Suite.Score = _ => throw new BenchmarkRequestException(500, "boom");

        await h.Jobs.StartBenchmarkAsync("qwen", TestContext.Current.CancellationToken);
        await h.Jobs.WhenIdleAsync();

        Assert.Null(h.Maintenance.Current);
        Assert.Equal("Failed", h.Jobs.LastOutcome!.Status);
        var run = Assert.Single(await h.Store.ListBenchmarksAsync("qwen", TestContext.Current.CancellationToken));
        Assert.Null(run.Result);
        Assert.Contains("HTTP 500", run.Error, StringComparison.Ordinal);
    }

    // ------------------------------------------------------------ quiet box

    [Fact]
    public async Task Drain_ReturnsTrue_OnceEveryReadyModelReportsNoRunningOrWaitingRequests()
    {
        var h = Create();
        var since = DateTimeOffset.UtcNow.AddSeconds(-1);
        h.History.ModelSamplesById["qwen"] = [new ModelSample(DateTimeOffset.UtcNow, Results.Kpis(0, 0))];

        Assert.True(await h.Jobs.DrainAsync(since, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Drain_TimesOut_WhenRequestsStayInFlight()
    {
        var h = Create();
        var since = DateTimeOffset.UtcNow.AddSeconds(-1);
        h.History.ModelSamplesById["qwen"] = [new ModelSample(DateTimeOffset.UtcNow, Results.Kpis(running: 2, waiting: 1))];

        Assert.False(await h.Jobs.DrainAsync(since, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Drain_IgnoresSamplesTakenBeforeThePause()
    {
        var h = Create();
        var since = DateTimeOffset.UtcNow;
        h.History.ModelSamplesById["qwen"] = [new ModelSample(since.AddSeconds(-10), Results.Kpis(running: 5))];

        // Only a stale busy sample: nothing fresh says busy, so the drain completes at the timeout without flagging.
        Assert.True(await h.Jobs.DrainAsync(since, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task InFlightRequestsAtStart_MarkTheResultNoisy()
    {
        var h = Create();
        h.History.ModelSamplesById["qwen"] = [new ModelSample(DateTimeOffset.UtcNow.AddMinutes(1), Results.Kpis(running: 3))];

        await h.Jobs.StartBenchmarkAsync("qwen", TestContext.Current.CancellationToken);
        await h.Jobs.WhenIdleAsync();

        var run = Assert.Single(await h.Store.ListBenchmarksAsync("qwen", TestContext.Current.CancellationToken));
        Assert.True(run.Result!.Noise.Noisy);
        Assert.Contains(run.Result.Noise.Reasons, r => r.StartsWith("noisy: in-flight requests at start", StringComparison.Ordinal));
    }

    [Fact]
    public async Task GpuIdleCheck_WarnsWhenOtherGpuWorkIsActive_AndTheResultRecordsIt()
    {
        var h = Create(gpu: 35);

        var reading = await h.Jobs.SampleGpuIdleAsync(TestContext.Current.CancellationToken);
        Assert.True(reading.Busy);
        Assert.Equal(35, reading.AveragePercent);

        await h.Jobs.StartBenchmarkAsync("qwen", TestContext.Current.CancellationToken);
        await h.Jobs.WhenIdleAsync();
        var run = Assert.Single(await h.Store.ListBenchmarksAsync("qwen", TestContext.Current.CancellationToken));
        Assert.Equal(35, run.Result!.Noise.IdleGpuPercent);
        Assert.Contains(run.Result.Noise.Reasons, r => r.Contains("GPU was 35% busy", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StartJobDialog_SaysTheWholeApiPauses_OrOnlyTheModelsNodeWhenTheWindowIsNodeScoped(bool nodeScoped)
    {
        // MN-124: the benchmark/tune dialog said the whole API pauses even when the job's window is node-scoped (D83/D101).
        var h = Create(gpu: 4);
        h.Registry.Add(Saved with { Placement = new ModelPlacement("pc") });
        using var nodes = new MirbadLLM.Orchestration.Nodes.JsonNodeRegistry(
            Options.Create(new MirbadLLMOptions { DataPath = _dataPath }), TimeProvider.System);
        using var ctx = new Bunit.BunitContext();
        ctx.JSInterop.Mode = Bunit.JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(h.Jobs);
        ctx.Services.AddSingleton<IModelRegistry>(h.Registry);
        ctx.Services.AddSingleton(new MirbadLLM.Orchestration.Multinode.NodeScopedMaintenancePolicy(nodeScoped, nodes));
        var cut = ctx.Render<MirbadLLM.Web.Components.Ui.StartJobDialog>(p => p
            .Add(d => d.Title, "Benchmark Qwen?").Add(d => d.ConfirmLabel, "Run").Add(d => d.Estimate, "about 1 min")
            .Add(d => d.ModelId, "qwen").Add(d => d.TestId, "job"));

        await cut.InvokeAsync(() => cut.Instance.Show());
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=job-gpu-idle]")), TimeSpan.FromSeconds(10));
        string text = cut.Find("[data-testid=job-maintenance]").TextContent;
        if (nodeScoped)
        {
            Assert.Contains("Pauses pc for about 1 min", text, StringComparison.Ordinal);
            Assert.Contains("Clients of Qwen get 503", text, StringComparison.Ordinal);
        }
        else
        {
            Assert.Contains("Pauses the API for every model for about 1 min", text, StringComparison.Ordinal);
            Assert.Contains("Clients of every model get 503", text, StringComparison.Ordinal);
            Assert.DoesNotContain("node", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task GpuIdleCheck_QuietGpu_IsNotBusy()
    {
        var h = Create(gpu: 4);
        var reading = await h.Jobs.SampleGpuIdleAsync(TestContext.Current.CancellationToken);
        Assert.False(reading.Busy);
    }

    [Fact]
    public void MaintenanceFlag_LeftByAPreviousProcess_IsClearedOnBoot()
    {
        Directory.CreateDirectory(_dataPath);
        string file = Path.Combine(_dataPath, "maintenance.json");
        File.WriteAllText(file, """{"JobId":"old","JobKind":"tuning","ModelId":"qwen"}""");

        var maintenance = new MaintenanceModeService(Options.Create(new MirbadLLMOptions { DataPath = _dataPath }));

        Assert.True(maintenance.ClearedStaleFlagOnBoot);
        Assert.Null(maintenance.Current);
        Assert.False(File.Exists(file));
    }

    // ------------------------------------------------------------ tuning

    [Fact]
    public async Task Tuning_RestartsEachCandidate_WaitsForReady_Benchmarks_ThenRestoresTheSavedDefinition()
    {
        var h = Create();

        // Faster with more sequences; speculative off is slowest.
        h.Suite.Score = d => Results.Make(
            n1: d.Speculative is null ? 8 : 10 + d.Speculative.NumSpeculativeTokens,
            n16: 100 + d.MaxNumSeqs);

        await h.Jobs.StartTuningAsync("qwen", TuningGoal.Balanced, [TuningDimension.SpeculativeDecoding, TuningDimension.MaxNumSeqs],
            TestContext.Current.CancellationToken);
        await h.Jobs.WhenIdleAsync();

        var run = Assert.Single(await h.Store.ListTuningAsync("qwen", TestContext.Current.CancellationToken));
        Assert.Equal(TuningRunStatus.Completed, run.Status);

        // Baseline reused (running container already has the saved hash); MTP × 2 and seqs 16 are duplicates.
        Assert.Equal(
            ["Baseline (saved settings)", "Speculative off", "MTP × 1", "MTP × 3", "Max num seqs 8", "Max num seqs 32"],
            run.Candidates.Select(c => c.Label));
        Assert.Null(run.Candidates[0].StartupSeconds);

        // Every candidate launched as a labelled tuning container; the saved registry entry never changed.
        var tuningLaunches = h.Cluster.Launches.Take(5).ToList();
        Assert.All(tuningLaunches, l => Assert.True(l.Options.Tuning));
        Assert.Equal(Saved, await h.Registry.GetAsync("qwen", TestContext.Current.CancellationToken));

        // Coordinate descent: seqs candidates build on the best speculative setting (MTP × 3).
        Assert.Equal(new SpeculativeDecoding("mtp", 3), run.Candidates[4].Settings.Speculative);

        // Winner: MTP × 3 with 32 seqs; gain reported against the baseline.
        Assert.Equal("Max num seqs 32", run.Winner!.Label);
        Assert.True(run.WinnerGainPercent > 0);

        // Restored: the last launch is the saved definition, unlabelled.
        var last = h.Cluster.Launches[^1];
        Assert.Equal(Saved, last.Definition);
        Assert.False(last.Options.Tuning);
        Assert.Null(h.Maintenance.Current);
        Assert.Empty(await h.Cluster.ListTuningContainersAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Tuning_FailedCandidate_IsRecordedWithItsCause_AndTheRunContinues()
    {
        var h = Create();
        h.Cluster.FailWith = d => d.Speculative is { NumSpeculativeTokens: 1 }
            ? "Cause: RuntimeError: CUBLAS_STATUS_INTERNAL_ERROR when calling cublasGemmEx\n\nlog tail"
            : null;

        await h.Jobs.StartTuningAsync("qwen", TuningGoal.SingleUser, [TuningDimension.SpeculativeDecoding], TestContext.Current.CancellationToken);
        await h.Jobs.WhenIdleAsync();

        var run = Assert.Single(await h.Store.ListTuningAsync("qwen", TestContext.Current.CancellationToken));
        var failed = Assert.Single(run.Candidates, c => c.Label == "MTP × 1");
        Assert.Equal(CandidateOutcome.Failed, failed.Outcome);
        Assert.Equal("Failed to start: RuntimeError: CUBLAS_STATUS_INTERNAL_ERROR when calling cublasGemmEx", failed.Reason);
        Assert.Null(failed.Result);
        Assert.Contains(run.Candidates, c => c.Label == "MTP × 3" && c.Outcome == CandidateOutcome.Accepted);
        Assert.Equal(TuningRunStatus.Completed, run.Status);
    }

    [Fact]
    public async Task Tuning_GuardrailFailure_RejectsTheCandidateRegardlessOfSpeed()
    {
        var h = Create();
        h.Suite.Score = d => d.MaxNumSeqs == 32 ? Results.Make(50, 900, qa: 5) : Results.Make(10, 100);

        await h.Jobs.StartTuningAsync("qwen", TuningGoal.ManyAgents, [TuningDimension.MaxNumSeqs], TestContext.Current.CancellationToken);
        await h.Jobs.WhenIdleAsync();

        var run = Assert.Single(await h.Store.ListTuningAsync("qwen", TestContext.Current.CancellationToken));
        var fast = Assert.Single(run.Candidates, c => c.Label == "Max num seqs 32");
        Assert.Equal(CandidateOutcome.Rejected, fast.Outcome);
        Assert.Contains("Objective answers 5/8", fast.Reason, StringComparison.Ordinal);
        Assert.NotEqual("Max num seqs 32", run.Winner!.Label);
    }

    [Fact]
    public async Task Tuning_Cancel_RestoresTheSavedDefinition_AndClearsMaintenance()
    {
        var h = Create();
        await h.Cluster.StopAsync("qwen", TestContext.Current.CancellationToken);
        h.Cluster.Running(Saved); // running with the saved settings
        h.Suite.Gate = new TaskCompletionSource();

        await h.Jobs.StartTuningAsync("qwen", TuningGoal.Balanced, [TuningDimension.MaxNumSeqs], TestContext.Current.CancellationToken);
        while (h.Suite.Runs == 0)
        {
            await Task.Delay(1, TestContext.Current.CancellationToken);
        }

        Assert.NotNull(h.Maintenance.Current);
        Assert.Equal("tuning", h.Maintenance.Current!.JobKind);
        Assert.True(h.Jobs.Cancel(JobKind.Tuning));
        await h.Jobs.WhenIdleAsync();

        var run = Assert.Single(await h.Store.ListTuningAsync("qwen", TestContext.Current.CancellationToken));
        Assert.Equal(TuningRunStatus.Cancelled, run.Status);
        Assert.Null(run.WinnerIndex);
        Assert.Null(h.Maintenance.Current);
        Assert.Equal(FakeCluster.Hash(Saved), await h.Cluster.GetLaunchedConfigHashAsync("qwen", TestContext.Current.CancellationToken));
        Assert.Empty(await h.Cluster.ListTuningContainersAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Tuning_BaselineThatCannotBeMeasured_FailsTheRun_AndStillRestores()
    {
        var h = Create();
        h.Suite.Score = _ => throw new BenchmarkRequestException(503, "down");

        await h.Jobs.StartTuningAsync("qwen", TuningGoal.Balanced, [TuningDimension.MaxNumSeqs], TestContext.Current.CancellationToken);
        await h.Jobs.WhenIdleAsync();

        var run = Assert.Single(await h.Store.ListTuningAsync("qwen", TestContext.Current.CancellationToken));
        Assert.Equal(TuningRunStatus.Failed, run.Status);
        Assert.Contains("baseline", run.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Null(h.Maintenance.Current);
        Assert.Equal("Failed", h.Jobs.LastOutcome!.Status);
    }

    [Fact]
    public async Task Tuning_ModelThatWasStopped_IsStoppedAgainAtTheEnd()
    {
        var h = Create();
        await h.Cluster.StopAsync("qwen", TestContext.Current.CancellationToken);
        h.Cluster.Stops.Clear();

        await h.Jobs.StartTuningAsync("qwen", TuningGoal.Balanced, [TuningDimension.MaxNumSeqs], TestContext.Current.CancellationToken);
        await h.Jobs.WhenIdleAsync();

        var run = Assert.Single(await h.Store.ListTuningAsync("qwen", TestContext.Current.CancellationToken));
        Assert.True(h.Cluster.Launches[0].Options.Tuning); // baseline had to be started
        Assert.NotNull(run.Candidates[0].StartupSeconds);
        Assert.Equal(["qwen"], h.Cluster.Stops);
    }

    [Fact]
    public async Task Recovery_RelaunchesModelsLeftRunningATuningCandidate()
    {
        var h = Create();
        h.Cluster.Running(Saved with { MaxNumSeqs = 8 }, tuning: true);

        await h.Jobs.RecoverAsync(TestContext.Current.CancellationToken);

        var launch = Assert.Single(h.Cluster.Launches);
        Assert.Equal(Saved, launch.Definition);
        Assert.False(launch.Options.Tuning);
    }

    [Fact]
    public async Task Preview_ShowsThePlan_AndReusesTheRunningBaselineWhenItMatches()
    {
        var h = Create();

        var preview = await h.Jobs.PreviewTuningAsync("qwen", null, TestContext.Current.CancellationToken);

        Assert.True(preview.ReusesRunningBaseline);
        Assert.Equal(
            ["Baseline (saved settings)", "Speculative off", "MTP × 1", "MTP × 3", "Max num seqs 8", "Max num seqs 32",
             "Batched tokens 2,048", "Batched tokens 8,192", "Batched tokens 16,384"],
            preview.Plan.PreviewCandidates.Select(c => c.Label));
        Assert.True(preview.Estimate > TimeSpan.Zero);
    }
}
