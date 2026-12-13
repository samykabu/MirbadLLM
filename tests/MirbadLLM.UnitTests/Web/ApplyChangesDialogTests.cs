using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.UnitTests.Benchmarking.Fakes;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Ui;
using FakeModelRegistry = MirbadLLM.UnitTests.Orchestration.Fakes.FakeModelRegistry;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// MN-132 (W9 review): "Apply changes now?" refuses the restart of a model a job is measuring by the job on the model's
/// own node (D83: with several nodes the oldest job overall is another node's), and a model another record holds (409
/// <c>model_busy</c>, D101) is refused with the holder named, never an exception text. Nothing is restarted.
/// </summary>
public sealed class ApplyChangesDialogTests : IDisposable
{
    private static readonly ModelDefinition Qwen = Model("qwen", "dgx");
    private static readonly ModelDefinition Gemma = Model("gemma", "pc-office");

    private readonly string _dataPath = Path.Combine(Path.GetTempPath(), "mirbadllm-apply-dialog-" + Guid.NewGuid().ToString("N"));

    private static CancellationToken Ct => Xunit.TestContext.Current.CancellationToken;

    public void Dispose()
    {
        if (Directory.Exists(_dataPath))
        {
            Directory.Delete(_dataPath, recursive: true);
        }
    }

    private static ModelDefinition Model(string id, string node) => new()
    {
        Id = id, ServedName = id, ModelPath = id, MemoryBudgetGiB = 10, Placement = new ModelPlacement(node),
    };

