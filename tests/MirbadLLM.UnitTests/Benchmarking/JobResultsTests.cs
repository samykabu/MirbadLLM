using System.Text.Json;
using Bunit;
using TestContext = Xunit.TestContext;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.UnitTests.Benchmarking.Fakes;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web.Components.Pages;
using FakeModelRegistry = MirbadLLM.UnitTests.Orchestration.Fakes.FakeModelRegistry;

#pragma warning disable CA1707 // underscore test names

namespace MirbadLLM.UnitTests.Benchmarking;

/// <summary>
/// The private Jobs screen and the evidence it needs: grouping saved records by durable job, deployment, scenario and
/// trial (planned trials without a record never become measurements), the restoration and publication questions kept
/// apart, standalone and legacy records preserved, and the opt-in public evidence leaving v1 payloads untouched.
/// </summary>
public sealed class JobResultsTests : IDisposable
{
    private readonly string _dataPath = Path.Combine(Path.GetTempPath(), "mirbadllm-jobresults-" + Guid.NewGuid().ToString("N"));

    private static readonly ModelDefinition Alpha = new()
    {
        Id = "alpha", ServedName = "Alpha 8B", ModelPath = "Alpha", MemoryBudgetGiB = 20, MaxModelLen = 16_384, Placement = new ModelPlacement("node-a"),
    };

    private static readonly ModelDefinition Beta = Alpha with { Id = "beta", ServedName = "Beta 4B", Placement = new ModelPlacement("node-b") };

    private static readonly ScenarioRevision First = new(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, "Summarize", "Summarize a memo", "Summarize this.");
    private static readonly ScenarioRevision Second = new(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, "Extract", "Extract fields", "Extract these.");

    public void Dispose()
    {
        if (Directory.Exists(_dataPath)) Directory.Delete(_dataPath, recursive: true);
    }

    private static ScenarioTrial Ok(int window, int repetition, double elapsed = 4, double first = 0.5, int output = 351) =>
        new(window, repetition, new ScenarioSample(elapsed, first, 900, output, "answer", "stop"), null);

    private static ScenarioJob Job(string evaluation = "Running", string restoration = "Pending", string? node = "node-a", ScenarioRoster? roster = null) =>
        new(Guid.NewGuid(), new ScenarioPlan([First.Revision, Second.Revision], ["alpha", "beta"], [4096, 8192], 2, PresetProtocol: false), [],
            DateTimeOffset.UtcNow.AddMinutes(-5), evaluation, restoration, node, Roster: roster);

    private static ScenarioExecution Execution(Guid? job, ModelDefinition model, ScenarioRevision scenario, IReadOnlyList<ScenarioTrial> trials,
        string status = "Running", DateTimeOffset? finished = null) =>
        new(Guid.NewGuid(), scenario, model, DateTimeOffset.UtcNow.AddMinutes(-4), trials, status, finished, JobId: job)
        {
            Protocol = new ScenarioProtocol([4096, 8192], 2, null, false),
        };

    private static IReadOnlyList<JobGroup> Build(IReadOnlyList<ScenarioJob> jobs, IReadOnlyList<ScenarioExecution> runs, bool running,
        IReadOnlyList<PublicationRecord>? publications = null) =>
        BenchmarkJobResults.Build(jobs, runs, [First, Second], publications ?? [], _ => running, _ => false,
            new Dictionary<string, ModelDefinition>(StringComparer.Ordinal) { ["alpha"] = Alpha, ["beta"] = Beta });

