using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using TestContext = Xunit.TestContext;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.UnitTests.Benchmarking.Fakes;
using MirbadLLM.UnitTests.Web;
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
        Assert.Equal(1, group.UnchangedModels);
    }

    [Fact]
    public void A_partial_recovery_never_reads_restored_for_deployments_it_did_not_verify()
    {
        // Another deployment on node-a needs recovery; alpha was touched but is not listed as unverified.
        var partial = Job("Completed", "Recovery required", roster: new ScenarioRoster([Alpha], [Alpha], ["alpha"], ["gamma"]));
        var group = Assert.Single(Build([partial], [], running: false));

        var alpha = group.Models[0];
        Assert.Equal(RestorationState.Settled, alpha.Restoration); // not verified: never shown as restored
        Assert.Contains("not verified", alpha.RestorationNote, StringComparison.Ordinal);
        Assert.Equal(0, group.RestoredModels);
        Assert.Equal(1, group.UnchangedModels); // beta was never reached: unchanged, not restored
        Assert.Equal(2, group.SettledModels);
        Assert.Equal(JobOutcomeState.Attention, group.State);

        // Untouched and not unverified: nothing to restore, counted as unchanged.
        var untouched = Job("Completed", "Recovery required", roster: new ScenarioRoster([Alpha], [Alpha], [], ["gamma"]));
        var other = Assert.Single(Build([untouched], [], running: false));
        Assert.Equal(RestorationState.NotNeeded, other.Models[0].Restoration);
        Assert.Equal(0, other.RestoredModels);
        Assert.Equal(2, other.UnchangedModels);

        // Only a verified restoration counts as restored.
        var verified = Assert.Single(Build([Job("Completed", "Verified")], [], running: false));
        Assert.Equal(1, verified.RestoredModels);
        Assert.Equal(1, verified.UnchangedModels);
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
        Assert.All(queued.Windows, w => Assert.Equal(3, w.Planned));

        // The same plan without the suite protocol keeps its custom windows (8192, one trial): the fallback is not the catalog.
        var custom = preset with { Plan = preset.Plan with { PresetProtocol = false } };
        var fallback = BenchmarkJobResults.Build([custom], [], [policy], [], _ => true, _ => false)[0].Models.Single().Scenarios.Single();
        Assert.Equal([(8192, 1)], fallback.Cells.Select(c => (c.Window, c.Repetition)));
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
    public async Task A_withdrawal_or_stale_check_never_marks_a_newer_publication_withdrawn()
    {
        var store = new BenchmarkStore(Options.Create(new MirbadLLMOptions { DataPath = _dataPath }));
        var ct = TestContext.Current.CancellationToken;
        string source = $"scenario/{Guid.NewGuid()}/4096/1/False/False";
        var older = Guid.NewGuid();
        var newer = Guid.NewGuid();
        var t0 = DateTimeOffset.UtcNow.AddMinutes(-10);

        // The older publication is withdrawn on the portal while a newer revision was recorded locally meanwhile.
        await store.RecordPublicationAsync(source, older, t0, ct);
        await store.RecordPublicationAsync(source, newer, t0.AddMinutes(1), ct);
        Assert.False(await store.RecordWithdrawalAsync(source, older, t0.AddMinutes(2), ct));
        var kept = await store.PublicationAsync(source, ct);
        Assert.True(kept!.Active);
        Assert.Equal(newer, kept.PublicationId);

        // A status check that started before the newer record cannot prove it gone: the local record is kept.
        Assert.Equal(PublicationReconcile.Superseded, await store.ReconcilePublicationAsync(source, null, t0.AddSeconds(30), t0.AddMinutes(3), ct));
        Assert.True((await store.PublicationAsync(source, ct))!.Active);

        // A check that started after the last local change applies, and the matching withdrawal marks it.
        Assert.Equal(PublicationReconcile.Applied, await store.ReconcilePublicationAsync(source, newer, t0.AddMinutes(4), t0.AddMinutes(4), ct));
        Assert.True(await store.RecordWithdrawalAsync(source, newer, t0.AddMinutes(5), ct));
        Assert.False((await store.PublicationAsync(source, ct))!.Active);

        // Overlapping writers on one source serialize: the final record is one of them, intact and readable.
        var ids = Enumerable.Range(0, 16).Select(_ => Guid.NewGuid()).ToList();
        await Task.WhenAll(ids.Select((id, i) => i % 2 == 0
            ? store.RecordPublicationAsync(source, id, t0.AddMinutes(10 + i), ct)
            : store.RecordWithdrawalAsync(source, ids[i - 1], t0.AddMinutes(10 + i), ct)));
        var last = Assert.Single(await store.PublicationsAsync(ct), p => p.Source == source);
        Assert.Contains(last.PublicationId, ids);
    }

    [Fact]
    public void A_job_saved_running_without_a_live_runner_reads_interrupted_not_running()
    {
        var job = Job("Running", "Pending");
        var run = Execution(job.Id, Alpha, First, [Ok(4096, 1)]); // never finished

        var group = Assert.Single(Build([job], [run], running: false));

        Assert.True(group.Stale);
        Assert.Equal(JobOutcomeState.Attention, group.State);
        Assert.Equal("Interrupted", group.Models[0].Scenarios[0].Outcome);
        Assert.DoesNotContain(group.Models.SelectMany(m => m.Scenarios).SelectMany(s => s.Cells),
            c => c.State is TrialCellState.Running or TrialCellState.Queued);
        Assert.Equal(RestorationState.Failed, group.Models[0].Restoration); // restoration was pending: unverified, not "in progress"
        Assert.Contains("interrupted", group.Models[0].RestorationNote, StringComparison.Ordinal);
        Assert.Equal(RestorationState.NotNeeded, group.Models[1].Restoration); // node-b was never reached
        Assert.Equal(0, group.RestoredModels);

        // Queued and never started: interrupted too, nothing touched.
        var queued = Assert.Single(Build([Job("Queued", "No changes", node: null)], [], running: false));
        Assert.True(queued.Stale);
        Assert.All(queued.Models, m => Assert.Equal(RestorationState.NotNeeded, m.Restoration));
        Assert.All(queued.Models.SelectMany(m => m.Scenarios).SelectMany(s => s.Cells), c => Assert.Equal(TrialCellState.NotRun, c.State));

        // A live runner makes the same record running again.
        Assert.False(Assert.Single(Build([job], [run], running: true)).Stale);
    }

    [Fact]
    public void An_unload_request_alone_is_not_reported_as_a_successful_unload()
    {
        var sweep = new ScenarioExecution(Guid.NewGuid(), First, Alpha, DateTimeOffset.UtcNow, [Ok(4096, 1)], "Completed", DateTimeOffset.UtcNow,
            UnloadAfterJob: true);
        var model = Assert.Single(Build([], [sweep], running: false)).Models.Single();
        Assert.Equal(RestorationState.Clear, model.Restoration);
        Assert.DoesNotContain("was unloaded", model.RestorationNote, StringComparison.Ordinal);
        Assert.Contains("not recorded", model.RestorationNote, StringComparison.Ordinal);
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

    [Fact]
    public async Task Evidence_board_compares_only_the_selected_revision_and_context_from_the_saved_job()
    {
        using var ctx = Page(out var store);
        var job = Job("Completed", "Verified");
        await store.SaveScenarioJobAsync(job);
        const string answer = "<strong>Saved answer from Alpha</strong>";
        var trial = Ok(4096, 1, elapsed: 2, first: 1, output: 414);
        var run = Execution(job.Id, Alpha, First, [
            trial with { Sample = trial.Sample! with { Output = answer, Noisy = true } },
            new ScenarioTrial(4096, 2, new ScenarioSample(3, null, 900, null, "Unmetered answer"), null),
            Ok(8192, 1, elapsed: 2, first: 1, output: 218)], "Completed");
        await store.SaveExecutionAsync(run);
        var secondRun = Execution(job.Id, Alpha, Second, [
            Ok(4096, 1, elapsed: 2, first: 1, output: 860),
            Ok(8192, 1, elapsed: 2, first: 1, output: 773)], "Completed");
        await store.SaveExecutionAsync(secondRun);
        await store.SaveExecutionAsync(Execution(null, Beta, First, [
            Ok(4096, 1, elapsed: 2, first: 1, output: 994)], "Completed"));
        var nav = ctx.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();
        nav.NavigateTo($"jobs?job={job.Id:N}&scenario={secondRun.Id:N}&trial=8192-1#compare");

        var page = ctx.Render<JobResults>();
        const string revision = "select[aria-label='Scenario revision']";
        const string window = "select[aria-label='Context window']";
        const string row = "[data-testid=evidence-row]";
        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll(row)));
        static string Decode(AngleSharp.Dom.IElement r) => r.QuerySelectorAll("td")[4].FirstChild!.TextContent.Trim();
        Assert.Contains(page.FindAll(row), r => Decode(r) == "772");
        page.ChangeAt(revision, First.Revision.ToString());
        page.ChangeAt(window, "4096");
        // Compare lists only results that exist: Beta has no trial in this job, so it is named in the callout instead (EB-06).
        var alpha = Assert.Single(page.FindAll(row));
        Assert.Contains(Alpha.ServedName, alpha.TextContent, StringComparison.Ordinal);
        Assert.Equal("413", Decode(alpha));
        Assert.Contains("2 of 2 trials", alpha.TextContent, StringComparison.Ordinal);
        Assert.Contains("n=1", alpha.QuerySelectorAll("td")[4].TextContent, StringComparison.Ordinal);
        Assert.Contains("n=2", alpha.QuerySelectorAll("td")[5].TextContent, StringComparison.Ordinal);
        Assert.Contains("this job", alpha.QuerySelectorAll("td")[2].TextContent, StringComparison.Ordinal);
        Assert.Contains("Observed", alpha.TextContent, StringComparison.OrdinalIgnoreCase);
        Assert.Contains($"scenario={run.Id:N}&trial=4096-1", alpha.QuerySelector("a")!.GetAttribute("href"), StringComparison.Ordinal);
        Assert.Contains("Beta 4B", page.Find("[data-testid=compare-missing]").TextContent, StringComparison.Ordinal);
        // The comparison is in the address, shown with Copy link (EB-13).
        Assert.Contains($"revision={First.Revision:N}", page.Find("[data-testid=compare-link]").TextContent, StringComparison.Ordinal);
        Assert.EndsWith(page.Find("[data-testid=compare-link]").TextContent, page.Find("[data-testid=compare-copy]").GetAttribute("data-copy"), StringComparison.Ordinal);

        // Outputs is its own tab; a saved answer is text, never markup.
        await page.Find("#tab-outputs").ClickAsync(new MouseEventArgs());
        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll("[data-testid=output-column] pre")));
        var output = page.FindAll("[data-testid=output-column] pre").Single(p => p.TextContent.Contains("Saved answer", StringComparison.Ordinal));
        Assert.Equal(answer, output.TextContent);
        Assert.Empty(output.Children);

        await page.Find("#tab-compare").ClickAsync(new MouseEventArgs());
        page.ChangeAt(window, "8192");
        Assert.Contains(page.FindAll(row), r => Decode(r) == "217");
        Assert.Contains("window=8192", nav.Uri, StringComparison.Ordinal);
        Assert.DoesNotContain("trial=", nav.Uri, StringComparison.Ordinal);
        page.ChangeAt(revision, Second.Revision.ToString());
        page.ChangeAt(window, "4096");
        Assert.Contains(page.FindAll(row), r => Decode(r) == "859");
    }

    [Fact]
    public async Task Suite_comparison_shows_answers_and_trial_rates_from_two_jobs()
    {
        using var ctx = Page(out var store);
        var first = Job("Completed", "Verified") with { Plan = new([First.Revision], [Alpha.Id], [4096], 1, false, SuiteId: Guid.NewGuid()) };
        var second = first with { Id = Guid.NewGuid(), Plan = first.Plan with { ModelIds = [Beta.Id], IncludeBaseline = true },
            Baselines = [new(Beta.Id, 4096, Results.Make(42, 230), null)] };
        await store.SaveScenarioJobAsync(first);
        await store.SaveScenarioJobAsync(second);
        async Task Save(ScenarioJob job, ModelDefinition model, string answer, int tokens)
        {
            var sample = new ScenarioSample(10, 1, 50, tokens, answer) { LastTokenSeconds = 3 };
            await store.SaveExecutionAsync(Execution(job.Id, model, First, [new ScenarioTrial(4096, 1, sample, null)], "Completed"));
        }
        await Save(first, Alpha, "First answer", 101);
        await Save(second, Beta, "Second answer", 81);
        var nav = ctx.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();
        nav.NavigateTo($"jobs?job={second.Id:N}#compare");
        var page = ctx.Render<JobResults>();
        page.WaitForAssertion(() => Assert.NotNull(page.Find("select[aria-label='Comparison job']")));
        page.ChangeAt("select[aria-label='Comparison job']", first.Id.ToString("N"));
        // The compared job joins the address (EB-13) and every row names its job; the other job's row opens that job (EB-12).
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("[data-testid=evidence-row]").Count));
        Assert.Contains($"compare={first.Id:N}", nav.Uri, StringComparison.Ordinal);
        Assert.Contains($"compare={first.Id:N}", page.Find("[data-testid=compare-link]").TextContent, StringComparison.Ordinal);
        var other = page.FindAll("[data-testid=evidence-row]").Single(r => r.TextContent.Contains(Alpha.ServedName, StringComparison.Ordinal));
        Assert.Contains($"jobs?job={first.Id:N}", other.QuerySelectorAll("td")[2].QuerySelector("a")!.GetAttribute("href"), StringComparison.Ordinal);
        Assert.StartsWith("Inspect in ", other.QuerySelector("td.c-act a")!.TextContent.Trim(), StringComparison.Ordinal);

        await page.Find("#tab-outputs").ClickAsync(new MouseEventArgs());
        var outputs = page.FindAll("[data-testid=output-column]");
        Assert.Equal(2, outputs.Count);
        var alpha = Assert.Single(outputs, e => e.TextContent.Contains("First answer", StringComparison.Ordinal));
        Assert.Contains("50 tok/s decode", alpha.TextContent, StringComparison.Ordinal);
        Assert.Contains($"jobs?job={first.Id:N}", alpha.QuerySelector("a")!.GetAttribute("href"), StringComparison.Ordinal);
        var beta = Assert.Single(outputs, e => e.TextContent.Contains("Second answer", StringComparison.Ordinal));
        Assert.Contains("40 tok/s decode", beta.TextContent, StringComparison.Ordinal);
        await page.Find("#tab-baseline").ClickAsync(new MouseEventArgs());
        Assert.Contains("42", page.Find("[data-testid=baseline]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Runner_saves_suite_before_selecting_models_and_reopens_it()
    {
        using var ctx = Page(out var store);
        var ct = TestContext.Current.CancellationToken;
        var rev = await store.SaveRevisionAsync(null, "Policy", "Test deadline", "Find the deadline.", ct);
        var page = ctx.Render<BenchmarkJobs>();
        var checkbox = $"input[data-revision='{rev.Revision}']";
        page.WaitForAssertion(() => Assert.NotNull(page.Find(checkbox)));
        page.ChangeAt(checkbox, true);
        page.ChangeAt("[data-testid=runner-protocol]", false);
        await page.InvokeAsync(() => page.Find("[data-testid=runner-windows]").Input("524288"));
        await page.InvokeAsync(() => page.Find("[data-testid=runner-repetitions]").Input("2"));
        await page.InvokeAsync(() => page.Find("input[maxlength='90']").Input("Refunds"));
        page.ClickAt("button[data-testid=runner-save-suite]");
        var saved = Assert.Single(await store.ScenarioSuitesAsync(ct));
        Assert.Equal([524288], saved.Windows);
        Assert.Equal(2, saved.Repetitions);
        Assert.False(saved.PresetProtocol);
        var reopened = ctx.Render<BenchmarkJobs>();
        reopened.WaitForAssertion(() => Assert.NotNull(reopened.Find($"option[value='{saved.Id}']")));
        reopened.ChangeAt("select#jr-suite", saved.Id.ToString());
        reopened.ChangeAt("select#jr-run", "both");
        Assert.Contains("512K context · 2 repetitions", reopened.Find("[data-testid=runner-suite-line]").TextContent, StringComparison.Ordinal);
        // The suite's values are used: the settings are shown locked, with the reason and the way to change them.
        Assert.True(reopened.Find("input#jr-win").HasAttribute("disabled"));
        Assert.Equal("512K", reopened.Find("input#jr-win").GetAttribute("value"));
        Assert.Equal("why-jr-lock", reopened.Find("input#jr-win").GetAttribute("aria-describedby"));
        Assert.Contains("Locked: these come from Refunds. Choose scenarios by hand to change them.", reopened.Find("#why-jr-lock").TextContent, StringComparison.Ordinal);
        Assert.Contains("Policy", reopened.Find("[aria-label='Pinned scenarios']").TextContent, StringComparison.Ordinal);
        Assert.Empty(reopened.FindAll("input[maxlength='90']"));
        Assert.NotNull(reopened.Find("input[data-target='alpha']"));
    }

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
        Assert.Contains("No job has run yet", page.Find("[data-testid=jobs-empty]").TextContent, StringComparison.Ordinal);
        Assert.Equal("benchmark-jobs", page.Find("[data-testid=jobs-empty] a").GetAttribute("href"));
        Assert.Empty(page.FindAll("[data-testid=evidence-row]"));
        Assert.Empty(page.FindAll(".c-ocard"));
    }

    [Fact]
    public async Task The_page_says_which_deployment_did_not_complete_and_why()
    {
        using var ctx = Page(out var store);
        var job = Job("Partial", "Verified") with
        {
            Note = "1 of 2 deployments did not complete: Beta 8B.",
            Outcomes =
            [
                new("alpha", "Alpha 8B", "Completed"),
                new("beta", "Beta 8B", "Failed", "No room for Beta 8B: needs 94 GiB, 20 GiB free.", "Nothing was loaded for Beta 8B."),
            ],
        };
        await store.SaveScenarioJobAsync(job);

        var page = ctx.Render<JobResults>();
        // A job that did not complete opens on What failed (changes.md 4.25).
        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=job-panel-failed]")));
        Assert.Equal("true", page.Find("#tab-failed").GetAttribute("aria-selected"));
        var beta = page.Find("[data-testid=failed-beta]");
        Assert.Contains("needs 94 GiB, 20 GiB free.", beta.TextContent, StringComparison.Ordinal);
        Assert.Contains("Nothing was loaded for Beta 8B.", beta.TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("No room", page.Find("[data-testid=failed-alpha]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Job note: 1 of 2 deployments did not complete: Beta 8B.", page.Find("[data-testid=failed-table]").TextContent, StringComparison.Ordinal);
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
        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=job-outcome]")));
        Assert.Contains("Completed", page.Find("[data-testid=job-outcome]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Restoration: Restored", page.Find("[data-testid=job-restoration]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Alpha 8B", page.Find("[data-testid=model-alpha]").TextContent, StringComparison.Ordinal);

        // 350 output tokens after the first over 3.0 s: the cell shows the saved trial's own decode rate, with its state written.
        var cell = page.Find($"[data-testid=trial-{run.Id:N}-4096-1]");
        Assert.Contains("Done", cell.TextContent, StringComparison.Ordinal);
        Assert.Contains("117 tok/s", cell.TextContent, StringComparison.Ordinal);
        Assert.Contains("Not reached", page.Find($"[data-testid=trial-{run.Id:N}-8192-1]").TextContent, StringComparison.Ordinal);

        // Click the element as rendered now (not a possibly stale reference) and wait for the navigation it triggers.
        await page.Find($"[data-testid=trial-{run.Id:N}-4096-1]").ClickAsync(new MouseEventArgs());
        var nav = ctx.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();
        page.WaitForAssertion(() => Assert.Contains("trial=4096-1", nav.Uri, StringComparison.Ordinal));
        page.WaitForAssertion(() => Assert.Contains("3.5 s", page.Find("[data-testid=trial-detail]").TextContent, StringComparison.Ordinal));
        // The selected cell is a pressed button and its trial opens under the grid (EB-16).
        Assert.Equal("true", page.Find($"[data-testid=trial-{run.Id:N}-4096-1]").GetAttribute("aria-pressed"));
        Assert.Equal("false", page.Find($"[data-testid=trial-{run.Id:N}-4096-2]").GetAttribute("aria-pressed"));
        Assert.Contains("Share this trial", page.Find("[data-testid=trial-detail]").TextContent, StringComparison.Ordinal);
        // No active ledger row is reported as exactly that, never as proof the trial stayed private.
        Assert.Contains("No publication recorded here", page.Find("[data-testid=trial-publication]").TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("private", page.Find("[data-testid=trial-publication]").TextContent, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("0 of 2", page.Find($"[data-testid=publication-{run.Id:N}]").TextContent.Trim());

        // Every sharing option starts unticked.
        await page.Find("[data-testid=share-open]").ClickAsync(new MouseEventArgs());
        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll("[data-testid=share-options] input[type=checkbox]")));
        Assert.All(page.FindAll("[data-testid=share-options] input[type=checkbox]"), box => Assert.False(box.HasAttribute("checked")));

        // All jobs keeps the standalone records, with their explanation.
        await page.Find("#tab-all").ClickAsync(new MouseEventArgs());
        Assert.NotNull(page.Find($"[data-testid=job-{job.Id:N}]"));
        Assert.NotNull(page.Find("[data-testid=job-standalone]")); // the standalone records are a row of All jobs too
        Assert.Contains("no plan and no serving restoration", page.Find("[data-testid=jobs-groups]").TextContent, StringComparison.Ordinal);
        Assert.Equal("jobs?job=standalone", page.Find("[data-testid=jobs-standalone-link]").GetAttribute("href"));
        nav.NavigateTo("jobs?job=standalone");
        page.WaitForAssertion(() => Assert.Contains("Beta 4B", page.Find("[data-testid=jobs-tree]").TextContent, StringComparison.Ordinal));
    }
}
