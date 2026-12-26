using Bunit;
using MirbadLLM.Router;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Hosting;
using MirbadLLM.Core;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;
using MirbadLLM.Web;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The Models list (option C's screen "serve") is where models are operated: the fleet's state counts, one table
/// grouped by what a model needs (Needs attention, Running, Stopped), one Start, Stop, Restart or Fix per row through
/// the shared dialogs of <see cref="ModelLifecycle"/>, state in place (elapsed time while Starting, the cause on
/// Failed), live tok/s, a reason beside every control that is off, and "Unknown" when the state was not read.
/// </summary>
public sealed class ModelsPageTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);

    private static ModelDefinition MakeModel(string id, double budget = 36) => new()
    {
        Id = id,
        ServedName = id,
        ModelPath = "checkpoint",
        MemoryBudgetGiB = budget,
    };

    private static BunitContext Context(FakeModelRuntime runtime, MemorySnapshot? memory = null, IMetricsHistory? history = null, params ModelDefinition[] models)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelRegistry>(new FakeModelRegistry(models));
        ctx.Services.AddSingleton<IModelRuntime>(runtime);
        ctx.Services.AddSingleton<IMemoryProbe>(new FakeMemoryProbe(memory ?? new MemorySnapshot(128, 90)));
        ctx.Services.AddSingleton<IModelMetricsReader>(new FakeModelMetricsReader());
        ctx.Services.AddSingleton(Options.Create(new MirbadLLMOptions { MemoryReserveGiB = 8 }));
        if (history is not null)
        {
            ctx.Services.AddSingleton(history);
        }

        return ctx;
    }

    private static string Text(IRenderedComponent<Models> cut, string testId) =>
        string.Join(' ', cut.Find($"[data-testid={testId}]").TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>The reason printed beside a control that is off, through its aria-describedby.</summary>
    private static string WhyOff(IRenderedComponent<Models> cut, string testId)
    {
        var control = cut.Find($"[data-testid={testId}]");
        Assert.True(control.HasAttribute("disabled"));
        return cut.Find($"#{control.GetAttribute("aria-describedby")}").TextContent.Trim();
    }

    private static string[] GroupHeaders(IRenderedComponent<Models> cut) =>
        cut.FindAll("[data-testid=models-table] tr.c-group").Select(g => g.TextContent.Trim()).ToArray();

    private static ModelKpis Kpis(ModelMetrics load) =>
        new(load, 0, null, null, null, null, null, null, 0, new Dictionary<string, double>(), 0);

    [Fact]
    public async Task SpeechRows_UsePrivateWorkerAndKeepBusyWeightsOutOfEviction()
    {
        var runtime = new FakeModelRuntime();
        using var ctx = Context(runtime, models: [MakeModel("chat")]);
        var epoch = Guid.NewGuid();
        bool loaded = false, online = true;
        var posts = new List<string>();
        using var handler = new Router.Fakes.FakeUpstreamHandler
        {
            Handler = (request, _) =>
            {
                var path = request.RequestUri!.AbsolutePath;
                if (path == "/scheduler/state")
                {
                    if (!online) throw new HttpRequestException();
                    var live = new List<object> { new { key = "harf-sa", epoch, gib = 1.9, age = 1, busy = true } };
                    if (loaded) live.Add(new { key = "harf-sy", epoch, gib = 1.85, age = 7, busy = false });
                    return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
                        { Content = System.Net.Http.Json.JsonContent.Create(live) });
                }
                Assert.Equal(HttpMethod.Post, request.Method);
                posts.Add(path);
                if (path == "/scheduler/load/harf-sy") loaded = true;
                else if (path == $"/scheduler/unload/harf-sy/{epoch:D}") loaded = false;
                else return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.Conflict));
                return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.NoContent));
            },
        };
        ctx.Services.AddHttpClient("speech").ConfigurePrimaryHttpMessageHandler(() => handler);
        ctx.Services.Configure<RouterOptions>(o => { o.SpeechEndpoint = new Uri("http://worker/"); o.SpeechNodeId = "dgx"; });
        ctx.Services.AddSingleton(TimeProvider.System);
        ctx.Services.AddSingleton<SpeechMemory>();
        await using var liveData = new LiveDataService(ctx.Services);
        ctx.Services.AddSingleton(liveData);
        var cut = ctx.Render<Models>();
        string sy = "[data-testid='start-speech-harf-sy']";
        cut.WaitForElement(sy, Wait);
        Assert.Contains("4 models", Text(cut, "models-count"), StringComparison.Ordinal);
        Assert.Contains("In use", Text(cut, "models-row-speech-harf-sa"), StringComparison.Ordinal);
        Assert.Contains("audio request", WhyOff(cut, "stop-speech-harf-sa"), StringComparison.Ordinal);
        var worker = ctx.Services.GetRequiredService<SpeechMemory>();
        var ct = Xunit.TestContext.Current.CancellationToken;
        Assert.Empty(await worker.ListAsync(ct));
        var asr = (await worker.InventoryAsync(ct)).Single(c => c.Voice is null);
        using (RoleGate.Enter(UserRole.Viewer))
            await Assert.ThrowsAsync<RoleRequiredException>(() => worker.ChangeAsync(asr, true, "test", ct));
        Assert.Empty(posts);
        await cut.InvokeAsync(() => cut.Find("#models-find-input").InputAsync(new ChangeEventArgs { Value = "harf-arabic" }));
        Assert.Equal(2, cut.FindAll("[data-testid^=models-row-]").Count);
        cut.ClickAt(sy);
        cut.ClickAt("[data-testid=speech-dialog-cancel]");
        Assert.Empty(posts);
        cut.ClickAt("[data-testid=policy-speech-harf-sy]");
        Assert.Contains("5 min", Text(cut, "speech-policy"), StringComparison.Ordinal);
        await cut.InvokeAsync(() => cut.Find("#speech-minutes").InputAsync(new ChangeEventArgs { Value = "-1" }));
        cut.ClickAt("[data-testid=speech-policy-save]");
        Assert.Contains("whole minutes", Text(cut, "speech-policy"), StringComparison.Ordinal);
        cut.ChangeAt("[data-testid=speech-keep]", true);
        Assert.True(cut.Find("#speech-minutes").HasAttribute("disabled"));
        cut.ClickAt("[data-testid=speech-policy-cancel]");
        Assert.Empty(posts);
        cut.ClickAt(sy);
        cut.ClickAt("[data-testid=speech-confirm]");
        cut.WaitForElement("[data-testid=stop-speech-harf-sy]", Wait);
        Assert.Contains("GiB loaded", Text(cut, "models-row-speech-harf-sy"), StringComparison.Ordinal);
        Assert.Equal(1.85, Assert.Single(await worker.ListAsync(ct)).Model.MemoryBudgetGiB);
        var snapshot = liveData.Current!;
        Assert.Equal(4, FleetStatus.CountModels(snapshot).Total);
        Assert.Equal(2, FleetStatus.CountModelsOn(snapshot, "dgx").Ready);
        Assert.Single(snapshot.Models!);
        cut.ClickAt("[data-testid=stop-speech-harf-sy]");
        cut.ClickAt("[data-testid=speech-confirm]");
        cut.WaitForElement(sy, Wait);
        Assert.Equal(["/scheduler/load/harf-sy", $"/scheduler/unload/harf-sy/{epoch:D}"], posts);
        Assert.Empty(runtime.StartCalls);
        Assert.Empty(runtime.StopCalls);
        online = false;
        Assert.All(await worker.InventoryAsync(ct), entry => Assert.False(entry.Online));
        Assert.Empty(await worker.ListAsync(ct));
    }

    [Fact]
    public void SeveralStarts_ShowQueued_AllowCancel_AndStartInNodeOrder()
    {
        var runtime = new FakeModelRuntime();
        using var ctx = Context(runtime, models: [MakeModel("a"), MakeModel("b"), MakeModel("c")]);
        using var host = new HostBuilder().Build();
        ctx.Services.AddSingleton(sp => new ModelStartService(sp.GetRequiredService<IModelRegistry>(), runtime,
            host.Services.GetRequiredService<IHostApplicationLifetime>()));
        var cut = ctx.Render<Models>();
        cut.FindComponent<ModelLifecycle>().Instance.AnswerWait = TimeSpan.FromMilliseconds(50);

        cut.ClickAt("[data-testid=start-a]");
        cut.ClickAt("[data-testid=ask-start-dialog-confirm]");
        cut.WaitForAssertion(() => Assert.Equal("starting", cut.Find("[data-testid=models-row-a]").GetAttribute("data-state")), Wait);

        // While a loads, the dialog of the next start says that it will be queued; the queued row says behind whom.
        cut.ClickAt("[data-testid=start-b]");
        Assert.Equal("Queue start", cut.Find("[data-testid=ask-start-dialog-confirm]").TextContent.Trim());
        cut.ClickAt("[data-testid=ask-start-dialog-confirm]");
        cut.ClickAt("[data-testid=start-c]");
        cut.ClickAt("[data-testid=ask-start-dialog-confirm]");

        cut.WaitForAssertion(() =>
        {
            Assert.Equal("Queued", cut.Find("[data-testid=start-b]").TextContent.Trim());
            Assert.Equal("Starts when a is Ready", WhyOff(cut, "start-b"));
            Assert.Equal("start queued behind a", Text(cut, "models-queued-b"));
            Assert.NotNull(cut.Find("[data-testid=cancel-start-c]"));
            Assert.StartsWith("Starts queued: b, c", Text(cut, "models-queued"), StringComparison.Ordinal);
            Assert.Equal("Delete: cancel its start first", Text(cut, "models-delete-b-off"));
        }, Wait);

        cut.ClickAt("[data-testid=cancel-start-c]");
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=cancel-start-c]")), Wait);
        Assert.Equal(["a"], runtime.StartCalls.Select(s => s.Id));

        runtime.SetStatus(new("a", ModelState.Ready));
        cut.WaitForAssertion(() => Assert.Equal(["a", "b"], runtime.StartCalls.Select(s => s.Id)), Wait);
        Assert.Empty(cut.FindAll("[data-testid=models-error]"));
    }

    [Fact]
    public void TheFailedShare_HasItsOwnColumn_ForEveryModelWithRequests_AndSaysOnHoverWhatItCounts()
    {
        var stats = new MirbadLLM.Router.RouterStats();
        for (int i = 0; i < 14; i++)
        {
            stats.RequestStarted("busy");
            stats.RequestCompleted("busy", failed: i < 2);
        }

        stats.RequestStarted("fine");
        stats.RequestCompleted("fine", failed: false);
        using var ctx = Context(new FakeModelRuntime(), models: [MakeModel("busy"), MakeModel("fine"), MakeModel("quiet")]);
        ctx.Services.AddSingleton<IRouterStats>(stats);

        var cut = ctx.Render<Models>();

        var failed = cut.Find("[data-testid=models-errors-busy]");
        Assert.Equal("14.3 %", failed.TextContent);
        Assert.Contains("c-warn-t", failed.ClassName, StringComparison.Ordinal); // over 5 %
        string tip = failed.GetAttribute("title")!;
        Assert.StartsWith("2 of 14 requests failed since the controller last started.", tip, StringComparison.Ordinal);
        Assert.Contains("the client disconnects before the answer ends", tip, StringComparison.Ordinal);
        Assert.Equal("14", Text(cut, "models-requests-busy"));

        // The share is there for a model with no failure too, so "no failures" can be told from "no figure" (MO-28).
        var fine = cut.Find("[data-testid=models-errors-fine]");
        Assert.Equal("0.0 %", fine.TextContent);
        Assert.DoesNotContain("c-warn-t", fine.ClassName, StringComparison.Ordinal);
        Assert.Equal("—", Text(cut, "models-errors-quiet"));
        Assert.Equal("—", Text(cut, "models-requests-quiet"));
    }

    [Fact]
    public void OnDemandSettings_ShowUnderTheState_InShortWords()
    {
        using var ctx = Context(new FakeModelRuntime(), models:
        [
            MakeModel("swap") with { StartOnRequest = true, IdleStopMinutes = 15, StopToMakeRoom = true },
            MakeModel("plain"),
        ]);
        var cut = ctx.Render<Models>();

        Assert.Equal("on request · idle stop 15 min · may be stopped to make room", cut.Find("[data-testid=on-demand-swap]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=on-demand-plain]"));
    }

    [Fact]
    public void TheGlobalStartOnRequestSwitch_ShowsOnEveryRow()
    {
        using var ctx = Context(new FakeModelRuntime(), models: [MakeModel("plain")]);
        ctx.Services.AddSingleton(Options.Create(new MirbadLLMOptions { AutoStartOnRequest = true }));
        var cut = ctx.Render<Models>();

        Assert.Equal("on request", cut.Find("[data-testid=on-demand-plain]").TextContent);
        Assert.Equal("plain · starts on request", Text(cut, "models-kpi-stopped-detail"));
    }

    [Fact]
    public void OnDemandLabel_NamesOnlyWhatIsSet()
    {
        Assert.Null(UiFormat.OnDemandLabel(false, null, false));
        Assert.Equal("Stops after 30 min idle", UiFormat.OnDemandLabel(false, 30, false));
        Assert.Equal("Starts on request · may be stopped to make room", UiFormat.OnDemandLabel(true, null, true));
    }

    [Fact]
    public void Groups_AreNeedsAttentionRunningStopped_AndAFailedModelIsNeverCountedAsStopped()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("ready", ModelState.Ready));
        runtime.SetStatus(new("starting", ModelState.Starting));
        runtime.SetStatus(new("failed", ModelState.Failed));
        using var ctx = Context(runtime, models: [MakeModel("ready"), MakeModel("starting"), MakeModel("failed"), MakeModel("stopped"), MakeModel("idle")]);
        var cut = ctx.Render<Models>();

        // The old list had two groups and filed the Failed model under Stopped (D-05).
        Assert.Equal(["Needs attention · 1", "Running · 2", "Stopped · 2"], GroupHeaders(cut));
        Assert.Equal(["failed", "ready", "starting", "idle", "stopped"],
            cut.FindAll("[data-testid=models-table] tbody tr[data-testid^=models-row-]").Select(r => r.GetAttribute("data-testid")!["models-row-".Length..]));
        Assert.Equal("failed", cut.Find("[data-testid=models-row-failed]").GetAttribute("data-state"));
        Assert.Contains("c-bad", cut.Find("[data-testid=models-row-failed]").ClassName, StringComparison.Ordinal);

        // The same counts above the table, each once.
        Assert.Equal(("1", "of 5"), (Text(cut, "models-kpi-ready-value"), Text(cut, "models-kpi-ready-unit")));
        Assert.Equal("1", Text(cut, "models-kpi-starting-value"));
        Assert.Equal("1", Text(cut, "models-kpi-failed-value"));
        Assert.Equal("failed", Text(cut, "models-kpi-failed-detail"));
        Assert.Equal("2", Text(cut, "models-kpi-stopped-value"));
        Assert.Equal("idle and 1 more", Text(cut, "models-kpi-stopped-detail"));
        Assert.Equal("5 models ·", Text(cut, "models-count"));

        runtime.SetStatus(new("failed", ModelState.Stopped));
        using var calm = Context(runtime, models: [MakeModel("ready"), MakeModel("failed"), MakeModel("stopped")]);
        var calmCut = calm.Render<Models>();
        Assert.Equal("Stopped · 2", calmCut.Find("[data-testid=models-stopped-group]").TextContent.Trim());
        Assert.Empty(calmCut.FindAll("[data-testid=models-attention-group]"));
    }

    [Fact]
    public void Groups_AreAlwaysOpen_AndARowIsNotAButton()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("ready", ModelState.Ready));
        using var ctx = Context(runtime, models: [MakeModel("ready"), MakeModel("stopped")]);
        var cut = ctx.Render<Models>();

        // The collapse buttons are not carried over (changes 2.3): a header is text; the find box and filters shorten the list.
        Assert.Empty(cut.FindAll("[data-testid=models-table] tr.c-group button"));
        Assert.Single(cut.FindAll("[data-testid=models-row-ready]"));
        Assert.Single(cut.FindAll("[data-testid=models-row-stopped]"));
        // One detail surface (changes 2.4): the row holds links and buttons, and nothing opens a drawer.
        Assert.Null(cut.Find("[data-testid=models-row-ready]").GetAttribute("role"));
        Assert.Null(cut.Find("[data-testid=models-row-ready]").GetAttribute("tabindex"));
        Assert.Empty(cut.FindAll("[data-testid=models-drawer]"));
    }

    [Fact]
    public void AnOldDrawerAddress_GoesToTheModelsOverview()
    {
        using var ctx = Context(new FakeModelRuntime(), models: [MakeModel("alpha", budget: 12)]);
        var nav = ctx.Services.GetRequiredService<NavigationManager>();
        nav.NavigateTo("models?model=alpha");

        ctx.Render<Models>();

        Assert.EndsWith("models/alpha/overview", nav.Uri, StringComparison.Ordinal);
    }

    [Fact]
    public void Rows_ShowBudgetContextKvAndSpeculative()
    {
        var sglang = MakeModel("sg", budget: 84) with
        {
            Runtime = RuntimeKind.Sglang,
            Container = new ContainerRuntimeSettings { Image = "lmsysorg/sglang@sha256:" + new string('a', 64), ExtraArgs = ["--kv-cache-dtype", "fp8_e4m3", "--context-length", "131072"] },
            Speculative = new SpeculativeDecoding("DFLASH", 8),
        };
        using var ctx = Context(new FakeModelRuntime(), models: [sglang]);
        var cut = ctx.Render<Models>();

        Assert.Equal("84.0", cut.Find("[data-testid=models-memory-sg]").TextContent); // the unit is in the column header
        Assert.Equal("131,072", cut.Find("[data-testid=models-context-sg]").TextContent);
        Assert.Equal("fp8_e4m3", cut.Find("[data-testid=models-kv-sg]").TextContent);
        Assert.Equal("—", cut.Find("[data-testid=models-kv-use-sg]").TextContent); // stopped: nothing in use
        Assert.Equal("DFLASH × 8", cut.Find("[data-testid=models-spec-sg]").TextContent);
        Assert.Contains("SGLang", Text(cut, "models-node-sg"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(RuntimeKind.Sglang, "auto (default)")]
    [InlineData(RuntimeKind.Mlx, "Full precision")]
    [InlineData(RuntimeKind.LlamaCpp, "f16 (default)")]
    [InlineData(RuntimeKind.Nim, "NIM default")]
    public void KvCacheLabel_NamesEachRuntimesDefault(RuntimeKind runtime, string label)
        => Assert.Equal(label, UiFormat.KvCacheLabel(MakeModel("m") with { Runtime = runtime }));

    [Fact]
    public void KvCacheLabel_ReadsEachRuntimesSetting()
    {
        Assert.Equal("q8_0", UiFormat.KvCacheLabel(MakeModel("m") with { Runtime = RuntimeKind.LlamaCpp, LlamaCpp = new LlamaCppSettings { ModelFile = "m.gguf", CacheTypeK = "q8_0", CacheTypeV = "q8_0" } }));
        Assert.Equal("K q8_0 · V f16", UiFormat.KvCacheLabel(MakeModel("m") with { Runtime = RuntimeKind.LlamaCpp, LlamaCpp = new LlamaCppSettings { ModelFile = "m.gguf", CacheTypeK = "q8_0", CacheTypeV = "f16" } }));
        Assert.Equal("4-bit", UiFormat.KvCacheLabel(MakeModel("m") with { Runtime = RuntimeKind.Mlx, Mlx = new MlxSettings { ModelFolder = "m", KvBits = 4 } }));
        Assert.Equal("fp8_e5m2", UiFormat.KvCacheLabel(MakeModel("m") with { Runtime = RuntimeKind.Sglang, Container = new ContainerRuntimeSettings { Image = "i", ExtraArgs = ["--kv-cache-dtype=fp8_e5m2"] } }));
    }

    [Fact]
    public void Start_AsksFirst_ThenStartsAStoppedModel_AndStop_AsksFirst_ThenStopsAReadyOne()
    {
        var stopped = MakeModel("stopped-model");
        var ready = MakeModel("ready-model");
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus(ready.Id, ModelState.Ready));
        using var ctx = Context(runtime, models: [stopped, ready]);

        var cut = ctx.Render<Models>();
        Assert.Equal("Start stopped-model", cut.Find("[data-testid=start-stopped-model]").GetAttribute("aria-label"));
        Assert.Equal("dialog", cut.Find("[data-testid=start-stopped-model]").GetAttribute("aria-haspopup"));
        Assert.Empty(cut.FindAll("[data-testid=stop-stopped-model]"));
        Assert.Empty(cut.FindAll("[data-testid=start-ready-model]"));

        // Nothing is sent before the dialog is confirmed (XC-03).
        cut.ClickAt("[data-testid=start-stopped-model]");
        Assert.Equal("true", cut.Find("[data-testid=ask-start-dialog]").GetAttribute("data-open"));
        Assert.Empty(runtime.StartCalls);
        cut.ClickAt("[data-testid=ask-start-dialog-confirm]");
        Assert.Contains(("stopped-model", false), runtime.StartCalls);

        cut.ClickAt("[data-testid=stop-ready-model]");
        Assert.Equal("true", cut.Find("[data-testid=ask-stop-dialog]").GetAttribute("data-open"));
        Assert.Empty(runtime.StopCalls);
        cut.ClickAt("[data-testid=ask-stop-dialog-confirm]");
        Assert.Contains("ready-model", runtime.StopCalls);

        // The page has one set of dialogs: the lifecycle's.
        Assert.Single(cut.FindComponents<ModelLifecycle>());
        Assert.Empty(cut.FindComponents<ApplyChangesDialog>()); // mounted by the lifecycle on first use only
    }

    [Fact]
    public void StartOverMemory_TurnsTheDialogToDoesNotFit_WithExactNumbers_AndForceStartsOnConfirm()
    {
        var model = MakeModel("big-model", budget: 36);
        var runtime = new FakeModelRuntime { RefuseUnlessForce = true };
        using var ctx = Context(runtime, new MemorySnapshot(128, 29.4), models: [model]);

        var cut = ctx.Render<Models>();
        cut.ClickAt($"[data-testid=start-{model.Id}]");
        cut.ClickAt("[data-testid=ask-start-dialog-confirm]");

        Assert.Equal("true", cut.Find("[data-testid=ask-start-dialog]").GetAttribute("data-open"));
        var numbers = cut.Find("[data-testid=ask-start-numbers]").TextContent;
        Assert.Contains("36.0 GiB", numbers, StringComparison.Ordinal);
        Assert.Contains("21.4 GiB", numbers, StringComparison.Ordinal); // 29.4 free minus the 8 GiB reserve
        Assert.Contains("8.0 GiB", numbers, StringComparison.Ordinal);
        Assert.DoesNotContain((model.Id, true), runtime.StartCalls);

        cut.ClickAt("[data-testid=ask-start-dialog-confirm]");

        Assert.Contains((model.Id, true), runtime.StartCalls);
        Assert.Equal("false", cut.Find("[data-testid=ask-start-dialog]").GetAttribute("data-open"));
    }

    [Fact]
    public void StartOverMemory_CancelDoesNotStart()
    {
        var model = MakeModel("big-model", budget: 64);
        var runtime = new FakeModelRuntime { RefuseUnlessForce = true };
        using var ctx = Context(runtime, new MemorySnapshot(128, 40), models: [model]);

        var cut = ctx.Render<Models>();
        cut.ClickAt($"[data-testid=start-{model.Id}]");
        cut.ClickAt("[data-testid=ask-start-dialog-confirm]");
        cut.ClickAt("[data-testid=ask-start-dialog-cancel]");

        Assert.DoesNotContain((model.Id, true), runtime.StartCalls);
        Assert.Equal("false", cut.Find("[data-testid=ask-start-dialog]").GetAttribute("data-open"));
    }

    [Fact]
    public void StartFailure_IsNamedInTheDialog_AndStaysOnThePageUntilDismissed()
    {
        var model = MakeModel("m");
        var runtime = new FakeModelRuntime { Failure = new InvalidOperationException("the node refused the container") };
        using var ctx = Context(runtime, models: [model]);

        var cut = ctx.Render<Models>();
        cut.ClickAt("[data-testid=start-m]");
        cut.ClickAt("[data-testid=ask-start-dialog-confirm]");

        Assert.Equal("Couldn't start m: the node refused the container", cut.Find("[data-testid=ask-refusal]").TextContent.Trim());
        Assert.Equal("true", cut.Find("[data-testid=ask-start-dialog]").GetAttribute("data-open")); // the dialog stays, the row keeps its state
        Assert.Equal("stopped", cut.Find("[data-testid=models-row-m]").GetAttribute("data-state"));

        cut.ClickAt("[data-testid=ask-start-dialog-cancel]");
        Assert.StartsWith("Couldn't start m: the node refused the container", Text(cut, "models-error"), StringComparison.Ordinal);
        cut.ClickAt("[data-testid=models-error-dismiss]");
        Assert.Empty(cut.FindAll("[data-testid=models-error]"));
    }

    [Fact]
    public void States_ShowInPlace_StartingWithElapsedTime_FailedWithItsWholeCauseAndFix_StoppingOffWithTheReason()
    {
        var starting = MakeModel("starting-model");
        var failed = MakeModel("failed-model");
        var stopping = MakeModel("stopping-model", budget: 6);
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus(starting.Id, ModelState.Starting, Since: DateTimeOffset.UtcNow.AddSeconds(-65)));
        string cause = "torch.OutOfMemoryError: CUDA out of memory. Tried to allocate 2.50 GiB. GPU 0 has a total capacity of 23.99 GiB of which 1.12 GiB is free. " +
            "Including non-PyTorch memory, this process has 21.87 GiB memory in use.";
        runtime.SetStatus(new ModelStatus(failed.Id, ModelState.Failed, Since: DateTimeOffset.UtcNow.AddMinutes(-4),
            Error: $"INFO loading\nTraceback (most recent call last):\n{cause}\nINFO shutting down"));
        runtime.SetStatus(new ModelStatus(stopping.Id, ModelState.Stopping, Since: DateTimeOffset.UtcNow));
        using var ctx = Context(runtime, models: [starting, failed, stopping]);

        var cut = ctx.Render<Models>();

        Assert.StartsWith("1:0", cut.Find("[data-testid=state-starting-model-elapsed]").TextContent, StringComparison.Ordinal);
        Assert.Equal("starting", cut.Find("[data-testid=models-row-starting-model]").GetAttribute("data-state"));
        Assert.NotNull(cut.Find("[data-testid=stop-starting-model]")); // a start can be stopped
        Assert.Contains("loading; its log shows the progress", cut.Find("[data-testid=models-row-starting-model]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Figures appear when the model is Ready.", cut.Find("[data-testid=models-row-starting-model]").TextContent, StringComparison.Ordinal);

        // The cause is written in full across the figure columns (it was cut to 140 characters), with Logs and Fix.
        var failure = cut.Find("[data-testid=failure-failed-model]");
        Assert.True(cause.Length > 140);
        Assert.Contains(cause, failure.TextContent, StringComparison.Ordinal);
        Assert.Equal("5", failure.GetAttribute("colspan"));
        Assert.Equal("models/failed-model/logs", failure.QuerySelector("a")!.GetAttribute("href"));
        var fix = cut.Find("[data-testid=fix-failed-model]");
        Assert.Equal(("models/failed-model/overview#fix", "Fix failed-model"), (fix.GetAttribute("href"), fix.GetAttribute("aria-label")));
        Assert.Contains("4m", cut.Find("[data-testid=models-row-failed-model]").TextContent, StringComparison.Ordinal); // how long ago it failed
        // Starting it again as it is stays possible, from the menu, and asks first.
        Assert.Equal("dialog", cut.Find("[data-testid=start-failed-model]").GetAttribute("aria-haspopup"));
        Assert.Equal("Clear error", cut.Find("[data-testid=models-clear-error-failed-model]").TextContent.Trim()); // acts at once
        Assert.Empty(cut.FindAll("[data-testid=models-clear-error-starting-model]"));

        Assert.Equal("Stopping: wait until it reads Stopped", WhyOff(cut, "start-stopping-model"));
        Assert.Contains("releasing 6.0 GiB", cut.Find("[data-testid=models-row-stopping-model]").TextContent, StringComparison.Ordinal);
        Assert.Equal("Delete: stop the model first", Text(cut, "models-delete-stopping-model-off"));
    }

    [Fact]
    public async Task WhenTheStateWasNotRead_RowsReadUnknown_StartIsOff_AndReadAgainBringsTheListBack()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Ready));
        await using var ctx = Context(runtime, models: [MakeModel("alpha"), MakeModel("beta")]);
        ctx.Services.AddScoped<LiveDataService>();
        var cut = ctx.Render<Models>();
        Assert.Equal("ready", cut.Find("[data-testid=models-row-alpha]").GetAttribute("data-state"));
        Assert.Empty(cut.FindAll("[data-testid=models-not-read]"));

        runtime.ListFailure = new InvalidOperationException("secret-host:8443 refused the connection");
        await ctx.Services.GetRequiredService<LiveDataService>().RefreshAsync(Xunit.TestContext.Current.CancellationToken);

        cut.WaitForAssertion(() => Assert.Equal("unknown", cut.Find("[data-testid=models-row-alpha]").GetAttribute("data-state")), Wait);
        // Never "Stopped", and never an offer to start a model that may be running (D-06).
        Assert.Equal("Unknown", Text(cut, "state-alpha"));
        Assert.Equal("Unknown", Text(cut, "state-beta"));
        Assert.Equal(ModelControls.NotRead, WhyOff(cut, "start-alpha"));
        Assert.Equal(ModelControls.NotRead, WhyOff(cut, "start-beta"));
        Assert.Equal(["State not read · 2"], GroupHeaders(cut));
        Assert.Equal("Delete: needs a state reading", Text(cut, "models-delete-alpha-off"));
        // The last good reading, so the user knows what the model was doing.
        Assert.StartsWith("Ready at ", Text(cut, "models-last-alpha"), StringComparison.Ordinal);
        Assert.StartsWith("Stopped at ", Text(cut, "models-last-beta"), StringComparison.Ordinal);
        Assert.Equal("—", Text(cut, "models-kpi-ready-value"));
        var callout = cut.Find("[data-testid=models-not-read]");
        Assert.Contains("Live state was not read", callout.TextContent, StringComparison.Ordinal);
        Assert.Contains("Last good reading", callout.TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-host", cut.Markup, StringComparison.Ordinal); // no exception text on the page

        // Read again while it still fails says so; once the read works the list is back.
        cut.ClickAt("[data-testid=models-read-again]");
        Assert.Equal("Still not read.", Text(cut, "models-read-again-result"));
        runtime.ListFailure = null;
        cut.ClickAt("[data-testid=models-read-again]");
        Assert.Equal("ready", cut.Find("[data-testid=models-row-alpha]").GetAttribute("data-state"));
        Assert.Empty(cut.FindAll("[data-testid=models-not-read]"));
    }

    [Fact]
    public void WhenTheModelListWasNotRead_TheCardSaysSo_NeverNoModelsYet_AndReadAgainBringsItBack()
    {
        var registry = new FailingRegistry(new FakeModelRegistry([MakeModel("alpha")])) { Failure = new IOException("C:\\secret\\models.json is locked") };
        using var ctx = Context(new FakeModelRuntime());
        ctx.Services.AddSingleton<IModelRegistry>(registry); // the last registration wins

        var cut = ctx.Render<Models>();

        // An unread list is not an empty fleet: no "No models yet", no zero in a tile, no exception text.
        Assert.Contains("The model list was not read", Text(cut, "models-list-error"), StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=models-empty]"));
        Assert.Empty(cut.FindAll("[data-testid=models-table]"));
        Assert.Equal("—", Text(cut, "models-kpi-loading-ready-value"));
        Assert.Equal("not read", Text(cut, "models-kpi-loading-ready-detail"));
        Assert.StartsWith("model list not read", Text(cut, "models-count"), StringComparison.Ordinal);
        Assert.DoesNotContain("secret", cut.Markup, StringComparison.Ordinal);

        cut.ClickAt("[data-testid=models-list-read-again]");
        Assert.Equal("Still not read.", Text(cut, "models-list-read-again-result"));

        registry.Failure = null;
        cut.ClickAt("[data-testid=models-list-read-again]");
        Assert.NotNull(cut.Find("[data-testid=models-row-alpha]"));
        Assert.Empty(cut.FindAll("[data-testid=models-list-error]"));
        Assert.Equal("0", Text(cut, "models-kpi-ready-value"));
    }

    private sealed class FailingRegistry(IModelRegistry inner) : IModelRegistry
    {
        public Exception? Failure { get; set; }

        public Task<IReadOnlyList<ModelDefinition>> ListAsync(CancellationToken ct = default) =>
            Failure is { } failure ? Task.FromException<IReadOnlyList<ModelDefinition>>(failure) : inner.ListAsync(ct);

        public Task<ModelDefinition?> GetAsync(string id, CancellationToken ct = default) => inner.GetAsync(id, ct);

        public Task UpsertAsync(ModelDefinition model, CancellationToken ct = default) => inner.UpsertAsync(model, ct);

        public Task<bool> DeleteAsync(string id, CancellationToken ct = default) => inner.DeleteAsync(id, ct);
    }

    [Fact]
    public void AStalledModel_StaysReady_SaysSo_AndOffersRestart()
    {
        var model = MakeModel("wedged");
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus(model.Id, ModelState.Ready));
        var now = DateTimeOffset.UtcNow;
        var history = new FakeMetricsHistory();
        history.ModelSamplesById[model.Id] = Enumerable.Range(0, 73)
            .Select(i => new ModelSample(now.AddMinutes(-6).AddSeconds(i * 5), Kpis(new ModelMetrics(5, 0, 0.111, 0, 0)))).ToList();
        using var ctx = Context(runtime, history: history, models: [model]);

        var cut = ctx.Render<Models>();

        Assert.Equal("ready", cut.Find("[data-testid=models-row-wedged]").GetAttribute("data-state"));
        Assert.Equal(["Running · 1"], GroupHeaders(cut));
        Assert.StartsWith("stalled: 5 requests running and no tokens for 5 min", Text(cut, "progress-wedged"), StringComparison.Ordinal);
        Assert.DoesNotContain("Stop and start it", Text(cut, "progress-wedged"), StringComparison.Ordinal); // the button says it
        // Only a restart helps: it is the row's button, and Stop moves to the menu.
        Assert.Empty(cut.FindAll("[data-testid=stop-wedged]"));
        Assert.NotNull(cut.Find("[data-testid=models-stop-wedged]"));
        cut.ClickAt("[data-testid=restart-wedged]");
        Assert.Equal("true", cut.Find("[data-testid=ask-restart-dialog]").GetAttribute("data-open"));
    }

    [Fact]
    public void APendingRestart_OffersApply_WhichOpensTheApplyDialogOnThisPage()
    {
        var model = MakeModel("edited");
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus(model.Id, ModelState.Ready, RestartPending: true));
        using var ctx = Context(runtime, models: [model]);

        var cut = ctx.Render<Models>();

        Assert.Equal("restart pending", Text(cut, "models-restart-pending-edited"));
        var apply = cut.Find("[data-testid=models-apply-edited]");
        Assert.Equal(("dialog", "Apply saved settings to edited"), (apply.GetAttribute("aria-haspopup"), apply.GetAttribute("aria-label")));
        cut.ClickAt("[data-testid=models-apply-edited]");
        Assert.Equal("true", cut.Find("[data-testid=ask-apply-dialog]").GetAttribute("data-open"));
    }

    [Fact]
    public void AChangedImage_IsSaidOnTheRow_WithTheNextStep_AndAStoppedOneNeedsAttention()
    {
        // Phase 8, runtime package: the node reports the model's image tag on another image than its recipe refresh pinned.
        var model = MakeModel("pinned");
        var running = MakeModel("pinned-ready");
        var runtime = new FakeModelRuntime();
        var change = new ImageChange("sha256:" + new string('a', 64), "sha256:" + new string('b', 64));
        runtime.SetStatus(new ModelStatus(model.Id, ModelState.Stopped) { ImageChanged = change });
        runtime.SetStatus(new ModelStatus(running.Id, ModelState.Ready) { ImageChanged = change });
        using var ctx = Context(runtime, models: [model, running]);

        var cut = ctx.Render<Models>();

        Assert.Equal("Image changed · Refresh the recipe image", Text(cut, "models-image-changed-pinned"));
        Assert.Equal("models/pinned/overview", cut.Find("[data-testid=models-image-changed-pinned] a").GetAttribute("href"));
        Assert.NotNull(cut.Find("[data-testid=models-image-changed-pinned-ready]"));
        // A stopped one cannot start, so it is in "Needs attention"; a Ready one still serves and stays under "Running".
        Assert.Equal("Needs attention · 1", cut.Find("[data-testid=models-attention-group]").TextContent.Trim());
        Assert.Equal("Running · 1", cut.Find("[data-testid=models-running-group]").TextContent.Trim());
        Assert.Empty(cut.FindAll("[data-testid=models-stopped-group]"));
    }

    [Fact]
    public void TokS_IsLiveForReadyModels_AndADashOtherwise_WithTheFleetsGenerationAndKvUse()
    {
        var ready = MakeModel("ready-model");
        var stopped = MakeModel("stopped-model");
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus(ready.Id, ModelState.Ready));
        var kpis = new ModelKpis(
            Load: new ModelMetrics(2, 1, 0.25, GenerationTokensPerSecond: 54.2, PromptTokensPerSecond: 100),
            RequestsPerMinute: 6, TimeToFirstToken: null, InterTokenLatency: null, EndToEndLatency: null, QueueTime: null,
            PrefixCacheHitRate: null, SpecDecodeAcceptanceRate: null, PreemptionsPerMinute: 0,
            FinishedByReasonPerMinute: new Dictionary<string, double>(), ToolCallsPerMinute: 0);
        var history = new FakeMetricsHistory { LatestKpis = new Dictionary<string, ModelKpis> { [ready.Id] = kpis, [stopped.Id] = kpis } };
        using var ctx = Context(runtime, history: history, models: [ready, stopped]);

        var cut = ctx.Render<Models>();

        Assert.Equal("54.2", cut.Find("[data-testid=tok-s-ready-model]").TextContent);
        Assert.Equal("—", cut.Find("[data-testid=tok-s-stopped-model]").TextContent); // a stale sample is not shown
        Assert.Equal("25 %", cut.Find("[data-testid=models-kv-use-ready-model]").TextContent);
        Assert.Equal("—", cut.Find("[data-testid=models-kv-use-stopped-model]").TextContent);
        // The tile sums the Ready generation models only: the stopped model's old sample is not in it.
        Assert.Equal("54.2", Text(cut, "models-kpi-generation-value"));
        Assert.Equal("1 Ready model, latest sample", Text(cut, "models-kpi-generation-detail"));
    }

    [Fact]
    public void PoolingWithoutHistory_ShowsInputThroughput_AndTheMenuSaysItCannotChat()
    {
        var model = MakeModel("embedding") with { Tags = [ModelTags.Embedding] };
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new(model.Id, ModelState.Ready));
        using var ctx = Context(runtime, models: [model]);
        var reader = (FakeModelMetricsReader)ctx.Services.GetRequiredService<IModelMetricsReader>();
        reader.Set(model.Id, new(0, 0, 0, GenerationTokensPerSecond: 7, PromptTokensPerSecond: 123));

        var cut = ctx.Render<Models>();

        Assert.Equal("123", cut.Find("[data-testid=tok-s-embedding]").TextContent);
        Assert.Contains("input tok/s", cut.Find("[data-testid=models-row-embedding]").TextContent, StringComparison.Ordinal);
        // An embedding model is Ready and still cannot chat (missed 2.11): the menu says so and offers Connect.
        Assert.Equal("Chat: an embedding model cannot chat", Text(cut, "models-chat-embedding"));
        Assert.Equal("access", cut.Find("[data-testid=models-connect-embedding]").GetAttribute("href"));
        Assert.Equal("no generation model is Ready", Text(cut, "models-kpi-generation-detail"));
    }

    [Fact]
    public void ServedName_LinksToTheModel_AndTheTourAnchorsAreInPlace()
    {
        var a = MakeModel("alpha");
        var b = MakeModel("beta");
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Ready));
        using var ctx = Context(runtime, models: [a, b]);

        var cut = ctx.Render<Models>();

        Assert.Equal("models/alpha/overview", cut.Find("[data-testid=models-link-alpha]").GetAttribute("href"));
        Assert.Equal("models-list", cut.Find("[data-testid=models-table]").GetAttribute("data-tour"));
        Assert.Equal("add-model", cut.Find("[data-testid=add-model]").GetAttribute("data-tour"));
        // The page head holds the two actions on models, and one of them is the primary button.
        Assert.Equal(["install-recipe", "add-model"], cut.FindAll(".c-pagehead .c-btns a").Select(x => x.GetAttribute("data-testid")));
        Assert.Equal("models/install", cut.Find("[data-testid=install-recipe]").GetAttribute("href"));
        Assert.Single(cut.FindAll(".c-pagehead .c-btn--primary"));
        // Only the first row's Start/Stop is the tour's anchor.
        Assert.Equal("model-start", cut.Find("[data-testid=stop-alpha]").GetAttribute("data-tour"));
        Assert.Null(cut.Find("[data-testid=start-beta]").GetAttribute("data-tour"));
        Assert.Single(cut.FindAll("[data-tour=model-start]"));
        // The page head: two ways in; the other two buttons moved to the model and the top bar (changes 2.13).
        Assert.Equal(["Install from recipe", "Add model"], cut.FindAll(".c-pagehead .c-btns a").Select(l => l.TextContent.Trim()));
    }

    // ---- Group packing ----

    [Theory]
    [InlineData("1,4,1", 25, "0")]          // everything fits on one page
    [InlineData("3,20,10", 25, "0,23")]     // the third group would be split: it starts the next page whole
    [InlineData("3,20,2,10", 25, "0,25")]   // a small group still fits after the second
    [InlineData("40", 25, "0,25")]          // larger than a page: the one case that continues
    [InlineData("2,60,3", 25, "0,2,27,52")] // and the group after it shares the last of those pages when it fits
    [InlineData("50,5", 25, "0,25,50")]
    [InlineData("3,20,10", 0, "0")]         // All
    [InlineData("", 25, "0")]
    public void PageStarts_PackWholeGroups_AndOnlyAGroupLargerThanAPageContinues(string groups, int size, string expected)
    {
        List<int> sizes = groups.Length == 0 ? [] : [.. groups.Split(',').Select(n => int.Parse(n, System.Globalization.CultureInfo.InvariantCulture))];

        Assert.Equal(expected, string.Join(',', Models.PageStarts(sizes, size)));
    }

    [Fact]
    public void Paging_NeverSplitsAGroupThatFitsOnAPage()
    {
        var runtime = new FakeModelRuntime();
        var models = Enumerable.Range(0, 14).Select(i => MakeModel($"m{i:00}")).ToArray();
        foreach (var m in models.Take(6))
        {
            runtime.SetStatus(new ModelStatus(m.Id, ModelState.Ready));
        }

        using var ctx = Context(runtime, models: models);
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("models?size=10");

        var cut = ctx.Render<Models>();

        // Six running and eight stopped at ten rows a page: the old list put four stopped rows under the running ones.
        Assert.Equal(["Running · 6"], GroupHeaders(cut));
        Assert.Equal(6, cut.FindAll("[data-testid^=models-row-]").Count);
        Assert.Equal("1–6 of 14", cut.Find("[data-testid=models-pager-range]").TextContent);
        Assert.Equal("Groups are never split across pages.", cut.Find("[data-testid=models-pager-note]").TextContent);

        cut.ClickAt("[data-testid=models-pager-next]");

        Assert.Equal(["Stopped · 8"], GroupHeaders(cut));
        Assert.Equal("7–14 of 14", cut.Find("[data-testid=models-pager-range]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=models-pager-next]"));
    }
}