    [Fact]
    public void A_running_job_groups_real_trials_and_shows_unrecorded_trials_as_running_or_queued()
    {
        var job = Job();
        var run = Execution(job.Id, Alpha, First, [Ok(4096, 1), new ScenarioTrial(4096, 2, null, "HTTP 500")]);

        var group = Assert.Single(Build([job], [run], running: true));

        Assert.Equal(JobOutcomeState.Running, group.State);
        Assert.Equal(["alpha", "beta"], group.Models.Select(m => m.ModelId));
        var alpha = group.Models[0];
        Assert.Equal(["Summarize", "Extract"], alpha.Scenarios.Select(s => s.Title));
        var cells = alpha.Scenarios[0].Cells;
        Assert.Equal([TrialCellState.Done, TrialCellState.Failed, TrialCellState.Running, TrialCellState.Queued], cells.Select(c => c.State));
        Assert.All(cells.Skip(1), c => Assert.Null(c.Trial?.Sample)); // no fabricated measurement for any cell without a record
        Assert.Equal(350 / 3.5, alpha.Scenarios[0].Windows.Single(w => w.Window == 4096).DecodeMedian!.Value, 3);
        Assert.Null(alpha.Scenarios[0].Windows.Single(w => w.Window == 8192).DecodeMedian);
        Assert.All(alpha.Scenarios[1].Cells, c => Assert.Equal(TrialCellState.Queued, c.State));
        Assert.Equal(RestorationState.Pending, alpha.Restoration);
        Assert.Equal(RestorationState.Pending, group.Models[1].Restoration);
        Assert.Contains("after node-a", group.Models[1].RestorationNote, StringComparison.Ordinal);
        Assert.Equal(1, group.TrialsDone);
        Assert.Equal(16, group.TrialsTotal);
    }

    [Fact]
    public void A_job_that_failed_on_its_first_node_marks_the_rest_not_run_and_needs_attention()
    {
        var job = Job("Failed", "Verified");
        var run = Execution(job.Id, Alpha, First, [Ok(4096, 1)], "Failed", DateTimeOffset.UtcNow);

        var group = Assert.Single(Build([job], [run], running: false));

        Assert.Equal(JobOutcomeState.Attention, group.State);
        Assert.Equal(RestorationState.Restored, group.Models[0].Restoration);
        Assert.Equal(RestorationState.NotNeeded, group.Models[1].Restoration);
        Assert.Contains("Not reached", group.Models[1].RestorationNote, StringComparison.Ordinal);
        Assert.Equal(TrialCellState.NotRun, group.Models[0].Scenarios[0].Cells[1].State);
        Assert.All(group.Models[1].Scenarios.SelectMany(s => s.Cells), c => Assert.Equal(TrialCellState.NotRun, c.State));
    }

    [Fact]
    public void Restoration_failure_is_attributed_to_the_unverified_deployment_only()
    {
        var job = Job("Completed", "Recovery required", roster: new ScenarioRoster([Alpha], [Alpha], ["alpha"], ["alpha"]));
        var group = Assert.Single(Build([job], [], running: false));

        Assert.Equal(RestorationState.Failed, group.Models[0].Restoration);
        Assert.Equal(JobOutcomeState.Attention, group.State);
        Assert.Equal(RestorationState.NotNeeded, group.Models[1].Restoration); // node-b was never touched
        Assert.Equal(0, group.RestoredModels);
        Assert.Equal(1, group.SettledModels);
    }

    [Fact]
    public void Earlier_nodes_read_settled_not_verified_and_queued_preset_scenarios_use_their_own_protocol()
    {
        var job = Job("Running", "Pending", node: "node-b");

        var group = Assert.Single(Build([job], [], running: true));

        Assert.Equal(RestorationState.Settled, group.Models[0].Restoration); // node-a finished before node-b; how it settled is not kept per node
        Assert.Equal(0, group.RestoredModels);
        Assert.Equal(RestorationState.Pending, group.Models[1].Restoration);
        Assert.All(group.Models[0].Scenarios.SelectMany(s => s.Windows), w => Assert.Equal("queued", w.State));

        // A built-in scenario under the suite protocol plans its own windows and three trials before any record exists.
        var policy = new ScenarioRevision(ScenarioCatalog.All[2].Revision, Guid.NewGuid(), DateTimeOffset.UtcNow, "Find the rule in force", "Built-in", "Prompt");
        var preset = new ScenarioJob(Guid.NewGuid(), new ScenarioPlan([policy.Revision], ["alpha"], [8192], 1, PresetProtocol: true), [], DateTimeOffset.UtcNow, "Queued");
        var queued = BenchmarkJobResults.Build([preset], [], [policy], [], _ => true, _ => false)[0].Models.Single().Scenarios.Single();
        Assert.Equal("Find the rule in force", queued.Title);
        Assert.Equal(9, queued.Cells.Count);
        Assert.Equal([4096, 16384, 65536], queued.Cells.Select(c => c.Window).Distinct());
        Assert.All(queued.Cells, c => Assert.Equal(TrialCellState.Queued, c.State));
    }

