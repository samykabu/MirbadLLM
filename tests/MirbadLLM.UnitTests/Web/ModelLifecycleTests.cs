using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MirbadLLM.Core;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// <see cref="ModelLifecycle"/>: the dialogs the model's header and the Models list share (redesign changes.md 2.9 to
/// 2.12; review MO-20, XC-06). A refusal is a state of the dialog in plain words; the calls that act at once
/// (<c>StartAsync</c>, <c>StopAsync</c>) keep working for the pages that are not rebuilt.
/// </summary>
public sealed class ModelLifecycleTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    private static readonly ModelDefinition Coder = Model("coder", "node-a");
    private static readonly ModelDefinition Planner = Model("planner", "node-a");

    private static ModelDefinition Model(string id, string node) => new()
    {
        Id = id, ServedName = id, ModelPath = id, MemoryBudgetGiB = 10, Placement = new ModelPlacement(node),
    };

    private static BunitContext Context(FakeModelRuntime runtime, out Toasts toasts, params ModelDefinition[] models)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelRegistry>(new FakeModelRegistry(models));
        ctx.Services.AddSingleton<IModelRuntime>(runtime);
        toasts = new Toasts();
        ctx.Services.AddSingleton(toasts);
        return ctx;
    }

    private static IRenderedComponent<ModelLifecycle> Render(BunitContext ctx, Action? changed = null, Action<string>? deleted = null, params ModelDefinition[] models) =>
        ctx.Render<ModelLifecycle>(p => p
            .Add(x => x.Models, models)
            .Add(x => x.Changed, () => changed?.Invoke())
            .Add(x => x.Deleted, (string id) => deleted?.Invoke(id)));

    [Fact]
    public async Task AskStart_WhileAnotherModelStartsOnTheNode_SaysTheStartIsQueued_ThenQueuesIt_AndReportsWhenItRuns()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("planner", ModelState.Starting, Since: DateTimeOffset.UtcNow));
        using var ctx = Context(runtime, out var toasts, Coder, Planner);
        using var host = new HostBuilder().Build();
        ctx.Services.AddSingleton(sp => new ModelStartService(sp.GetRequiredService<IModelRegistry>(), runtime,
            host.Services.GetRequiredService<IHostApplicationLifetime>()));
        int changed = 0;
        var cut = Render(ctx, () => changed++, null, Coder, Planner);
        cut.Instance.AnswerWait = TimeSpan.FromMilliseconds(50);

        await cut.InvokeAsync(() => cut.Instance.AskStartAsync("coder"));

        Assert.Equal("Start coder on node-a?", cut.Find("[data-testid=ask-start-dialog] h2").TextContent);
        Assert.Contains("planner is still starting on node-a.", cut.Find("[data-testid=ask-start-queue]").TextContent, StringComparison.Ordinal);
        Assert.Contains("this start is queued and runs when planner is Ready", cut.Find("[data-testid=ask-start-queue]").TextContent, StringComparison.Ordinal);
        Assert.Equal("Queue start", cut.Find("[data-testid=ask-start-dialog-confirm]").TextContent.Trim());
        Assert.Empty(runtime.StartCalls);

        await cut.Find("[data-testid=ask-start-dialog-confirm]").ClickAsync(new());

        // The start waits behind planner: the dialog does not wait with it, and the page says it is queued.
        Assert.Equal("false", cut.Find("[data-testid=ask-start-dialog]").GetAttribute("data-open"));
        Assert.True(cut.Instance.IsQueued("coder"));
        Assert.Contains(toasts.Entries, e => e.Outcome.Text == "Start of coder queued: it runs when planner is Ready.");
        Assert.Empty(runtime.StartCalls);
        Assert.True(changed >= 1);

        runtime.SetStatus(new ModelStatus("planner", ModelState.Ready));

        cut.WaitForAssertion(() => Assert.Equal([("coder", false)], runtime.StartCalls), Wait);
        cut.WaitForAssertion(() => Assert.Contains(toasts.Entries, e => e.Outcome.Text == "Start sent. coder is loading on node-a."), Wait);
        Assert.Null(cut.Instance.Error);
    }

    [Fact]
    public async Task AskStart_OfAModelAMoveHolds_IsRefusedInTheDialog_NamingTheMove()
    {
        var runtime = new FakeModelRuntime();
        using var ctx = Context(runtime, out _, Coder);
        ctx.Services.AddSingleton<IOwnershipStore>(new DashboardGroupingTests.OneRecordStore(DashboardGroupingTests.Holder(OwnershipKind.Move, "coder")));
        var cut = Render(ctx, null, null, Coder);

        await cut.InvokeAsync(() => cut.Instance.AskStartAsync("coder"));
        await cut.Find("[data-testid=ask-start-dialog-confirm]").ClickAsync(new());

        const string words = "Couldn't start coder: a move to node pc (stage downloading) is running on it. Wait for the move to finish, or cancel it in the model's editor.";
        Assert.Equal(words, cut.Find("[data-testid=ask-refusal]").TextContent.Trim());
        Assert.Equal("alert", cut.Find("[data-testid=ask-refusal]").GetAttribute("role"));
        Assert.Equal("true", cut.Find("[data-testid=ask-start-dialog]").GetAttribute("data-open"));
        Assert.Equal(words, cut.Instance.Error);
        Assert.Empty(runtime.StartCalls);
    }

    [Fact]
    public async Task AskStop_OfAStartingModel_SaysTheStartIsCancelled_AndOffersToKeepStarting()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("coder", ModelState.Starting, Since: DateTimeOffset.UtcNow));
        using var ctx = Context(runtime, out _, Coder);
        var cut = Render(ctx, null, null, Coder);

        await cut.InvokeAsync(() => cut.Instance.AskStopAsync("coder"));

        Assert.Equal("Stop coder?", cut.Find("[data-testid=ask-stop-dialog] h2").TextContent);
        Assert.Contains("The start that is running is cancelled", cut.Find("[data-testid=ask-stop-dialog]").TextContent, StringComparison.Ordinal);
        Assert.Equal("Keep starting", cut.Find("[data-testid=ask-stop-dialog-cancel]").TextContent.Trim());
        Assert.Empty(cut.FindAll("[data-testid=ask-stop-inflight]")); // no router counters registered: nothing is claimed
        Assert.Contains("Frees10.0 GiB on node-a", cut.Find("[data-testid=ask-stop-facts]").TextContent.Replace("\n", "", StringComparison.Ordinal).Replace("  ", "", StringComparison.Ordinal), StringComparison.Ordinal);

        await cut.Find("[data-testid=ask-stop-dialog-cancel]").ClickAsync(new());
        Assert.Empty(runtime.StopCalls);
    }

    [Fact]
    public async Task AskStop_OfAnOnDemandModel_SaysTheNextRequestStartsItAgain()
    {
        var onDemand = Coder with { StartOnRequest = true };
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("coder", ModelState.Ready));
        using var ctx = Context(runtime, out _, onDemand);
        var cut = Render(ctx, null, null, onDemand);

        await cut.InvokeAsync(() => cut.Instance.AskStopAsync("coder"));

        Assert.Contains("or until the next request starts it", cut.Find("[data-testid=ask-stop-dialog]").TextContent, StringComparison.Ordinal);
        Assert.Contains("On: the next request starts it again", cut.Find("[data-testid=ask-stop-facts]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AskDelete_OfAModelAMoveHolds_IsRefusedInTheDialog_AndThePageStays()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelRuntime>(new FakeModelRuntime());
        ctx.Services.AddSingleton<IModelRegistry>(new HeldRegistry(new ModelBusyException("coder", DashboardGroupingTests.Holder(OwnershipKind.Move, "coder"))));
        string? deleted = null;
        var cut = Render(ctx, null, id => deleted = id, Coder);

        await cut.InvokeAsync(() => cut.Instance.AskDeleteAsync("coder"));
        Assert.Equal("Delete coder?", cut.Find("[data-testid=ask-delete-dialog] h2").TextContent);
        await cut.Find("[data-testid=ask-delete-dialog-confirm]").ClickAsync(new());

        Assert.Equal("Not deleted: a move to node pc (stage downloading) holds coder. Delete it once that has finished, or cancel the move first.",
            cut.Find("[data-testid=ask-refusal]").TextContent.Trim());
        Assert.Equal("true", cut.Find("[data-testid=ask-delete-dialog]").GetAttribute("data-open"));
        Assert.Null(deleted);
    }

    [Fact]
    public async Task AskDelete_OfARunningModel_SaysToStopItFirst()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelRuntime>(new FakeModelRuntime());
        ctx.Services.AddSingleton<IModelRegistry>(new HeldRegistry(new ModelBusyException("Stop 'coder' before deleting it.")));
        var cut = Render(ctx, null, null, Coder);

        await cut.InvokeAsync(() => cut.Instance.AskDeleteAsync("coder"));
        await cut.Find("[data-testid=ask-delete-dialog-confirm]").ClickAsync(new());

        Assert.Equal("Not deleted: coder is running. Stop the model first, then delete it.", cut.Find("[data-testid=ask-refusal]").TextContent.Trim());
    }

    [Fact]
    public async Task StartAndStop_AtOnce_StillWork_AndSayATransportFailureInPlainWords()
    {
        var runtime = new FakeModelRuntime { Failure = new HttpRequestException("Connection refused (10.0.0.7:7443)") };
        using var ctx = Context(runtime, out _, Coder);
        int changed = 0;
        var cut = Render(ctx, () => changed++, null, Coder);

        await cut.InvokeAsync(() => cut.Instance.StartAsync("coder"));

        Assert.Equal("Couldn't start coder: its node did not answer. Check the node under Operate, then try again.", cut.Instance.Error);
        Assert.Equal(1, changed);
        Assert.False(cut.Instance.IsBusy("coder"));

        await cut.InvokeAsync(() => cut.Instance.StopAsync("coder"));

        Assert.Equal("Couldn't stop coder: its node did not answer. Check the node under Operate, then try again.", cut.Instance.Error);
        cut.Instance.ClearError();
        Assert.Null(cut.Instance.Error);

        runtime.Failure = null;
        await cut.InvokeAsync(() => cut.Instance.StartAsync("coder"));
        Assert.Null(cut.Instance.Error);
        Assert.Equal([("coder", false), ("coder", false)], runtime.StartCalls);
    }

    /// <summary>A registry whose delete is refused.</summary>
    private sealed class HeldRegistry(ModelBusyException refusal) : IModelRegistry
    {
        public Task<IReadOnlyList<ModelDefinition>> ListAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ModelDefinition>>([Coder]);

        public Task<ModelDefinition?> GetAsync(string id, CancellationToken ct = default) => Task.FromResult<ModelDefinition?>(Coder);

        public Task UpsertAsync(ModelDefinition model, CancellationToken ct = default) => Task.CompletedTask;

        public Task<bool> DeleteAsync(string id, CancellationToken ct = default) => throw refusal;
    }
}
