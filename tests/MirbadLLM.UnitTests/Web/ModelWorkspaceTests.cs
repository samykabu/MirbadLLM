using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.UnitTests.Benchmarking.Fakes;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// bUnit tests for the model workspace: the persistent <see cref="ModelHeader"/> (identity, live state, chips, Start/Stop
/// through admission, Chat, the line tabs) and the Overview page.
/// </summary>
public sealed partial class ModelWorkspaceTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    private static readonly ModelDefinition Alpha = new()
    {
        Id = "alpha", ServedName = "Alpha-9B", ModelPath = "Alpha-9B", MemoryBudgetGiB = 24, MaxModelLen = 32_768, MaxNumSeqs = 8,
    };

    private static Bunit.BunitContext MakeContext(FakeModelRuntime runtime, params ModelDefinition[] models)
    {
        var ctx = new Bunit.BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelRegistry>(new FakeModelRegistry(models));
        ctx.Services.AddSingleton<IModelRuntime>(runtime);
        return ctx;
    }

    [Fact]
    public async Task OverviewChecksChatOnlyOnClickAndShowsCheckedResult()
    {
        var ct = Xunit.TestContext.Current.CancellationToken;
        var path = Directory.CreateTempSubdirectory("mirbad-qualification-ui-");
        try
        {
            var runtime = new FakeModelRuntime();
            runtime.SetStatus(new ModelStatus(Alpha.Id, ModelState.Ready));
            using var ctx = MakeContext(runtime, Alpha);
            var registry = new FakeModelRegistry([Alpha]);
            var cluster = new FakeCluster().Running(Alpha);
            using var handler = new ChatProbeHandler();
            using var http = new HttpClient(handler, disposeHandler: false);
            var store = new BenchmarkStore(Options.Create(new MirbadLLMOptions { DataPath = path.FullName }));
            ctx.Services.AddSingleton(new DeploymentQualificationService(registry, cluster, cluster, new ProbeTargets(http), store, new MaintenanceModeService(), TimeProvider.System));
            var admin = new ProbeAdmin();
            ctx.Services.AddSingleton<IAdminReauthenticator>(admin);
            var cut = ctx.Render<ModelOverview>(p => p.Add(x => x.Id, Alpha.Id));

            // The four words of the capability vocabulary: a tagged task without a result reads "Not checked".
            Assert.Equal("Not checked", cut.Find("[data-testid=capability-chat-state]").TextContent.Trim());
            Assert.Equal("Not offered", cut.Find("[data-testid=capability-embedding-state]").TextContent.Trim()); // not tagged, so never "Failed"
            Assert.Equal("menu", cut.Find("[data-testid=capability-check]").GetAttribute("aria-haspopup")); // one menu, not a button per row
            Assert.Equal(0, handler.Requests);
            await cut.Find("[data-testid=check-chat-support]").ClickAsync(new MouseEventArgs());
            Assert.Contains("Sign in", cut.Find("[data-testid=capability-error]").TextContent, StringComparison.Ordinal);
            Assert.Equal(0, handler.Requests);
            admin.Outcome = AdminReauthOutcome.Verified;
            Task? click = null;
            await cut.InvokeAsync(() => { click = cut.Find("[data-testid=check-chat-support]").ClickAsync(new MouseEventArgs()); });
            await handler.Entered.Task.WaitAsync(Wait, ct);
            cut.WaitForAssertion(() => Assert.True(cut.Find("[data-testid=capability-check]").HasAttribute("disabled")), Wait);
            Assert.Equal("Checking chat…", cut.Find("[data-testid=capability-check-why]").TextContent); // off, with the reason beside it
            Assert.Empty(cut.FindAll("[data-testid=check-chat-support]"));

            handler.Continue.TrySetResult();
            await click!;
            var evidence = cut.Find("[data-testid=capability-chat]");
            Assert.Equal("Works", cut.Find("[data-testid=capability-chat-state]").TextContent.Trim());
            Assert.NotNull(evidence.QuerySelector("time[datetime]"));
            Assert.Equal("by hand", cut.Find("[data-testid=capability-chat-by]").TextContent);
            Assert.StartsWith("Chat: works.", cut.Find("[data-testid=capability-done]").TextContent, StringComparison.Ordinal);
            Assert.Equal(1, handler.Requests);
        }
        finally { path.Delete(recursive: true); }
    }

    /// <summary>
    /// The two other refusals of a capability check (phase 2 coverage row 90): admin login off, and a check that could
    /// not be saved. Each is said in the panel in plain words and sends nothing to the model.
    /// </summary>
    [Fact]
    public async Task Overview_CapabilityCheck_WithAdminLoginOff_AndOneThatCannotBeSaved_SayWhyInPlainWords()
    {
        var path = Directory.CreateTempSubdirectory("mirbad-qualification-ui-");
        try
        {
            var runtime = new FakeModelRuntime();
            runtime.SetStatus(new ModelStatus(Alpha.Id, ModelState.Ready));
            var cluster = new FakeCluster().Running(Alpha);
            using var handler = new ChatProbeHandler();
            handler.Continue.TrySetResult();
            using var http = new HttpClient(handler, disposeHandler: false);
            var store = new BenchmarkStore(Options.Create(new MirbadLLMOptions { DataPath = path.FullName }));

            // No reauthenticator: admin login is off, so no check can be run, and the panel says how to turn it on.
            using (var ctx = MakeContext(runtime, Alpha))
            {
                ctx.Services.AddSingleton(new DeploymentQualificationService(new FakeModelRegistry([Alpha]), cluster, cluster, new ProbeTargets(http), store, new MaintenanceModeService(), TimeProvider.System));
                var cut = ctx.Render<ModelOverview>(p => p.Add(x => x.Id, Alpha.Id));
                await cut.Find("[data-testid=check-chat-support]").ClickAsync(new MouseEventArgs());
                Assert.Equal("Enable admin login to run a capability check.", cut.Find("[data-testid=capability-error]").TextContent.Trim());
                Assert.Equal("Not checked", cut.Find("[data-testid=capability-chat-state]").TextContent.Trim());
                Assert.Equal(0, handler.Requests);
            }

            // Signed in, but the check's service no longer knows the model (it was removed while the page was open): the
            // check cannot be saved, and the panel says so without the exception's own text.
            using (var ctx = MakeContext(runtime, Alpha))
            {
                ctx.Services.AddSingleton(new DeploymentQualificationService(new FakeModelRegistry([]), cluster, cluster, new ProbeTargets(http), store, new MaintenanceModeService(), TimeProvider.System));
                ctx.Services.AddSingleton<IAdminReauthenticator>(new ProbeAdmin { Outcome = AdminReauthOutcome.Verified });
                var cut = ctx.Render<ModelOverview>(p => p.Add(x => x.Id, Alpha.Id));
                await cut.Find("[data-testid=check-chat-support]").ClickAsync(new MouseEventArgs());
                string error = cut.Find("[data-testid=capability-error]").TextContent.Trim();
                Assert.Equal("The check could not be saved. Reopen the model and try again.", error);
                Assert.DoesNotContain("Unknown model", cut.Markup, StringComparison.Ordinal);
                Assert.False(cut.Find("[data-testid=capability-check]").HasAttribute("disabled")); // the check can be tried again
                Assert.Equal(0, handler.Requests);
            }
        }
        finally { path.Delete(recursive: true); }
    }

    [Fact]
    public async Task OverviewRefreshesPlannerChatAndIndividualImageFormatsAfterAutomaticChecks()
    {
        var ct = Xunit.TestContext.Current.CancellationToken;
        var path = Directory.CreateTempSubdirectory("mirbad-qualification-ui-");
        try
        {
            var model = Alpha with { Tags = [ModelTags.Planner, ModelTags.Vision] };
            var runtime = new FakeModelRuntime();
            runtime.SetStatus(new ModelStatus(model.Id, ModelState.Ready));
            using var ctx = MakeContext(runtime, model);
            var registry = new FakeModelRegistry([model]);
            var cluster = new FakeCluster().Running(model);
            using var handler = new ChatProbeHandler();
            using var http = new HttpClient(handler, disposeHandler: false);
            var store = new BenchmarkStore(Options.Create(new MirbadLLMOptions { DataPath = path.FullName }));
            var maintenance = new MaintenanceModeService();
            var probes = new DeploymentQualificationService(registry, cluster, cluster, new ProbeTargets(http), store, maintenance, TimeProvider.System);
            using var qualifier = new FirstReadyQualifier(registry, cluster, cluster, probes, new(),
                Microsoft.Extensions.Logging.Abstractions.NullLogger<FirstReadyQualifier>.Instance);
            ctx.Services.AddSingleton(probes);
            ctx.Services.AddSingleton(qualifier);
            var cut = ctx.Render<ModelOverview>(p => p.Add(x => x.Id, model.Id));
            Assert.Equal("Not checked", cut.Find("[data-testid=capability-chat-state]").TextContent.Trim());

            string digest = FakeCluster.Hash(model);
            await store.SaveDeploymentEvidenceAsync(model.Id, new(DeploymentProbeTask.Vision, DeploymentProbeState.Supported,
                "PNG verified.", DateTimeOffset.UtcNow, digest), ct);
            await store.SaveDeploymentEvidenceAsync(model.Id, new(DeploymentProbeTask.VisionJpeg, DeploymentProbeState.Failed,
                "The runtime rejected JPEG.", DateTimeOffset.UtcNow, digest), ct);
            handler.Continue.TrySetResult();
            await qualifier.SweepAsync(ct);

            cut.WaitForAssertion(() =>
            {
                Assert.Contains("Tagged Planner. The running deployment passed the chat check.", cut.Find("[data-testid=overview-capabilities]").TextContent, StringComparison.Ordinal);
                Assert.Equal("Works", cut.Find("[data-testid=capability-chat-state]").TextContent.Trim());
                var png = cut.Find("[data-testid=capability-vision]");
                var jpeg = cut.Find("[data-testid=capability-visionjpeg]");
                Assert.StartsWith("Vision (PNG)", png.QuerySelector("td")!.TextContent.Trim(), StringComparison.Ordinal);
                Assert.Equal("Works", cut.Find("[data-testid=capability-vision-state]").TextContent.Trim());
                Assert.StartsWith("Vision (JPEG)", jpeg.QuerySelector("td")!.TextContent.Trim(), StringComparison.Ordinal);
                Assert.Equal("Failed", cut.Find("[data-testid=capability-vision-jpeg-state]").TextContent.Trim());
                Assert.Contains("The runtime rejected JPEG.", cut.Find("[data-testid=capability-visionjpeg-result]").TextContent, StringComparison.Ordinal); // the row under the task
            }, Wait);
        }
        finally { path.Delete(recursive: true); }
    }

    private sealed class ProbeAdmin : IAdminReauthenticator
    {
        public bool LoginEnabled => true;
        public AdminReauthOutcome Outcome { get; set; } = AdminReauthOutcome.LoginRequired;
        public AdminReauthOutcome Verify(System.Security.Claims.ClaimsPrincipal? user) => Outcome;
    }

    private sealed class ProbeTargets(HttpClient client) : IBenchmarkTargetResolver
    {
        public Task<BenchmarkEndpoint> ResolveAsync(string modelId, ModelStatus status, CancellationToken ct = default) =>
            Task.FromResult(new BenchmarkEndpoint(new Uri("http://fake-runtime/"), BenchmarkDataPaths.Direct));

        public HttpClient GetClient(Uri baseUri) => client;
    }

    private sealed class ChatProbeHandler : HttpMessageHandler
    {
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Continue { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int Requests { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            Entered.TrySetResult();
            await Continue.Task.WaitAsync(cancellationToken);
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent("""{"choices":[{"message":{"content":"OK"}}]}"""),
            };
        }
    }

    [Fact]
    public async Task Header_WhenTheStateListIsNotRead_AsksForItsOwnModel_AndNeverKeepsTheEarlierState()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Ready));
        await using var ctx = MakeContext(runtime, Alpha);
        ctx.Services.AddScoped<LiveDataService>();
        var cut = ctx.Render<ModelHeader>(p => p.Add(x => x.ModelId, "alpha").Add(x => x.Current, "logs"));
        Assert.Equal("ready", cut.Find("[data-testid=model-header-state]").GetAttribute("data-state"));

        // The list read fails while the model has stopped: the header must not go on saying Ready (D-06).
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Stopped));
        runtime.ListFailure = new InvalidOperationException("the status service is down");
        await ctx.Services.GetRequiredService<LiveDataService>().RefreshAsync(Xunit.TestContext.Current.CancellationToken);

        cut.WaitForAssertion(() => Assert.Equal("stopped", cut.Find("[data-testid=model-header-state]").GetAttribute("data-state")), Wait);
    }

    [Fact]
    public void Header_ShowsServedNameIdStateChipsAndTheCurrentTab()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Ready));
        using var ctx = MakeContext(runtime, Alpha);

        var cut = ctx.Render<ModelHeader>(p => p.Add(x => x.ModelId, "alpha").Add(x => x.Current, "logs"));

        // The object bar of option C, on its own c-ui root so it also draws on a page that is not rebuilt.
        Assert.NotNull(cut.Find(".c-ui > header.c-obar[data-testid=model-header]"));
        Assert.Equal("Alpha-9B", cut.Find("h1[data-testid=page-title]").TextContent);
        Assert.Equal("alpha", cut.Find("[data-testid=model-header-id]").TextContent);
        Assert.Equal("ready", cut.Find("[data-testid=model-header-state]").GetAttribute("data-state"));
        Assert.Equal("models", cut.Find("[data-testid=model-header-back]").GetAttribute("href"));
        Assert.Equal("runtimevLLM", cut.Find("[data-testid=model-header-runtime]").TextContent);
        Assert.Equal("budget24.0 GiB", cut.Find("[data-testid=model-header-budget]").TextContent);
        Assert.Equal("context32,768 tok", cut.Find("[data-testid=model-header-context]").TextContent);
        Assert.Equal("endpoint/v1", cut.Find("[data-testid=model-header-endpoint]").TextContent);

        // One tab bar for every page of the model; only the current page is marked, and the tour can find both groups.
        var tabs = cut.Find("[data-testid=model-tabs]");
        Assert.Equal("model-tabs", tabs.GetAttribute("data-tour"));
        Assert.Equal(["overview", "settings", "logs", "benchmark", "tune"],
            cut.FindAll("[data-testid=model-tabs] a").Select(a => a.GetAttribute("data-testid")!["model-tab-".Length..]).ToArray());
        Assert.Equal("page", cut.Find("[data-testid=model-tab-logs]").GetAttribute("aria-current"));
        Assert.Null(cut.Find("[data-testid=model-tab-settings]").GetAttribute("aria-current"));
        Assert.Equal("models/alpha", cut.Find("[data-testid=model-tab-settings]").GetAttribute("href"));
        Assert.Equal("models/alpha/overview", cut.Find("[data-testid=model-tab-overview]").GetAttribute("href"));
        Assert.NotNull(cut.Find("[data-tour=model-actions] [data-testid=header-stop]"));
        Assert.NotNull(cut.Find("[data-tour=model-actions] [data-testid=header-restart]"));

        // Ready: Chat opens the Playground with this model preselected.
        Assert.Equal("chat?model=Alpha-9B", cut.Find("[data-testid=header-chat]").GetAttribute("href"));
    }

    [Fact]
    public void Header_UsesThePagesToasts_SoAModelPageHasOneToastHost()
    {
        using var ctx = MakeContext(new FakeModelRuntime(), Alpha);

        // Every model page is a CPage, which holds the toasts; the header brings none of its own.
        var alone = ctx.Render<ModelHeader>(p => p.Add(x => x.ModelId, "alpha").Add(x => x.Current, "settings"));
        Assert.Empty(alone.FindAll("[data-testid=toasts]"));
        Assert.Equal(["c-ui", "c-mh-scope"], [.. alone.Find(".c-ui").ClassList]);

        var inPage = ctx.Render<CPage>(p => p.AddChildContent<ModelHeader>(h => h.Add(x => x.ModelId, "alpha").Add(x => x.Current, "overview")));
        Assert.Single(inPage.FindAll("[data-testid=toasts]"));
        Assert.Empty(inPage.FindAll(".c-mh-alone"));
    }

    [Fact]
    public void Header_StoppedModel_OffersStart_AndChatSaysWhyItIsOff()
    {
        using var ctx = MakeContext(new FakeModelRuntime(), Alpha);

        var cut = ctx.Render<ModelHeader>(p => p.Add(x => x.ModelId, "alpha").Add(x => x.Current, "overview"));

        var start = cut.Find("[data-testid=header-start]");
        Assert.False(start.HasAttribute("disabled"));
        Assert.Equal("dialog", start.GetAttribute("aria-haspopup"));
        Assert.Empty(cut.FindAll("[data-testid=header-chat]"));
        var chat = cut.Find("[data-testid=header-chat-disabled]");
        Assert.True(chat.HasAttribute("disabled"));
        var why = cut.Find("[data-testid=header-chat-disabled-why]");
        Assert.Equal("Chat opens once the model is Ready", why.TextContent);
        Assert.Equal(why.Id, chat.GetAttribute("aria-describedby"));
        Assert.Equal("starts only when you start it", cut.Find("[data-testid=model-header-stamp]").TextContent);

        // A stopped model can be deleted from the header's menu; a running one says why not.
        Assert.Equal("dialog", cut.Find("[data-testid=header-menu-delete]").GetAttribute("aria-haspopup"));
        Assert.Empty(cut.FindAll("[data-testid=header-menu-readout]"));
    }

    [Fact]
    public void Header_Start_OpensTheFitCheck_AndStartsOnConfirm()
    {
        var runtime = new FakeModelRuntime();
        using var ctx = MakeContext(runtime, Alpha);
        ctx.Services.AddSingleton<IMemoryProbe>(new FakeMemoryProbe(new MemorySnapshot(128, 100)));
        var toasts = new Toasts();
        ctx.Services.AddSingleton(toasts);
        var cut = ctx.Render<ModelHeader>(p => p.Add(x => x.ModelId, "alpha").Add(x => x.Current, "overview"));

        cut.Find("[data-testid=header-start]").Click();

        // Start… never starts by itself: the dialog shows the fit first.
        cut.WaitForAssertion(() => Assert.Equal("true", cut.Find("[data-testid=ask-start-dialog]").GetAttribute("data-open")), Wait);
        Assert.Empty(runtime.StartCalls);
        cut.WaitForAssertion(() => Assert.StartsWith("Fits: needs 24.0 GiB", cut.Find("[data-testid=ask-start-fit]").TextContent.Trim(), StringComparison.Ordinal), Wait);
        Assert.Contains("c-ok", cut.Find("[data-testid=ask-start-fit]").ClassList);

        cut.Find("[data-testid=ask-start-dialog-confirm]").Click();

        cut.WaitForAssertion(() => Assert.Equal([("alpha", false)], runtime.StartCalls), Wait);
        cut.WaitForAssertion(() => Assert.Equal("starting", cut.Find("[data-testid=model-header-state]").GetAttribute("data-state")), Wait);
        Assert.Equal("false", cut.Find("[data-testid=ask-start-dialog]").GetAttribute("data-open"));
        Assert.Contains(toasts.Entries, e => e.Outcome.Text == "Start sent. Alpha-9B is loading.");
    }

    [Fact]
    public void Header_Start_RefusedForMemory_AsksBeforeForcing_ThenForces()
    {
        var runtime = new FakeModelRuntime { RefuseUnlessForce = true };
        var running = new ModelDefinition { Id = "beta", ServedName = "Beta-40B", ModelPath = "b", MemoryBudgetGiB = 48 };
        var stopped = new ModelDefinition { Id = "gamma", ServedName = "Gamma-2B", ModelPath = "g", MemoryBudgetGiB = 4 };
        runtime.SetStatus(new ModelStatus("beta", ModelState.Ready));
        using var ctx = MakeContext(runtime, Alpha, running, stopped);
        ctx.Services.AddSingleton<IMemoryProbe>(new FakeMemoryProbe(new MemorySnapshot(128, 20)));
        var cut = ctx.Render<ModelHeader>(p => p.Add(x => x.ModelId, "alpha").Add(x => x.Current, "overview"));

        cut.Find("[data-testid=header-start]").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=ask-start-dialog-confirm]")), Wait);
        Assert.Equal("Start", cut.Find("[data-testid=ask-start-dialog-confirm]").TextContent.Trim());
        cut.Find("[data-testid=ask-start-dialog-confirm]").Click();

        // The plain start went through admission and was refused: nothing forced yet, the same dialog asks first.
        cut.WaitForAssertion(() => Assert.Contains("Does not fit.", cut.Find("[data-testid=ask-start-numbers]").TextContent, StringComparison.Ordinal), Wait);
        Assert.Equal("true", cut.Find("[data-testid=ask-start-dialog]").GetAttribute("data-open"));
        Assert.Contains("needs 24.0 GiB", cut.Find("[data-testid=ask-start-numbers]").TextContent, StringComparison.Ordinal);
        Assert.Contains("12.0 GiB is free after the 8.0 GiB reserve", NormalizeSpace(cut.Find("[data-testid=ask-start-numbers]").TextContent), StringComparison.Ordinal);
        Assert.Equal([("alpha", false)], runtime.StartCalls);
        // What would make room: the model that runs on the same node, with the budget its stop frees. A stopped one frees nothing.
        var room = Assert.Single(cut.FindAll("[data-testid=ask-start-room] tbody tr"));
        Assert.Equal("Stop Beta-40B 48.0 GiB", NormalizeSpace(room.TextContent));
        Assert.Equal("models/beta/overview", room.QuerySelector("a")!.GetAttribute("href"));
        var anyway = cut.Find("[data-testid=ask-start-dialog-confirm]");
        Assert.Equal("Start anyway", anyway.TextContent.Trim());
        Assert.Contains("c-btn--confirm-danger", anyway.ClassList);

        anyway.Click();

        cut.WaitForAssertion(() => Assert.Equal([("alpha", false), ("alpha", true)], runtime.StartCalls), Wait);
        cut.WaitForAssertion(() => Assert.Equal("starting", cut.Find("[data-testid=model-header-state]").GetAttribute("data-state")), Wait);
    }

    [Fact]
    public void Header_Stop_AsksFirst_ThenStopsTheModel_AndStaysOnThePage()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Ready));
        using var ctx = MakeContext(runtime, Alpha);
        ctx.Services.AddSingleton<IRouterStats>(new FakeRouterStats([new RouterModelStats("Alpha-9B", 10, 0, 2)]));
        var toasts = new Toasts();
        ctx.Services.AddSingleton(toasts);
        var nav = ctx.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();
        string before = nav.Uri;
        var cut = ctx.Render<ModelHeader>(p => p.Add(x => x.ModelId, "alpha").Add(x => x.Current, "settings"));

        cut.Find("[data-testid=header-stop]").Click();

        cut.WaitForAssertion(() => Assert.Equal("true", cut.Find("[data-testid=ask-stop-dialog]").GetAttribute("data-open")), Wait);
        Assert.Empty(runtime.StopCalls);
        Assert.Equal("2 requests are in flight now.", cut.Find("[data-testid=ask-stop-inflight]").TextContent);
        string facts = NormalizeSpace(cut.Find("[data-testid=ask-stop-facts]").TextContent);
        Assert.Contains("Frees 24.0 GiB (its budget)", facts, StringComparison.Ordinal);
        Assert.Contains("Start again not measured yet for this model", facts, StringComparison.Ordinal);
        Assert.Contains("On demand Off: it will not start by itself", facts, StringComparison.Ordinal);
        Assert.Equal("Keep it running", cut.Find("[data-testid=ask-stop-dialog-cancel]").TextContent.Trim());

        cut.Find("[data-testid=ask-stop-dialog-confirm]").Click();

        cut.WaitForAssertion(() => Assert.Equal(["alpha"], runtime.StopCalls), Wait);
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=header-start]")), Wait);
        Assert.Contains(toasts.Entries, e => e.Outcome.Text == "Alpha-9B stopped. Its 24.0 GiB budget is free again.");
        Assert.Equal(before, nav.Uri); // changes.md 2.15: the outcome is reported where the user is
    }

    [Fact]
    public void Header_Stop_Refused_IsAStateOfTheDialog_InPlainWords_AndStaysInTheHeader()
    {
        var runtime = new FakeModelRuntime { Failure = new HttpRequestException("Connection refused (10.0.0.7:7443)") };
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Ready));
        using var ctx = MakeContext(runtime, Alpha);
        var cut = ctx.Render<ModelHeader>(p => p.Add(x => x.ModelId, "alpha").Add(x => x.Current, "overview"));

        cut.Find("[data-testid=header-stop]").Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=ask-stop-dialog-confirm]")), Wait);
        cut.Find("[data-testid=ask-stop-dialog-confirm]").Click();

        const string words = "Couldn't stop Alpha-9B: its node did not answer. Check the node under Operate, then try again.";
        cut.WaitForAssertion(() => Assert.Equal(words, cut.Find("[data-testid=ask-refusal]").TextContent.Trim()), Wait);
        Assert.Equal("true", cut.Find("[data-testid=ask-stop-dialog]").GetAttribute("data-open"));
        Assert.Equal("alert", cut.Find("[data-testid=model-header-error]").GetAttribute("role"));
        Assert.StartsWith(words, cut.Find("[data-testid=model-header-error]").TextContent.Trim(), StringComparison.Ordinal);
        Assert.DoesNotContain("Connection refused", cut.Markup, StringComparison.Ordinal);

        cut.Find("[data-testid=model-header-error-dismiss]").Click();
        Assert.Empty(cut.FindAll("[data-testid=model-header-error]"));
    }

    [Fact]
    public void Header_Starting_ShowsTheElapsedTimerInPlace()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Starting, Since: DateTimeOffset.UtcNow.AddSeconds(-95)));
        using var ctx = MakeContext(runtime, Alpha);

        var cut = ctx.Render<ModelHeader>(p => p.Add(x => x.ModelId, "alpha").Add(x => x.Current, "overview"));

        // Option C's running clock (KIT rule 11): "1:35".
        Assert.StartsWith("1:3", cut.Find("[data-testid=model-header-state-elapsed]").TextContent, StringComparison.Ordinal);
        Assert.NotNull(cut.Find("[data-testid=header-stop]"));
        Assert.Equal("Chat opens once the model is Ready", cut.Find("[data-testid=header-chat-disabled-why]").TextContent);
    }

    [Fact]
    public void Header_ModelAMoveHolds_TurnsStartOff_WithTheReason_AndAnnouncesNoDialog()
    {
        using var ctx = MakeContext(new FakeModelRuntime(), Alpha);
        ctx.Services.AddSingleton<IOwnershipStore>(new DashboardGroupingTests.OneRecordStore(DashboardGroupingTests.Holder(OwnershipKind.Move, "alpha")));

        var cut = ctx.Render<ModelHeader>(p => p.Add(x => x.ModelId, "alpha").Add(x => x.Current, "overview"));

        var start = cut.Find("[data-testid=header-start]");
        Assert.True(start.HasAttribute("disabled"));
        Assert.False(start.HasAttribute("aria-haspopup")); // a button that is off opens nothing
        Assert.Equal("A move holds it", cut.Find("[data-testid=header-start-why]").TextContent);
        Assert.Equal("Moving", cut.Find("[data-testid=model-header-held]").TextContent.Trim()); // this record names no target node
        Assert.Equal("Delete: a move holds it", cut.Find("[data-testid=header-menu-delete-off]").TextContent.Trim());
    }

    [Fact]
    public void Header_RunningModelAMoveHolds_RestartAndStopAreOff_EachWithItsOwnVisibleReason()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Ready));
        using var ctx = MakeContext(runtime, Alpha);
        ctx.Services.AddSingleton<IOwnershipStore>(new DashboardGroupingTests.OneRecordStore(DashboardGroupingTests.Holder(OwnershipKind.Move, "alpha")));

        var cut = ctx.Render<ModelHeader>(p => p.Add(x => x.ModelId, "alpha").Add(x => x.Current, "overview"));

        foreach (string id in new[] { "header-restart", "header-stop" })
        {
            var button = cut.Find($"[data-testid={id}]");
            Assert.True(button.HasAttribute("disabled"));
            var why = cut.Find($"[data-testid={id}-why]");
            Assert.Equal("A move holds it", why.TextContent);
            Assert.Equal(why.Id, button.GetAttribute("aria-describedby"));
        }

        Assert.NotNull(cut.Find("[data-testid=header-chat]")); // it still serves, so Chat stays on
    }

    [Fact]
    public void Header_ModelOnNoNode_SaysNotPlaced_TurnsStartOffWithTheReason_AndLinksToPlacement()
    {
        using var ctx = MakeContext(new FakeModelRuntime(), Alpha); // Alpha has no placement
        ctx.Services.AddSingleton<INodeRegistry>(new ListOnlyNodeRegistry(
            ListOnlyNodeRegistry.Node("node-a") with { DisplayName = "node-a", Approved = true },
            ListOnlyNodeRegistry.Node("node-b") with { DisplayName = "node-b", Approved = true }));

        var cut = ctx.Render<ModelHeader>(p => p.Add(x => x.ModelId, "alpha").Add(x => x.Current, "overview"));

        cut.WaitForAssertion(() => Assert.Equal("Not placed", cut.Find("[data-testid=model-header-unplaced]").TextContent.Trim()), Wait);
        Assert.Equal("on no node, so it cannot start", cut.Find("[data-testid=model-header-stamp]").TextContent);
        Assert.True(cut.Find("[data-testid=header-start]").HasAttribute("disabled"));
        Assert.Equal("Place it on a node to start it", cut.Find("[data-testid=header-start-why]").TextContent);
        Assert.Equal("models/alpha/overview#placement", cut.Find("[data-testid=header-place]").GetAttribute("href")); // the Overview's Placement card has Place
        Assert.Equal("nodeNot placed", cut.Find("[data-testid=model-header-node]").TextContent.Trim());
    }

    [Fact]
    public void Header_QueuedStart_SaysWhatItWaitsFor_AndIsCancelledOnThePage()
    {
        var alpha = new ModelDefinition { Id = "alpha", ServedName = "Alpha-9B", ModelPath = "a", MemoryBudgetGiB = 24, Placement = new ModelPlacement("node-a") };
        var beta = new ModelDefinition { Id = "beta", ServedName = "Beta-4B", ModelPath = "b", MemoryBudgetGiB = 8, Placement = new ModelPlacement("node-a") };
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("beta", ModelState.Starting, Since: DateTimeOffset.UtcNow));
        using var ctx = MakeContext(runtime, alpha, beta);
        using var host = new HostBuilder().Build();
        ctx.Services.AddSingleton(sp => new ModelStartService(sp.GetRequiredService<IModelRegistry>(), runtime,
            host.Services.GetRequiredService<IHostApplicationLifetime>()));
        var cut = ctx.Render<ModelHeader>(p => p.Add(x => x.ModelId, "alpha").Add(x => x.Current, "logs"));
        cut.FindComponent<ModelLifecycle>().Instance.AnswerWait = TimeSpan.FromMilliseconds(50);

        cut.Find("[data-testid=header-start]").Click();
        cut.WaitForAssertion(() => Assert.Equal("Queue start", cut.Find("[data-testid=ask-start-dialog-confirm]").TextContent.Trim()), Wait);
        cut.Find("[data-testid=ask-start-dialog-confirm]").Click();

        cut.WaitForAssertion(() => Assert.Equal("Start queued", cut.Find("[data-testid=model-header-queued]").TextContent.Trim()), Wait);
        Assert.Equal("waits for Beta-4B", cut.Find("[data-testid=model-header-stamp]").TextContent);
        Assert.True(cut.Find("[data-testid=header-start]").HasAttribute("disabled"));
        Assert.Equal("Starts when Beta-4B is Ready", cut.Find("[data-testid=header-start-why]").TextContent);

        cut.Find("[data-testid=header-cancel-start]").Click();

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=model-header-queued]")), Wait);
        cut.WaitForAssertion(() => Assert.False(cut.Find("[data-testid=header-start]").HasAttribute("disabled")), Wait); // once the queue let it go
        Assert.Empty(runtime.StartCalls);
    }

    [Fact]
    public void Header_Stopping_TurnsStartOff_WithTheReason()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Stopping, Since: DateTimeOffset.UtcNow.AddSeconds(-12)));
        using var ctx = MakeContext(runtime, Alpha);

        var cut = ctx.Render<ModelHeader>(p => p.Add(x => x.ModelId, "alpha").Add(x => x.Current, "overview"));

        Assert.True(cut.Find("[data-testid=header-stopping]").HasAttribute("disabled"));
        Assert.Equal("Stopping: wait until it reads Stopped", cut.Find("[data-testid=header-stopping-why]").TextContent);
        Assert.Equal("releasing 24.0 GiB", cut.Find("[data-testid=model-header-stamp]").TextContent);
        Assert.Equal("Delete: stop the model first", cut.Find("[data-testid=header-menu-delete-off]").TextContent.Trim());
    }

    [Fact]
    public void Header_Switcher_ListsEveryModelByState_AndKeepsThePage()
    {
        var beta = Alpha with { Id = "beta", ServedName = "Beta-4B", MemoryBudgetGiB = 6 };
        var gamma = Alpha with { Id = "gamma", ServedName = "Gamma-30B" };
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Ready));
        runtime.SetStatus(new ModelStatus("beta", ModelState.Failed, Error: "boom"));
        runtime.SetStatus(new ModelStatus("gamma", ModelState.Stopped));
        using var ctx = MakeContext(runtime, Alpha, beta, gamma);

        var cut = ctx.Render<ModelHeader>(p => p.Add(x => x.ModelId, "alpha").Add(x => x.Current, "logs"));

        var trigger = cut.Find("h1[data-testid=page-title] > button[data-testid=model-switch]");
        Assert.Equal("menu", trigger.GetAttribute("aria-haspopup"));
        Assert.Equal("model-switch", trigger.GetAttribute("popovertarget"));
        Assert.True(trigger.HasAttribute("data-row-menu-trigger"));
        var menu = cut.Find("#model-switch[popover][data-row-menu]");
        Assert.Equal(["Needs attention · 1", "Running · 1", "Stopped · 1", "Models"], menu.QuerySelectorAll(".c-grp").Select(g => g.TextContent).ToArray());
        Assert.Equal(["model-switch-beta", "model-switch-alpha", "model-switch-gamma"],
            menu.QuerySelectorAll("a[data-testid^=model-switch-]:not([data-testid=model-switch-add])").Select(a => a.GetAttribute("data-testid")!).ToArray());
        Assert.Equal("true", cut.Find("[data-testid=model-switch-alpha]").GetAttribute("aria-current"));
        Assert.Null(cut.Find("[data-testid=model-switch-beta]").GetAttribute("aria-current"));
        Assert.Equal("models/beta/logs", cut.Find("[data-testid=model-switch-beta]").GetAttribute("href")); // the same page of the other model
        Assert.Contains("vLLM · 6.0 GiB", cut.Find("[data-testid=model-switch-beta]").TextContent, StringComparison.Ordinal);
        Assert.All(menu.QuerySelectorAll("a"), a => Assert.Equal("menuitem", a.GetAttribute("role")));
        Assert.Equal("models", cut.Find("[data-testid=model-header-back]").GetAttribute("href"));
        Assert.Equal("All models", cut.Find("[data-testid=model-header-back]").TextContent.Trim());
        Assert.Equal("models/new", cut.Find("[data-testid=model-switch-add]").GetAttribute("href"));
    }

    [Fact]
    public void Header_RunningModel_Menu_OffersTheReadout_AndSaysWhyDeleteIsOff()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Ready));
        using var ctx = MakeContext(runtime, Alpha);

        var cut = ctx.Render<ModelHeader>(p => p.Add(x => x.ModelId, "alpha").Add(x => x.Current, "overview"));

        Assert.Equal("More actions for Alpha-9B", cut.Find("[data-testid=header-menu]").GetAttribute("aria-label"));
        Assert.Equal("./?model=alpha", cut.Find("[data-testid=header-menu-readout]").GetAttribute("href"));
        Assert.Equal("access", cut.Find("[data-testid=header-menu-connect]").GetAttribute("href"));
        Assert.Equal("Delete: stop the model first", cut.Find("[data-testid=header-menu-delete-off]").TextContent.Trim());
        Assert.Empty(cut.FindAll("[data-testid=header-menu-delete]"));
        Assert.Empty(cut.FindAll("[data-testid=header-menu-move]")); // one node: nowhere to move to
    }

    [Fact]
    public async Task Header_Delete_FromTheMenu_Asks_Deletes_AndLandsOnModels()
    {
        var registry = new FakeModelRegistry([Alpha]);
        using var ctx = new Bunit.BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelRegistry>(registry);
        ctx.Services.AddSingleton<IModelRuntime>(new FakeModelRuntime());
        var nav = ctx.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();
        var cut = ctx.Render<ModelHeader>(p => p.Add(x => x.ModelId, "alpha").Add(x => x.Current, "settings"));

        cut.Find("[data-testid=header-menu-delete]").Click();

        cut.WaitForAssertion(() => Assert.Equal("true", cut.Find("[data-testid=ask-delete-dialog]").GetAttribute("data-open")), Wait);
        Assert.Contains("/models/Alpha-9B", cut.Find("[data-testid=ask-delete-dialog]").TextContent, StringComparison.Ordinal);
        Assert.Contains("404", cut.Find("[data-testid=ask-delete-dialog]").TextContent, StringComparison.Ordinal);
        Assert.Contains("c-btn--confirm-danger", cut.Find("[data-testid=ask-delete-dialog-confirm]").ClassList);

        cut.Find("[data-testid=ask-delete-dialog-confirm]").Click();

        cut.WaitForAssertion(() => Assert.EndsWith("/models", nav.Uri, StringComparison.Ordinal), Wait);
        Assert.Empty(await registry.ListAsync(Xunit.TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Header_RestartPending_ShowsHowManySettingsWait_AndApplyOpensTheDialog()
    {
        var running = Alpha with { MaxNumSeqs = 4 };
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Ready, RestartPending: true));
        using var ctx = MakeContext(runtime, Alpha);
        ctx.Services.AddSingleton<MirbadLLM.Orchestration.IModelLauncher>(new FakeCluster().Running(running)); // the container runs the old setting
        var cut = ctx.Render<ModelHeader>(p => p.Add(x => x.ModelId, "alpha").Add(x => x.Current, "overview"));

        Assert.Contains("Restart pending", cut.Find("[data-testid=model-header-restart-pending]").TextContent, StringComparison.Ordinal);
        Assert.Equal("1 saved setting waits", cut.Find("[data-testid=model-header-stamp]").TextContent);
        var apply = cut.Find("[data-testid=model-header-apply]");
        Assert.Equal("dialog", apply.GetAttribute("aria-haspopup"));
        Assert.Empty(cut.FindAll("[data-testid=ask-apply-dialog]")); // mounted on first use: Settings has its own Apply dialog

        apply.Click();

        cut.WaitForAssertion(() => Assert.Equal("true", cut.Find("[data-testid=ask-apply-dialog]").GetAttribute("data-open")), Wait);
        Assert.Single(cut.FindAll("[data-testid=apply-changes] tbody tr"));
    }

    [Fact]
    public void Header_Restart_OpensTheRestartDialog_AndReportsOnThePage()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Ready));
        using var ctx = MakeContext(runtime, Alpha);
        var toasts = new Toasts();
        ctx.Services.AddSingleton(toasts);
        var cut = ctx.Render<ModelHeader>(p => p.Add(x => x.ModelId, "alpha").Add(x => x.Current, "benchmark"));

        cut.Find("[data-testid=header-restart]").Click();

        cut.WaitForAssertion(() => Assert.Equal("true", cut.Find("[data-testid=ask-restart-dialog]").GetAttribute("data-open")), Wait);
        Assert.Equal("Restart Alpha-9B?", cut.Find("[data-testid=ask-restart-dialog] h2").TextContent);
        Assert.Equal("Cancel", cut.Find("[data-testid=ask-restart-dialog-cancel]").TextContent.Trim());
        Assert.Contains("503", cut.Find("[data-testid=apply-estimate]").TextContent, StringComparison.Ordinal);

        cut.Find("[data-testid=ask-restart-dialog-confirm]").Click();

        cut.WaitForAssertion(() => Assert.Equal("false", cut.Find("[data-testid=ask-restart-dialog]").GetAttribute("data-open")), Wait);
        Assert.Contains(toasts.Entries, e => e.Outcome.Text == "Restart sent. Alpha-9B is loading with its saved settings.");
        Assert.Equal(["alpha"], runtime.StopCalls); // the runtime's restart is a stop, then a start
        Assert.Single(runtime.StartCalls);
    }

    private static string NormalizeSpace(string text) => System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " ").Trim();

    [Fact]
    public void Header_ReportsTheStateToThePage()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Failed, Error: "boom"));
        using var ctx = MakeContext(runtime, Alpha);
        ModelStatus? seen = null;

        ctx.Render<ModelHeader>(p => p.Add(x => x.ModelId, "alpha").Add(x => x.Current, "overview")
            .Add(x => x.StatusChanged, (ModelStatus s) => seen = s));

        Assert.Equal(ModelState.Failed, seen?.State);
    }

    [Fact]
    public void Overview_FailedModel_ShowsCauseAndLogLink_AndNoLiveNumbers()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Failed, Error: "CUDA out of memory while loading weights"));
        using var ctx = MakeContext(runtime, Alpha);

        var cut = ctx.Render<ModelOverview>(p => p.Add(x => x.Id, "alpha"));

        cut.WaitForAssertion(() => Assert.Contains("CUDA out of memory", cut.Find("[data-testid=overview-failure]").TextContent, StringComparison.Ordinal), Wait);
        Assert.Equal("models/alpha/logs", cut.Find("[data-testid=overview-failure-logs]").GetAttribute("href"));
        // The failed form has no Live card: a failed model has no live figure to show.
        Assert.Empty(cut.FindAll("[data-testid=overview-tok-s]"));
        Assert.Empty(cut.FindAll("[data-testid=overview-kv]"));
        Assert.Equal("Alpha-9B", cut.Find("[data-testid=overview-served-name]").TextContent);
        Assert.Contains("32,768", cut.Find("[data-testid=overview-context]").TextContent, StringComparison.Ordinal);
        Assert.NotNull(cut.Find("[data-testid=overview-benchmark-empty]"));
        Assert.Equal("page", cut.Find("[data-testid=model-tab-overview]").GetAttribute("aria-current"));
    }

    [Theory]
    [InlineData(RuntimeKind.Vllm, "50")]
    [InlineData(RuntimeKind.LlamaCpp, "—")]
    public void Overview_ReadyModel_ShowsLiveNumbers_KvCacheOnlyForVllm(RuntimeKind kind, string expectedKv)
    {
        var model = Alpha with { Runtime = kind };
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new ModelStatus("alpha", ModelState.Ready));
        using var ctx = MakeContext(runtime, model);
        ctx.Services.AddSingleton<IMetricsHistory>(new FakeMetricsHistory
        {
            LatestKpis = new Dictionary<string, ModelKpis>
            {
                ["alpha"] = new(new ModelMetrics(3, 1, 0.5, 42.5, 900), 12, null, null, null, null, null, null, 0, new Dictionary<string, double>(), 0),
            },
        });

        var cut = ctx.Render<ModelOverview>(p => p.Add(x => x.Id, "alpha"));

        cut.WaitForAssertion(() => Assert.Equal("42.5", cut.Find("[data-testid=overview-tok-s-value]").TextContent), Wait);
        Assert.Equal("3 / 1", cut.Find("[data-testid=overview-running-waiting-value]").TextContent);
        Assert.Equal(expectedKv, cut.Find("[data-testid=overview-kv-value]").TextContent); // its unit is "% in use"
        Assert.Contains(kind == RuntimeKind.LlamaCpp ? "llama.cpp" : "vLLM", cut.Find("[data-testid=overview-runtime]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Overview_UnknownModel_ShowsNotFound()
    {
        using var ctx = MakeContext(new FakeModelRuntime());

        var cut = ctx.Render<ModelOverview>(p => p.Add(x => x.Id, "ghost"));

        Assert.NotNull(cut.Find("[data-testid=overview-not-found]"));
        Assert.Empty(cut.FindAll("[data-testid=model-header]"));
    }
}