    [Fact]
    public void Standalone_and_orphaned_records_stay_visible_in_their_own_group()
    {
        var legacy = new ScenarioExecution(Guid.NewGuid(), First, Alpha, DateTimeOffset.UtcNow.AddDays(-30), [Ok(4096, 1), Ok(4096, 2)], "Completed", DateTimeOffset.UtcNow.AddDays(-30));
        var orphan = Execution(Guid.NewGuid(), Beta, Second, [Ok(8192, 1)], "Completed", DateTimeOffset.UtcNow);

        var group = Assert.Single(Build([], [legacy, orphan], running: false));

        Assert.True(group.Standalone);
        Assert.Equal(BenchmarkJobResults.StandaloneKey, group.Key);
        Assert.Equal(["alpha", "beta"], group.Models.Select(m => m.ModelId));
        Assert.Null(legacy.Protocol);
        Assert.Equal(2, group.Models[0].Scenarios.Single().Done); // a legacy record without a protocol shows exactly what it holds
        Assert.Equal(2, group.Models[0].Scenarios.Single().Cells.Count);
        Assert.Equal(RestorationState.Clear, group.Models[0].Restoration);
    }

    [Fact]
    public async Task The_publication_ledger_marks_only_explicitly_published_trials_and_follows_withdrawal()
    {
        var store = new BenchmarkStore(Options.Create(new MirbadLLMOptions { DataPath = _dataPath }));
        var ct = TestContext.Current.CancellationToken;
        var job = Job("Completed", "Verified");
        var run = Execution(job.Id, Alpha, First, [Ok(4096, 1), Ok(4096, 2)], "Completed", DateTimeOffset.UtcNow);
        string source = $"scenario/{run.Id}/4096/2/False/False";
        var publication = Guid.NewGuid();

        await store.RecordPublicationAsync(source, publication, DateTimeOffset.UtcNow, ct);
        var model = Build([job], [run], false, await store.PublicationsAsync(ct))[0].Models[0];
        Assert.Equal([false, true], model.Scenarios[0].Cells.Take(2).Select(c => c.Published));
        Assert.Equal(1, model.PublishedTrials);

        await store.RecordWithdrawalAsync(source, DateTimeOffset.UtcNow, ct);
        var withdrawn = Assert.Single(await store.PublicationsAsync(ct));
        Assert.False(withdrawn.Active);
        Assert.Equal(publication, withdrawn.PublicationId);
        Assert.Equal(0, Build([job], [run], false, [withdrawn])[0].Models[0].PublishedTrials);
        Assert.Null(new PublicationRecord("benchmark\nalpha\n20260101T000000Z", publication, DateTimeOffset.UtcNow).ScenarioTrial);
    }

    [Fact]
    public void A_legacy_execution_file_without_a_protocol_still_reads()
    {
        var run = new ScenarioExecution(Guid.NewGuid(), First, Alpha, DateTimeOffset.UtcNow, [Ok(4096, 1)], "Completed", DateTimeOffset.UtcNow);
        string json = JsonSerializer.Serialize(run, BenchmarkStore.JsonOptions);
        Assert.DoesNotContain("\"protocol\"", json, StringComparison.Ordinal);

        var read = JsonSerializer.Deserialize<ScenarioExecution>(json, BenchmarkStore.JsonOptions)!;
        Assert.Null(read.Protocol);
        var withProtocol = JsonSerializer.Deserialize<ScenarioExecution>(
            JsonSerializer.Serialize(run with { Protocol = new ScenarioProtocol([4096], 3, 512, true) }, BenchmarkStore.JsonOptions), BenchmarkStore.JsonOptions)!;
        Assert.Equal([4096], withProtocol.Protocol!.Windows);
        Assert.Equal(512, withProtocol.Protocol.OutputLimit);
    }

    // ---------------------------------------------------------------- public evidence DTOs

    private static BenchmarkRun Run(BenchmarkResult result) => new("20261206T100000Z", "alpha", BenchmarkOrigin.OnDemand,
        DateTimeOffset.UtcNow.AddMinutes(-9), DateTimeOffset.UtcNow, Alpha, "hash", result, null, false)
    {
        Provenance = new BenchmarkProvenance { NodeId = "secret-node-7", Gpus = [new ProvenanceGpu("GPU-private-uuid", "GB10")] },
    };