    [Fact]
    public async Task Restart_WhileABenchmarkMeasuresTheModelOnItsOwnNode_IsRefused_EvenWhenAnOlderJobRunsElsewhere()
    {
        var registry = new FakeModelRegistry().Add(Qwen).Add(Gemma);
        var cluster = new FakeCluster().Running(Qwen).Running(Gemma);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var jobs = Jobs(registry, cluster, gate);
        try
        {
            await jobs.StartBenchmarkAsync(Qwen.Id, Ct);
            await jobs.StartBenchmarkAsync(Gemma.Id, Ct);
            Assert.Equal(Qwen.Id, jobs.Current?.ModelId); // the oldest job is dgx's, not the one on gemma's node

            var runtime = new FakeModelRuntime();
            using var ctx = Context(runtime);
            ctx.Services.AddSingleton(jobs);
            var cut = ctx.Render<ApplyChangesDialog>();

            await cut.InvokeAsync(() => cut.Instance.OpenAsync(Gemma, [], 10));
            cut.Find("[data-testid=apply-dialog-confirm]").Click();

            Assert.Equal("A benchmark is measuring gemma. Wait for it to finish or cancel it, then restart; the settings are saved.",
                cut.Find("[data-testid=apply-error] .c-ct").TextContent.Trim());
            Assert.Equal("models/gemma/benchmark", cut.Find("[data-testid=apply-error-open]").GetAttribute("href")); // the next step: the job's page
            Assert.Equal("true", cut.Find("[data-testid=apply-dialog]").GetAttribute("data-open"));
            Assert.Empty(runtime.StopCalls);
            Assert.Empty(runtime.StartCalls);
        }
        finally
        {
            gate.TrySetResult();
            await jobs.WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(60), CancellationToken.None);
        }
    }

    [Fact]
    public async Task Header_WhileABenchmarkMeasuresTheModel_ShowsTheJobWith503_AndTurnsRestartAndStopOffWithTheReason()
    {
        var registry = new FakeModelRegistry().Add(Qwen);
        var cluster = new FakeCluster().Running(Qwen);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var jobs = Jobs(registry, cluster, gate);
        try
        {
            await jobs.StartBenchmarkAsync(Qwen.Id, Ct);
            var runtime = new FakeModelRuntime();
            runtime.SetStatus(new ModelStatus(Qwen.Id, ModelState.Ready));
            using var ctx = Context(runtime);
            ctx.Services.AddSingleton<IModelRegistry>(registry);
            ctx.Services.AddSingleton(jobs);

            var cut = ctx.Render<ModelHeader>(p => p.Add(x => x.ModelId, Qwen.Id).Add(x => x.Current, "overview"));

            var job = cut.Find("[data-testid=model-header-job]");
            Assert.Equal("Benchmarking · API paused", job.TextContent.Trim());
            Assert.Equal("models/qwen/benchmark", job.GetAttribute("href"));
            Assert.Equal("503 until it ends", cut.Find("[data-testid=model-header-stamp]").TextContent.Trim());
            foreach (string id in new[] { "header-restart", "header-stop" })
            {
                Assert.True(cut.Find($"[data-testid={id}]").HasAttribute("disabled"));
                Assert.Equal("A benchmark is measuring it", cut.Find($"[data-testid={id}-why]").TextContent);
            }
        }
        finally
        {
            gate.TrySetResult();
            await jobs.WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(60), CancellationToken.None);
        }
    }

    /// <summary>The same job on the Models list: the row links to it, says the API is paused, and Stop is off with the reason.</summary>
    [Fact]
    public async Task ModelsRow_WhileABenchmarkMeasuresTheModel_ShowsTheJobWith503_AndTurnsStopOffWithTheReason()
    {
        var registry = new FakeModelRegistry().Add(Qwen);
        var cluster = new FakeCluster().Running(Qwen);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var jobs = Jobs(registry, cluster, gate);
        try
        {
            await jobs.StartBenchmarkAsync(Qwen.Id, Ct);
            var runtime = new FakeModelRuntime();
            runtime.SetStatus(new ModelStatus(Qwen.Id, ModelState.Ready));
            using var ctx = Context(runtime);
            ctx.Services.AddSingleton<IModelRegistry>(registry);
            ctx.Services.AddSingleton(jobs);

            var cut = ctx.Render<MirbadLLM.Web.Components.Pages.Models>();

            var job = cut.Find("[data-testid=models-job-qwen]");
            Assert.Equal("Benchmarking", job.TextContent);
            Assert.Equal("models/qwen/benchmark", job.GetAttribute("href"));
            Assert.Contains("Benchmarking · API paused", job.ParentElement!.TextContent, StringComparison.Ordinal);
            Assert.True(cut.Find("[data-testid=stop-qwen]").HasAttribute("disabled"));
            Assert.Equal("A benchmark is measuring it", cut.Find("[data-testid=stop-qwen-why]").TextContent);
        }
        finally
        {
            gate.TrySetResult();
            await jobs.WhenIdleAsync().WaitAsync(TimeSpan.FromSeconds(60), CancellationToken.None);
        }
    }

    [Fact]
    public async Task Restart_OfAModelAMoveHolds_NamesTheMove_AndRestartsNothing()
    {
        var runtime = new FakeModelRuntime();
        using var ctx = Context(runtime);
        ctx.Services.AddSingleton<IOwnershipStore>(new DashboardGroupingTests.OneRecordStore(DashboardGroupingTests.Holder(OwnershipKind.Move, Qwen.Id)));
        var cut = ctx.Render<ApplyChangesDialog>();

        await cut.InvokeAsync(() => cut.Instance.OpenAsync(Qwen, [], 10));
        cut.Find("[data-testid=apply-dialog-confirm]").Click();

        Assert.Equal(
            "Couldn't restart qwen: a move to node pc (stage downloading) is running on it. Wait for the move to finish, or cancel it " +
            "in the model's editor. The settings are saved.",
            cut.Find("[data-testid=apply-error]").TextContent.Trim());
        Assert.Empty(runtime.StopCalls);
        Assert.Empty(runtime.StartCalls);
    }

    [Fact]
    public async Task Apply_ListsEachSettingAsRunningAndSaved_SaysHowLongClientsGet503_AndDrawsOptionCByItself()
    {
        using var ctx = Context(new FakeModelRuntime());
        var tracker = new StartupTimeTracker();
        tracker.Record(Qwen.Id, TimeSpan.FromSeconds(168));
        ctx.Services.AddSingleton(tracker);
        ctx.Services.AddSingleton<IMemoryProbe>(new FakeMemoryProbe(new MemorySnapshot(128, 100)));
        var cut = ctx.Render<ApplyChangesDialog>();

        await cut.InvokeAsync(() => cut.Instance.OpenAsync(Qwen, [new SettingChange("Context", "65,536", "131,072"), new SettingChange("Max parallel requests", "4", "8")], 10));

        // Settings and Tune are not rebuilt, so the dialog writes c-ui on its own root (review D-17, changes.md 2.16).
        var dialog = cut.Find("dialog[data-testid=apply-dialog]");
        Assert.Contains("c-ui", dialog.ClassList);
        Assert.Contains("c-dlg", dialog.ClassList);
        Assert.Equal("Apply changes to qwen now?", cut.Find("[data-testid=apply-dialog] h2").TextContent);
        Assert.Equal(["Setting", "Running", "Saved"], cut.FindAll("[data-testid=apply-changes] th").Select(th => th.TextContent).ToArray());
        Assert.Equal(["Context|65,536|131,072", "Max parallel requests|4|8"],
            cut.FindAll("[data-testid=apply-changes] tbody tr").Select(tr => string.Join('|', tr.QuerySelectorAll("td").Select(td => td.TextContent))).ToArray());
        Assert.Equal("Restarting takes about 3 min (last start took 2m 48s); clients get 503 'starting' until it is Ready.",
            cut.Find("[data-testid=apply-estimate]").TextContent.Trim());
        cut.WaitForAssertion(() => Assert.StartsWith("Fits: needs 10.0 GiB", cut.Find("[data-testid=apply-fit]").TextContent.Trim(), StringComparison.Ordinal));
        Assert.Equal("Later", cut.Find("[data-testid=apply-dialog-cancel]").TextContent.Trim());
        Assert.Contains("Later keeps serving with the old settings", cut.Find("[data-testid=apply-dialog] footer").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RestartNow_ShowsWhatWasSent_AndTurnsLaterAndRestartNowOff_UntilTheNodeAnswers()
    {
        var runtime = new GatedRuntime();
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelRuntime>(runtime);
        bool? finished = null;
        var cut = ctx.Render<ApplyChangesDialog>(p => p.Add(x => x.OnFinished, (bool restarted) => finished = restarted));
        await cut.InvokeAsync(() => cut.Instance.OpenAsync(Qwen, [new SettingChange("Context", "65,536", "131,072")], 10));

        Task click = Task.CompletedTask;
        await cut.InvokeAsync(() => { click = cut.Find("[data-testid=apply-dialog-confirm]").ClickAsync(new()); });

        // D-17: the request cannot be taken back, so neither button can be pressed while it is on its way.
        cut.WaitForAssertion(() => Assert.Contains("Restart sent. Stopping qwen", cut.Find("[data-testid=apply-progress]").TextContent, StringComparison.Ordinal));
        Assert.True(cut.Find("[data-testid=apply-dialog-cancel]").HasAttribute("disabled"));
        Assert.True(cut.Find("[data-testid=apply-dialog-confirm]").HasAttribute("disabled"));
        Assert.True(cut.Find("[data-testid=apply-dialog-close]").HasAttribute("disabled"));
        Assert.Equal("true", cut.Find("[data-testid=apply-dialog]").GetAttribute("data-open"));
        Assert.Null(finished);

        runtime.Gate.SetResult();
        await click;

        cut.WaitForAssertion(() => Assert.Equal("false", cut.Find("[data-testid=apply-dialog]").GetAttribute("data-open")));
        Assert.True(finished);
    }

    [Fact]
    public async Task Restart_RefusedForMemory_IsAStateOfTheSameDialog_WithTheNumbers_AndRestartAnyway()
    {
        var runtime = new FakeModelRuntime { RefuseUnlessForce = true };
        using var ctx = Context(runtime);
        ctx.Services.AddSingleton<IMemoryProbe>(new FakeMemoryProbe(new MemorySnapshot(128, 4)));
        var cut = ctx.Render<ApplyChangesDialog>();
        await cut.InvokeAsync(() => cut.Instance.OpenAsync(Qwen, [], 10));

        await cut.Find("[data-testid=apply-dialog-confirm]").ClickAsync(new());

        Assert.Equal("true", cut.Find("[data-testid=apply-dialog]").GetAttribute("data-open"));
        string numbers = string.Join(' ', cut.Find("[data-testid=force-restart-numbers]").TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        Assert.StartsWith("Does not fit. qwen needs 10.0 GiB; 6.0 GiB is free after the 8.0 GiB reserve (14.0 GiB free in total, counting the 10.0 GiB the running model releases).",
            numbers, StringComparison.Ordinal);
        Assert.Equal("Restart anyway", cut.Find("[data-testid=apply-dialog-confirm]").TextContent.Trim());
        Assert.Equal([("qwen", false)], runtime.StartCalls);

        await cut.Find("[data-testid=apply-dialog-confirm]").ClickAsync(new());

        Assert.Equal([("qwen", false), ("qwen", true)], runtime.StartCalls);
        Assert.Equal("false", cut.Find("[data-testid=apply-dialog]").GetAttribute("data-open"));
    }

    [Fact]
    public async Task Restart_WhenTheNodeDoesNotAnswer_SaysSoInPlainWords_NeverTheExceptionText()
    {
        var runtime = new FakeModelRuntime { Failure = new HttpRequestException("Connection refused (10.0.0.7:7443)") };
        using var ctx = Context(runtime);
        var cut = ctx.Render<ApplyChangesDialog>();
        await cut.InvokeAsync(() => cut.Instance.OpenAsync(Qwen, [], 10));

        await cut.Find("[data-testid=apply-dialog-confirm]").ClickAsync(new());

        Assert.Equal("Couldn't restart qwen: its node did not answer. Check the node under Operate, then try again. The settings are saved.",
            cut.Find("[data-testid=apply-error]").TextContent.Trim());
        Assert.Equal("alert", cut.Find("[data-testid=apply-error]").GetAttribute("role"));
        Assert.False(cut.Find("[data-testid=apply-dialog-confirm]").HasAttribute("disabled")); // the user can try again
        Assert.False(cut.Find("[data-testid=apply-dialog-cancel]").HasAttribute("disabled"));
    }

    [Fact]
    public async Task PlainRestart_AsksRestartX_WithCancel_AndListsTheSettingsThatWait()
    {
        using var ctx = Context(new FakeModelRuntime());
        var cut = ctx.Render<ApplyChangesDialog>(p => p.Add(x => x.TestId, "ask-restart-dialog"));

        await cut.InvokeAsync(() => cut.Instance.OpenRestartAsync(Qwen));

        Assert.Equal("Restart qwen?", cut.Find("[data-testid=ask-restart-dialog] h2").TextContent);
        Assert.Contains("The model stops and starts again with its saved settings.", cut.Find("[data-testid=ask-restart-dialog]").TextContent, StringComparison.Ordinal);
        Assert.Equal("No saved settings are waiting.", cut.Find("[data-testid=apply-none]").TextContent);
        Assert.Equal("Cancel", cut.Find("[data-testid=ask-restart-dialog-cancel]").TextContent.Trim());
        Assert.Equal("Restart now", cut.Find("[data-testid=ask-restart-dialog-confirm]").TextContent.Trim());
        Assert.DoesNotContain("Later keeps serving", cut.Find("[data-testid=ask-restart-dialog]").TextContent, StringComparison.Ordinal);
        Assert.Contains("503", cut.Find("[data-testid=apply-estimate]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task BeforeSave_AsksOnce_ListsWhatChanges_SavesNothingUntilChosen_AndSaveOnlyRestartsNothing()
    {
        var runtime = new FakeModelRuntime();
        using var ctx = Context(runtime);
        bool? finished = null;
        int saves = 0;
        var cut = ctx.Render<ApplyChangesDialog>(p => p.Add(x => x.OnFinished, (bool restarted) => finished = restarted));

        await cut.InvokeAsync(() => cut.Instance.OpenBeforeSaveAsync(Qwen, [new SettingChange("Speculative", "MTP × 1", "MTP × 2")], 10, running: true, "MTP × 2",
            () => { saves++; return Task.FromResult<Outcome?>(null); }));

        // changes.md 4.8: one question before anything is saved, with what changes and the two ways to apply it.
        Assert.Equal("Apply MTP × 2 to qwen?", cut.Find("[data-testid=apply-dialog] h2").TextContent);
        Assert.Equal(["Setting", "Running", "After"], cut.FindAll("[data-testid=apply-changes] th").Select(th => th.TextContent).ToArray());
        Assert.Equal("Speculative|MTP × 1|MTP × 2",
            string.Join('|', cut.Find("[data-testid=apply-changes] tbody tr").QuerySelectorAll("td").Select(td => td.TextContent)));
        Assert.Equal("Save, apply at next restart", cut.Find("[data-testid=apply-dialog-save-only]").TextContent.Trim());
        Assert.Equal("Save and restart now", cut.Find("[data-testid=apply-dialog-confirm]").TextContent.Trim());
        Assert.Equal("Cancel", cut.Find("[data-testid=apply-dialog-cancel]").TextContent.Trim());
        Assert.Contains("503", cut.Find("[data-testid=apply-estimate]").TextContent, StringComparison.Ordinal);
        Assert.Equal(0, saves);

        await cut.Find("[data-testid=apply-dialog-save-only]").ClickAsync(new());

        Assert.Equal(1, saves);
        Assert.False(finished);
        Assert.Equal("false", cut.Find("[data-testid=apply-dialog]").GetAttribute("data-open"));
        Assert.Empty(runtime.StartCalls);
        Assert.Empty(runtime.StopCalls);
    }

    [Fact]
    public async Task BeforeSave_SaveAndRestartNow_SavesFirst_ThenRestartsOnce()
    {
        var runtime = new FakeModelRuntime();
        using var ctx = Context(runtime);
        bool? finished = null;
        var order = new List<string>();
        var cut = ctx.Render<ApplyChangesDialog>(p => p.Add(x => x.OnFinished, (bool restarted) => finished = restarted));
        await cut.InvokeAsync(() => cut.Instance.OpenBeforeSaveAsync(Qwen, [new SettingChange("Max num seqs", "16", "32")], 10, running: true, "Max num seqs 32",
            () => { order.Add($"save, {runtime.StartCalls.Count} starts"); return Task.FromResult<Outcome?>(null); }));

        await cut.Find("[data-testid=apply-dialog-confirm]").ClickAsync(new());

        Assert.Equal(["save, 0 starts"], order);
        Assert.Equal([("qwen", false)], runtime.StartCalls);
        Assert.True(finished);
        Assert.Equal("false", cut.Find("[data-testid=apply-dialog]").GetAttribute("data-open"));
    }

    [Fact]
    public async Task BeforeSave_ARefusedSave_StaysInTheDialog_AndRestartsNothing_ThenCancelRaisesNothing()
    {
        var runtime = new FakeModelRuntime();
        using var ctx = Context(runtime);
        bool? finished = null;
        var cut = ctx.Render<ApplyChangesDialog>(p => p.Add(x => x.OnFinished, (bool restarted) => finished = restarted));
        await cut.InvokeAsync(() => cut.Instance.OpenBeforeSaveAsync(Qwen, [], 10, running: true, "MTP × 2",
            () => Task.FromResult<Outcome?>(Outcome.Fail("Couldn't apply MTP × 2: a benchmark on qwen is in progress."))));

        await cut.Find("[data-testid=apply-dialog-confirm]").ClickAsync(new());

        Assert.Equal("true", cut.Find("[data-testid=apply-dialog]").GetAttribute("data-open"));
        Assert.Equal("Couldn't apply MTP × 2: a benchmark on qwen is in progress.", cut.Find("[data-testid=apply-error]").TextContent.Trim());
        Assert.Equal("Save and restart now", cut.Find("[data-testid=apply-dialog-confirm]").TextContent.Trim()); // still before the save
        Assert.Empty(runtime.StartCalls);

        await cut.Find("[data-testid=apply-dialog-cancel]").ClickAsync(new());

        Assert.Null(finished);
        Assert.Equal("false", cut.Find("[data-testid=apply-dialog]").GetAttribute("data-open"));
    }

    [Fact]
    public async Task BeforeSave_AModelThatIsNotRunning_IsAskedOnce_WithOneSave_AndNothingRestarts()
    {
        var runtime = new FakeModelRuntime();
        using var ctx = Context(runtime);
        bool? finished = null;
        int saves = 0;
        var cut = ctx.Render<ApplyChangesDialog>(p => p.Add(x => x.OnFinished, (bool restarted) => finished = restarted));
        await cut.InvokeAsync(() => cut.Instance.OpenBeforeSaveAsync(Qwen, [new SettingChange("Max num seqs", "16", "32")], 10, running: false, "Max num seqs 32",
            () => { saves++; return Task.FromResult<Outcome?>(null); }));

        Assert.Equal(["Setting", "Saved", "After"], cut.FindAll("[data-testid=apply-changes] th").Select(th => th.TextContent).ToArray());
        Assert.Contains("the settings apply the next time it starts", cut.Find("[data-testid=apply-stopped]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=apply-dialog-save-only]"));
        Assert.Equal("Save settings", cut.Find("[data-testid=apply-dialog-confirm]").TextContent.Trim());
        Assert.DoesNotContain("c-btn--confirm-danger", cut.Find("[data-testid=apply-dialog-confirm]").ClassName, StringComparison.Ordinal);

        await cut.Find("[data-testid=apply-dialog-confirm]").ClickAsync(new());

        Assert.Equal(1, saves);
        Assert.False(finished);
        Assert.Empty(runtime.StartCalls);
        Assert.Equal("false", cut.Find("[data-testid=apply-dialog]").GetAttribute("data-open"));
    }

    /// <summary>A job service whose benchmark waits on <paramref name="gate"/>, so a job stays running during the test.</summary>
    private ModelJobService Jobs(FakeModelRegistry registry, FakeCluster cluster, TaskCompletionSource gate)
    {
        var options = Options.Create(new MirbadLLMOptions { DataPath = _dataPath, VllmImage = "default-image" });
        return new ModelJobService(registry, cluster, cluster, new FakeSuite(cluster) { Gate = gate }, new BenchmarkStore(options), new MaintenanceModeService(),
            new FakeMetricsHistory(), new FakeGpu(0), new StartupTimeTracker(), options,
            new ModelJobOptions
            {
                PollInterval = TimeSpan.FromMilliseconds(1),
                DrainTimeout = TimeSpan.FromMilliseconds(10),
                GpuIdleSampleDuration = TimeSpan.FromMilliseconds(1),
                GpuIdleSampleInterval = TimeSpan.FromMilliseconds(1),
            },
            NullLogger<ModelJobService>.Instance, new ContainerNetworkTargets(), bootstrapNodeId: "dgx", nodeScopedMaintenance: true);
    }

    private static BunitContext Context(FakeModelRuntime runtime)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelRuntime>(runtime);
        ctx.Services.AddSingleton(Options.Create(new MirbadLLMOptions()));
        return ctx;
    }

    /// <summary>A runtime whose restart waits until the test lets it through.</summary>
    private sealed class GatedRuntime : IModelRuntime
    {
        public TaskCompletionSource Gate { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<IReadOnlyList<ModelStatus>> ListStatusAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ModelStatus>>([]);

        public Task<ModelStatus> GetStatusAsync(string id, CancellationToken ct = default) => Task.FromResult(new ModelStatus(id, ModelState.Ready));

        public Task<ModelStatus> StartAsync(string id, bool force = false, CancellationToken ct = default) => Task.FromResult(new ModelStatus(id, ModelState.Starting));

        public Task StopAsync(string id, CancellationToken ct = default) => Gate.Task;

        public async IAsyncEnumerable<string> StreamLogsAsync(string id, int tail = 200, bool follow = true,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
        {
            await Task.CompletedTask;
            yield break;
        }
    }
}