    private static BenchmarkResult Measured()
    {
        var baseline = Results.Make(42, 230);
        return baseline with
        {
            Protocol = new BenchmarkProtocol(1, "classic", 1, 3, [1, 16], [256], "max_tokens = min_tokens", "classic stories", 0, "off-requested",
                BenchmarkProtocol.ClientClock, BenchmarkProtocol.PerStreamRule, BenchmarkProtocol.AggregateRule) { PrefillSweepTokens = [4096] },
            PrefillSweep = new PrefillSweepResult(2, [new PrefillSweepPoint(4096, [new(4120, 0.8, 0.1, null), new(4121, 1.0, 0.12, null, "warm timeout")])], [8192]),
        };
    }

    [Fact]
    public void Without_an_opt_in_the_benchmark_snapshot_is_exactly_the_v1_payload()
    {
        var run = Run(Measured());
        Assert.Equal(BenchmarkPublicationPreview.CreateJson(run), BenchmarkPublicationPreview.CreateJson(run, BenchmarkEvidenceOptions.None));
        Assert.DoesNotContain("evidence", BenchmarkPublicationPreview.CreateJson(run), StringComparison.Ordinal);
    }

    [Fact]
    public void Opted_in_evidence_is_versioned_allowlisted_and_free_of_private_identity()
    {
        var run = Run(Measured());
        string json = BenchmarkPublicationPreview.CreateJson(run, new BenchmarkEvidenceOptions(true, true, true));
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32()); // v1 consumers keep accepting it
        var evidence = root.GetProperty("evidence");
        Assert.Equal(1, evidence.GetProperty("version").GetInt32());
        Assert.Equal("classic", evidence.GetProperty("protocol").GetProperty("suite").GetString());
        var point = evidence.GetProperty("prefillSweep").GetProperty("points")[0];
        Assert.Equal(2, point.GetProperty("pairs").GetInt32());
        Assert.Equal(1, point.GetProperty("errors").GetInt32());
        Assert.Equal("repeat-cache-unverified", point.GetProperty("warmArm").GetString());
        Assert.Equal([8192], evidence.GetProperty("prefillSweep").GetProperty("skippedTargets").EnumerateArray().Select(e => e.GetInt32()));
        Assert.Equal(2, evidence.GetProperty("coverage").GetProperty("generation").GetArrayLength());

        string section = evidence.GetRawText();
        Assert.DoesNotContain("secret-node-7", json, StringComparison.Ordinal);
        Assert.DoesNotContain("GPU-private-uuid", json, StringComparison.Ordinal);
        Assert.DoesNotContain("timeout", section, StringComparison.Ordinal); // pair status text stays private; only counts leave
    }

    [Fact]
    public void A_legacy_run_offers_no_protocol_or_sweep_and_never_invents_them()
    {
        var run = Run(Results.Make(42, 230));
        var offered = BenchmarkEvidenceOptions.Available(run);
        Assert.False(offered.Protocol);
        Assert.False(offered.PrefillSweep);

        using var doc = JsonDocument.Parse(BenchmarkPublicationPreview.CreateJson(run, new BenchmarkEvidenceOptions(Protocol: true, PrefillSweep: true)));
        Assert.False(doc.RootElement.TryGetProperty("evidence", out _));
    }

    [Fact]
    public void Scenario_evidence_reports_planned_coverage_per_window_only_when_opted_in()
    {
        var run = Execution(null, Alpha, First,
            [Ok(4096, 1), Ok(4096, 2), Ok(8192, 1), new ScenarioTrial(8192, 2, null, "HTTP 500 from node-a")], "Partial", DateTimeOffset.UtcNow);
        var trial = run.Trials[0];

        Assert.Equal(ScenarioPublication.Preview(run, trial, false, false), ScenarioPublication.Preview(run, trial, false, false, ScenarioEvidenceOptions.None));
        using var doc = JsonDocument.Parse(ScenarioPublication.Preview(run, trial, false, false, new ScenarioEvidenceOptions(true, true)));
        var evidence = doc.RootElement.GetProperty("evidence");
        Assert.Equal([4096, 8192], evidence.GetProperty("protocol").GetProperty("windows").EnumerateArray().Select(e => e.GetInt32()));
        var coverage = evidence.GetProperty("coverage").EnumerateArray().ToList();
        Assert.Equal(["measured", "partial"], coverage.Select(c => c.GetProperty("state").GetString()));
        Assert.Equal(1, coverage[1].GetProperty("failed").GetInt32());
        Assert.DoesNotContain("node-a", evidence.GetRawText(), StringComparison.Ordinal);

        var skipped = run with { Trials = [new ScenarioTrial(16384, 0, null, "Skipped: unsupported context or insufficient room for output.")] };
        Assert.Equal("skipped", PublicationEvidence.Coverage(skipped, 16384).State);
    }

    // ---------------------------------------------------------------- the page

    private BunitContext Page(out BenchmarkStore store)
    {
        var registry = new FakeModelRegistry().Add(Alpha).Add(Beta);
        var cluster = new FakeCluster().Running(Alpha);
        var options = Options.Create(new MirbadLLMOptions { DataPath = _dataPath, VllmImage = "default-image" });
        store = new BenchmarkStore(options);
        var jobs = new ModelJobService(registry, cluster, cluster, new FakeSuite(cluster), store, new MaintenanceModeService(options), new FakeMetricsHistory(),
            new FakeGpu(0), new StartupTimeTracker(), options, new ModelJobOptions(), NullLogger<ModelJobService>.Instance, new ContainerNetworkTargets());
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelRegistry>(registry);
        ctx.Services.AddSingleton(jobs);
        ctx.Services.AddSingleton(store);
        ctx.Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        ctx.Services.AddHttpClient();
        ctx.Services.AddSingleton<AlmanacPublisher>();
        return ctx;
    }

    [Fact]
    public void The_page_shows_an_honest_empty_state_without_any_saved_result()
    {
        using var ctx = Page(out _);
        var page = ctx.Render<JobResults>();
        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=jobs-empty]")));
        Assert.Empty(page.FindAll(".trial-chip"));
    }

    [Fact]
    public async Task The_page_drills_from_job_to_trial_with_saved_values_and_keeps_standalone_history()
    {
        using var ctx = Page(out var store);
        var job = Job("Completed", "Verified");
        var run = Execution(job.Id, Alpha, First, [Ok(4096, 1, elapsed: 3.5), Ok(4096, 2)], "Completed", DateTimeOffset.UtcNow);
        var legacy = new ScenarioExecution(Guid.NewGuid(), Second, Beta, DateTimeOffset.UtcNow.AddDays(-2), [Ok(8192, 1)], "Completed", DateTimeOffset.UtcNow.AddDays(-2));
        await store.SaveScenarioJobAsync(job);
        await store.SaveExecutionAsync(run);
        await store.SaveExecutionAsync(legacy);

        var page = ctx.Render<JobResults>();
        page.WaitForAssertion(() => Assert.NotNull(page.Find($"[data-testid=job-{job.Id:N}]")));
        Assert.NotNull(page.Find("[data-testid=job-standalone]"));
        Assert.Contains("Outcome: Completed", page.Find("[data-testid=job-outcome]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Alpha 8B", page.Find("[data-testid=model-alpha]").TextContent, StringComparison.Ordinal);

        // 350 output tokens after the first over 3.0 s: the chip shows the saved trial's own decode rate.
        var chip = page.Find($"[data-testid=trial-{run.Id:N}-4096-1]");
        Assert.Contains("4K·1 117", chip.TextContent, StringComparison.Ordinal);
        Assert.Contains("not run", page.Find($"[data-testid=trial-{run.Id:N}-8192-1]").TextContent, StringComparison.Ordinal);

        chip.Click();
        var nav = ctx.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();
        Assert.Contains("trial=4096-1", nav.Uri, StringComparison.Ordinal);
        page.WaitForAssertion(() => Assert.Contains("3.5 s", page.Find("[data-testid=trial-detail]").TextContent, StringComparison.Ordinal));
        Assert.Contains("Share this trial", page.Find("[data-testid=trial-detail]").TextContent, StringComparison.Ordinal);
        Assert.Contains("private", page.Find("[data-testid=trial-detail]").TextContent, StringComparison.Ordinal);

        page.Find("[data-testid=job-standalone]").Click();
        page.WaitForAssertion(() => Assert.Contains("Beta 4B", page.Find("[data-testid=jobs-tree]").TextContent, StringComparison.Ordinal));
    }
}
