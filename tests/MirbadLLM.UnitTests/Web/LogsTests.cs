using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Threading.Channels;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>bUnit tests for a model's log (option C, redesign changes.md 2.28 to 2.31; review MO-22, D-09): what the
/// page says about its source, a stream that is lost, ends or stays silent, Pause, the find box, the level filter,
/// Wrap, Timestamps, Download, Jump to end, and what it asks of the node.</summary>
public sealed class LogsTests
{
    private const string PaneModule = "./Components/Pages/Logs.razor.js";
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan[] Never = [TimeSpan.FromMinutes(10)];

    /// <summary>A runtime whose log streams the test writes: each request of the page gets the next prepared stream,
    /// or an open one with no line.</summary>
    private sealed class StreamRuntime : IModelRuntime
    {
        private readonly Lock _gate = new();
        private readonly Queue<Channel<string>> _prepared = new();
        private readonly List<Channel<string>> _opened = [];
        private int _closed;

        public ModelState State { get; set; } = ModelState.Ready;

        public List<(string Id, int Tail, bool Follow)> Requests { get; } = [];

        public int Opened
        {
            get
            {
                lock (_gate)
                {
                    return _opened.Count;
                }
            }
        }

        /// <summary>Streams the page no longer reads (it cancelled them, or they ended).</summary>
        public int Closed => Volatile.Read(ref _closed);

        public Channel<string> Prepare(params string[] lines)
        {
            var channel = Channel.CreateUnbounded<string>();
            foreach (string line in lines)
            {
                channel.Writer.TryWrite(line);
            }

            lock (_gate)
            {
                _prepared.Enqueue(channel);
            }

            return channel;
        }

        /// <summary>The stream of the page's n-th request, counted from 0.</summary>
        public Channel<string> Stream(int n)
        {
            lock (_gate)
            {
                return _opened[n];
            }
        }

        public async IAsyncEnumerable<string> StreamLogsAsync(string id, int tail = 200, bool follow = true, [EnumeratorCancellation] CancellationToken ct = default)
        {
            Channel<string> channel;
            lock (_gate)
            {
                channel = _prepared.Count > 0 ? _prepared.Dequeue() : Channel.CreateUnbounded<string>();
                _opened.Add(channel);
                Requests.Add((id, tail, follow));
            }

            try
            {
                await foreach (string line in channel.Reader.ReadAllAsync(ct))
                {
                    yield return line;
                }
            }
            finally
            {
                Interlocked.Increment(ref _closed);
            }
        }

        public Task<IReadOnlyList<ModelStatus>> ListStatusAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<ModelStatus>>([new ModelStatus("alpha", State)]);

        public Task<ModelStatus> GetStatusAsync(string id, CancellationToken ct = default) => Task.FromResult(new ModelStatus(id, State));

        public Task<ModelStatus> StartAsync(string id, bool force = false, CancellationToken ct = default) => throw new NotSupportedException();

        public Task StopAsync(string id, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private static readonly ModelDefinition Alpha = new()
    {
        Id = "alpha", ServedName = "Alpha-9B", ModelPath = "p", Runtime = RuntimeKind.LlamaCpp, Placement = new ModelPlacement("pc"),
    };

    /// <summary>The page's services. The pane's script answers "at the end", as a pane that follows does.</summary>
    private static BunitContext Context(StreamRuntime runtime, out BunitJSModuleInterop pane, ModelDefinition? model = null)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        pane = ctx.JSInterop.SetupModule(PaneModule);
        pane.Mode = JSRuntimeMode.Loose;
        pane.Setup<bool>("sync", _ => true).SetResult(true);
        pane.Setup<bool>("showMatch", _ => true).SetResult(false);
        ctx.Services.AddSingleton<IModelRegistry>(new FakeModelRegistry([model ?? Alpha]));
        ctx.Services.AddSingleton<IModelRuntime>(runtime);
        ctx.Services.AddScoped<Toasts>();
        return ctx;
    }

    private static IRenderedComponent<Logs> Render(BunitContext ctx, TimeSpan? quietAfter = null, IReadOnlyList<TimeSpan>? retryDelays = null) =>
        ctx.Render<Logs>(p => p.Add(x => x.Id, "alpha")
            .Add(x => x.QuietAfter, quietAfter ?? TimeSpan.FromMinutes(10))
            .Add(x => x.RetryDelays, retryDelays ?? Never));

    /// <summary>The element's text as a reader sees it: the text of its parts, one space between them.</summary>
    private static string Words(IElement element) =>
        string.Join(' ', element.Descendants<IText>().SelectMany(t => t.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));

    private static string Lines(IRenderedComponent<Logs> cut) => cut.Find("[data-testid=log-container] pre").TextContent;

    private static void WaitForLines(IRenderedComponent<Logs> cut, string expected) =>
        cut.WaitForAssertion(() => Assert.Equal(expected, cut.FindAll("[data-testid=log-container] pre").Select(p => p.TextContent).SingleOrDefault()), Wait);

    // The page renders by itself (a batch of lines, its 100 ms tick), so a press is sent and waited for (BunitDispatch).
    private static void Type(IRenderedComponent<Logs> cut, string text) =>
        cut.Find("[data-testid=log-find]").InputAsync(new ChangeEventArgs { Value = text }).WaitAsync(Wait).GetAwaiter().GetResult();

    private static void Enter(IRenderedComponent<Logs> cut, bool shift = false) =>
        cut.Find("[data-testid=log-find]").KeyDownAsync(new KeyboardEventArgs { Key = "Enter", ShiftKey = shift }).WaitAsync(Wait).GetAwaiter().GetResult();

    /// <summary>What the page told the pane's script: stay at the end, or only say where the view stands.</summary>
    private static bool Follows(JSRuntimeInvocation sync) => (bool)sync.Arguments[1]!;

    /// <summary>The reason printed beside a control that is off.</summary>
    private static string WhyOff(IRenderedComponent<Logs> cut, string testId)
    {
        var control = cut.Find($"[data-testid={testId}]");
        Assert.True(control.HasAttribute("disabled"));
        return cut.Find($"#{control.GetAttribute("aria-describedby")}").TextContent;
    }

    // ---- the page and its source ----

    [Fact]
    public void ThePage_IsTheModelsHeaderAndOneLogPane_AndSaysWhatItReadsInTheRuntimesAndTheNodesName()
    {
        // changes.md 2.30: "The last 200 lines of ss-<id>" and "container log" assumed a container.
        var runtime = new StreamRuntime();
        runtime.Prepare("INFO starting", "INFO loading weights", "INFO ready");
        using var ctx = Context(runtime, out _);

        var cut = Render(ctx);

        WaitForLines(cut, "INFO starting\nINFO loading weights\nINFO ready\n");
        Assert.Equal([("alpha", 200, true)], runtime.Requests);
        Assert.Equal("page", cut.Find("[data-testid=model-tab-logs]").GetAttribute("aria-current"));
        Assert.Equal(["Alpha-9B"], cut.FindAll("h1").Select(h => h.TextContent.Trim()).ToArray()); // the header's, and no second one
        var pane = cut.Find("[data-testid=log-container]");
        Assert.Equal("log", pane.GetAttribute("role"));
        Assert.Equal("0", pane.GetAttribute("tabindex"));
        Assert.Equal("Log of Alpha-9B", pane.GetAttribute("aria-label"));
        Assert.Equal("The last 200 lines of the llama.cpp output on pc, then live · 3 lines (the oldest are dropped past 2,000)", Words(cut.Find("[data-testid=log-source]")));
        Assert.Equal("3 lines (the oldest are dropped past 2,000)", Words(cut.Find("[data-testid=log-count]")));
        Assert.Equal("All · 3", Words(cut.Find("[data-testid=log-level-all]")));
        string text = cut.Find("[data-testid=logs]").TextContent; // what a reader sees
        Assert.DoesNotContain("container", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("ss-alpha", text, StringComparison.Ordinal);
    }

    [Fact]
    public void AModelWithNoNode_IsNamedByItsRuntimeAlone_AndOneLineIsOneLine()
    {
        var runtime = new StreamRuntime();
        runtime.Prepare("only");
        using var ctx = Context(runtime, out _, new ModelDefinition { Id = "alpha", ServedName = "Alpha-9B", ModelPath = "p" });

        var cut = Render(ctx);

        WaitForLines(cut, "only\n");
        Assert.Equal("The last 200 lines of the vLLM output, then live · 1 line (the oldest are dropped past 2,000)", Words(cut.Find("[data-testid=log-source]")));
    }

    [Fact]
    public void AnUnknownModel_IsSaidSoWithTheWayToModels_AndNothingIsAskedOfANode()
    {
        var runtime = new StreamRuntime();
        using var ctx = Context(runtime, out _, new ModelDefinition { Id = "other", ServedName = "Other", ModelPath = "p" });

        var cut = ctx.Render<Logs>(p => p.Add(x => x.Id, "ghost"));

        Assert.Equal("No model called \"ghost\" It may have been deleted. Pick a model from the list to see its log. Go to Models", Words(cut.Find("[data-testid=logs-not-found]")));
        var next = cut.Find("[data-testid=logs-not-found] a");
        Assert.Equal("models", next.GetAttribute("href"));
        Assert.Contains("c-btn--primary", next.ClassList);
        Assert.Equal(["Logs"], cut.FindAll("h1").Select(h => h.TextContent.Trim()).ToArray());
        Assert.Empty(cut.FindAll("[data-testid=log-container], [data-testid=model-header]"));
        Assert.Equal(0, runtime.Opened);
    }

    [Fact]
    public void ThePage_KeepsTheNewest2000Lines()
    {
        var runtime = new StreamRuntime();
        runtime.Prepare([.. Enumerable.Range(1, 2050).Select(n => $"line {n}")]);
        using var ctx = Context(runtime, out _);

        var cut = Render(ctx);

        cut.WaitForAssertion(() => Assert.Equal("2,000 lines (the oldest are dropped past 2,000)", Words(cut.Find("[data-testid=log-count]"))), Wait);
        Assert.StartsWith("line 51\nline 52\n", Lines(cut), StringComparison.Ordinal);
        Assert.EndsWith("line 2050\n", Lines(cut), StringComparison.Ordinal);
        Assert.Equal("All · 2,000", Words(cut.Find("[data-testid=log-level-all]")));
    }

    [Fact]
    public async Task LeavingThePage_ClosesItsStream()
    {
        var runtime = new StreamRuntime();
        runtime.Prepare("INFO a");
        await using var ctx = Context(runtime, out _);
        var cut = Render(ctx);
        WaitForLines(cut, "INFO a\n");

        // bUnit queues the removal on the renderer's dispatcher and clears its list of roots at once; while the page's
        // 100 ms tick holds the dispatcher, the queued removal finds no root and the page is never disposed. Asked from
        // the dispatcher itself, the removal runs before the list is cleared.
        await ctx.Renderer.Dispatcher.InvokeAsync(ctx.DisposeComponentsAsync);

        Assert.True(cut.IsDisposed);
        Assert.Equal(1, runtime.Opened);
        // The reader ends on its own task once the page cancels it, which can be just after disposal returns.
        Assert.True(SpinWait.SpinUntil(() => runtime.Closed == 1, Wait), $"closed {runtime.Closed} of 1 stream");
    }

    // ---- a stream that is lost, ends, or stays silent (changes.md 2.28, review D-09) ----

    [Fact]
    public void ALostStream_IsSaidAboveTheKeptLines_WithTheCauseInPlainWords_AndReconnectJoinsTheLog()
    {
        // Only cancellation was caught: a dead stream stayed on "Waiting for output…" or stopped without a word.
        var runtime = new StreamRuntime();
        var first = runtime.Prepare("INFO a", "INFO b");
        using var ctx = Context(runtime, out _);
        var cut = Render(ctx, retryDelays: [TimeSpan.FromSeconds(600)]);
        WaitForLines(cut, "INFO a\nINFO b\n");
        Assert.Empty(cut.FindAll("[data-testid=log-lost]"));

        first.Writer.Complete(new IOException("secret socket text 10.0.0.7:9443"));

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-testid=log-lost]")), Wait);
        var lost = cut.Find("[data-testid=log-lost]");
        Assert.Equal("alert", lost.GetAttribute("role"));
        Assert.Matches(@"^Log stream lost at \d\d:\d\d:\d\d UTC: pc did not answer$", lost.QuerySelector(".c-ct")!.TextContent);
        Assert.Equal(
            "The lines below are kept; nothing newer is shown. The model's state in the header comes from another reading and is still current. The page asks again in 600 s.",
            Words(lost.QuerySelector(".c-why")!));
        Assert.Equal(ObjectLinks.Node("pc"), lost.QuerySelector("a")!.GetAttribute("href"));
        Assert.Equal("Open pc", Words(lost.QuerySelector("a")!));
        Assert.DoesNotContain("secret socket", cut.Markup, StringComparison.Ordinal); // never the exception's text
        Assert.Equal("INFO a\nINFO b\n", Lines(cut));
        Assert.Equal("no stream", WhyOff(cut, "log-pause"));
        Assert.Equal("no stream", WhyOff(cut, "log-follow"));
        Assert.Equal("false", cut.Find("[data-testid=log-follow]").GetAttribute("aria-checked"));

        cut.ClickAt("[data-testid=log-reconnect]");

        cut.WaitForAssertion(() => Assert.Equal(2, runtime.Opened), Wait);
        runtime.Stream(1).Writer.TryWrite("INFO b");
        runtime.Stream(1).Writer.TryWrite("INFO c");
        cut.WaitForAssertion(() => Assert.EndsWith("INFO b\nINFO c\n", Lines(cut), StringComparison.Ordinal), Wait);
        Assert.Empty(cut.FindAll("[data-testid=log-lost]")); // a line arrived: the stream is back
        // The node sends its last lines again, so the page marks where it joined; its own line is not a line of the runtime.
        Assert.Matches(@"^INFO a\nINFO b\n… reconnected at \d\d:\d\d:\d\d UTC: the last 200 lines the node has now follow, so lines from before the break may repeat\nINFO b\nINFO c\n$", Lines(cut));
        Assert.Equal("4 lines (the oldest are dropped past 2,000)", Words(cut.Find("[data-testid=log-count]")));
        Assert.False(cut.Find("[data-testid=log-pause]").HasAttribute("disabled"));
    }

    [Fact]
    public void ALostStream_IsAskedForAgainByThePage_WhichSaysHowOften_UntilItHolds()
    {
        var runtime = new StreamRuntime();
        runtime.Prepare().Writer.Complete(new InvalidOperationException("boom"));
        runtime.Prepare().Writer.Complete(new HttpRequestException("refused"));
        using var ctx = Context(runtime, out _);

        var cut = Render(ctx, retryDelays: [TimeSpan.FromMilliseconds(40)]);

        // The second try failed too, the third stays open: until it has held 2 s the notice stays and counts the tries.
        cut.WaitForAssertion(() => Assert.Contains("Asked again 2 times.", Words(cut.Find("[data-testid=log-lost]")), StringComparison.Ordinal), Wait);
        Assert.Equal(3, runtime.Opened);
        Assert.Contains("No line was read.", Words(cut.Find("[data-testid=log-lost]")), StringComparison.Ordinal);
        Assert.Matches(@"^Log stream lost at \d\d:\d\d:\d\d UTC: pc did not answer$", cut.Find("[data-testid=log-lost] .c-ct").TextContent);
        Assert.DoesNotContain("boom", cut.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("refused", cut.Markup, StringComparison.Ordinal);

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=log-lost]")), Wait); // it held
        Assert.Equal(3, runtime.Opened);
        Assert.False(cut.Find("[data-testid=log-pause]").HasAttribute("disabled"));
    }

    [Theory]
    [InlineData("unreachable", "pc did not answer")] // an offline node
    [InlineData("timeout", "pc did not answer")]
    [InlineData("refused", "pc answered with an error")]
    [InlineData("other", "pc stopped sending it")]
    public void TheCauseOfALostStream_IsOneOfThreePlainSentences_NeverTheExceptionsText(string kind, string cause)
    {
        Exception failure = kind switch
        {
            "unreachable" => new AgentUnreachableException("pc", "The stream from the agent of node pc failed: boom", null),
            "timeout" => new TimeoutException("boom"),
            "refused" => new AgentException(500, new AgentError { Code = ErrorCodes.InternalError, Message = "boom" }, "pc"),
            _ => new InvalidOperationException("boom"),
        };
        var runtime = new StreamRuntime();
        runtime.Prepare("INFO a").Writer.Complete(failure);
        using var ctx = Context(runtime, out _);

        var cut = Render(ctx);

        cut.WaitForAssertion(() => Assert.Matches($@"^Log stream lost at \d\d:\d\d:\d\d UTC: {cause}$", cut.Find("[data-testid=log-lost] .c-ct").TextContent), Wait);
        Assert.DoesNotContain("boom", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void AStreamThatEnds_IsSaidAboveTheKeptLines_AndIsNotAskedForAgainByItself()
    {
        var runtime = new StreamRuntime();
        var first = runtime.Prepare("INFO a", "INFO b");
        using var ctx = Context(runtime, out _);
        var cut = Render(ctx, retryDelays: [TimeSpan.FromMilliseconds(20)]);
        WaitForLines(cut, "INFO a\nINFO b\n");

        first.Writer.Complete();

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-testid=log-ended]")), Wait);
        var ended = cut.Find("[data-testid=log-ended]");
        Assert.Equal("status", ended.GetAttribute("role"));
        Assert.Matches(@"^The stream ended at \d\d:\d\d:\d\d UTC: the runtime closed its output$", ended.QuerySelector(".c-ct")!.TextContent);
        Assert.Equal(
            "That happens when the model stops or restarts, or its container or process is replaced. The lines below are from the run that ended. " +
            "Reconnect reads the last 200 lines the node has now and adds them under these.",
            Words(ended.QuerySelector(".c-why")!));
        Assert.Equal(ObjectLinks.Model("alpha"), ended.QuerySelector("a")!.GetAttribute("href"));
        Assert.Equal("INFO a\nINFO b\n", Lines(cut));
        Assert.Equal("no stream", WhyOff(cut, "log-pause"));
        // It delivered lines: asking again would only deliver them again, so the page waits for Reconnect or for a start.
        Assert.Equal(1, runtime.Opened);

        cut.ClickAt("[data-testid=log-reconnect]");

        cut.WaitForAssertion(() => Assert.Equal(2, runtime.Opened), Wait);
    }

    [Fact]
    public async Task AModelWithNoOutput_SaysSo_AndThePageAsksAgainWhenTheHeaderReadsAStart()
    {
        var runtime = new StreamRuntime { State = ModelState.Stopped };
        runtime.Prepare().Writer.Complete(); // the node has no instance: the stream ends with nothing
        using var ctx = Context(runtime, out _);

        var cut = Render(ctx, retryDelays: [TimeSpan.FromMilliseconds(20)]);

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-testid=log-none]")), Wait);
        Assert.Equal(
            "No output to show pc has no output of Alpha-9B now. A model that is Stopped, or has not run since its node restarted, has none; " +
            "the header says which state it is in. The page asks again when the header reads Starting or Ready. Ask again Overview",
            Words(cut.Find("[data-testid=log-none]")));
        Assert.Equal(ObjectLinks.Model("alpha"), cut.Find("[data-testid=log-none] a").GetAttribute("href"));
        Assert.Empty(cut.FindAll("[data-testid=log-ended], [data-testid=log-lost], [data-testid=log-waiting]"));
        Assert.Equal("nothing to download yet", WhyOff(cut, "log-download"));
        Assert.Equal("no stream", WhyOff(cut, "log-pause"));
        Assert.Equal(1, runtime.Opened);

        var header = cut.FindComponent<ModelHeader>();
        await cut.InvokeAsync(() => header.Instance.StatusChanged.InvokeAsync(new ModelStatus("alpha", ModelState.Starting)));

        cut.WaitForAssertion(() => Assert.Equal(2, runtime.Opened), Wait);
        runtime.Stream(1).Writer.TryWrite("INFO loading");
        WaitForLines(cut, "INFO loading\n"); // the first lines the page has: no "reconnected" line above them
        Assert.Empty(cut.FindAll("[data-testid=log-none]"));
    }

    [Fact]
    public void ARunningModelWhoseStreamEndsWithNothing_IsAskedForAgainByThePage()
    {
        var runtime = new StreamRuntime { State = ModelState.Ready };
        runtime.Prepare().Writer.Complete();
        runtime.Prepare().Writer.Complete();
        using var ctx = Context(runtime, out _);

        var cut = Render(ctx, retryDelays: [TimeSpan.FromMilliseconds(30)]);

        cut.WaitForAssertion(() => Assert.True(runtime.Opened >= 3), Wait);
        runtime.Stream(2).Writer.TryWrite("INFO up");
        WaitForLines(cut, "INFO up\n");
        Assert.Equal(3, runtime.Opened);
    }

    [Fact]
    public void AnOpenStreamWithNoLine_WaitsThenSaysNoOutputYet_AndAskAgainOpensItAnew()
    {
        var runtime = new StreamRuntime();
        using var ctx = Context(runtime, out _);

        var cut = Render(ctx, quietAfter: TimeSpan.FromMilliseconds(700));

        Assert.Equal("Waiting for output…", cut.Find("[data-testid=log-waiting]").TextContent);
        Assert.Equal("nothing to download yet", WhyOff(cut, "log-download"));
        Assert.Equal("0 lines (the oldest are dropped past 2,000)", Words(cut.Find("[data-testid=log-count]")));

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-testid=log-quiet]")), Wait);
        Assert.Equal(
            "No output yet No line has arrived in 700 ms. The stream is open: a line shows here as soon as the llama.cpp output prints one. " +
            "A model that has just started may still be loading; the header says which state it is in. Ask again Overview",
            Words(cut.Find("[data-testid=log-quiet]")));
        Assert.Empty(cut.FindAll("[data-testid=log-waiting]"));
        Assert.Equal(ObjectLinks.Model("alpha"), cut.Find("[data-testid=log-quiet] a").GetAttribute("href"));

        cut.ClickAt("[data-testid=log-ask]");
        // Checked at once: on a slow runner the 700 ms quiet timer can run out again while the test waits below.
        Assert.NotEmpty(cut.FindAll("[data-testid=log-waiting]"));

        cut.WaitForAssertion(() => Assert.Equal(2, runtime.Opened), Wait);
        cut.WaitForAssertion(() => Assert.Equal(1, runtime.Closed), Wait); // the stream it replaced is closed
        runtime.Stream(1).Writer.TryWrite("INFO first");
        WaitForLines(cut, "INFO first\n");
    }

    // ---- Pause (changes.md 2.29) ----

    [Fact]
    public void Pause_HoldsTheViewWhileTheStreamStaysOpen_CountsWhatWaits_AndResumeAddsIt()
    {
        var runtime = new StreamRuntime();
        var stream = runtime.Prepare("INFO a");
        using var ctx = Context(runtime, out _);
        var cut = Render(ctx);
        WaitForLines(cut, "INFO a\n");
        Assert.Equal("true", cut.Find("[data-testid=log-follow]").GetAttribute("aria-checked"));
        Assert.Empty(cut.FindAll("[data-testid=log-paused], [data-testid=log-resume]"));

        cut.ClickAt("[data-testid=log-pause]");

        var paused = cut.Find("[data-testid=log-paused]");
        Assert.Equal("status", paused.GetAttribute("role"));
        Assert.Matches(@"^Paused at \d\d:\d\d:\d\d UTC · 0 new lines are waiting$", paused.QuerySelector(".c-ct")!.TextContent);
        Assert.Equal("false", cut.Find("[data-testid=log-follow]").GetAttribute("aria-checked"));
        Assert.Empty(cut.FindAll("[data-testid=log-pause]"));

        stream.Writer.TryWrite("INFO b");
        cut.WaitForAssertion(() => Assert.Equal("Resume · 1 new", Words(cut.Find("[data-testid=log-resume]"))), Wait);
        Assert.Matches(@"· 1 new line is waiting$", cut.Find("[data-testid=log-paused] .c-ct").TextContent);
        stream.Writer.TryWrite("WARNING c");
        cut.WaitForAssertion(() => Assert.Equal("Resume · 2 new", Words(cut.Find("[data-testid=log-resume]"))), Wait);
        Assert.Equal("INFO a\n", Lines(cut)); // the view stood still
        Assert.Equal("1 line (the oldest are dropped past 2,000)", Words(cut.Find("[data-testid=log-count]")));
        Assert.Equal(0, runtime.Closed); // and the stream stayed open

        cut.ClickAt("[data-testid=log-resume]");

        Assert.Equal("INFO a\nINFO b\nWARNING c\n", Lines(cut));
        Assert.Empty(cut.FindAll("[data-testid=log-paused], [data-testid=log-resume]"));
        Assert.Equal("true", cut.Find("[data-testid=log-follow]").GetAttribute("aria-checked"));
        Assert.Equal("Warnings · 1", Words(cut.Find("[data-testid=log-level-warnings]")));
    }

    [Fact]
    public void AStreamThatStopsWhilePaused_ShowsTheLinesThatWaited()
    {
        var runtime = new StreamRuntime();
        var stream = runtime.Prepare("INFO a");
        using var ctx = Context(runtime, out _);
        var cut = Render(ctx);
        WaitForLines(cut, "INFO a\n");
        cut.ClickAt("[data-testid=log-pause]");
        stream.Writer.TryWrite("INFO b");
        cut.WaitForAssertion(() => Assert.Equal("Resume · 1 new", Words(cut.Find("[data-testid=log-resume]"))), Wait);

        stream.Writer.Complete();

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-testid=log-ended]")), Wait);
        Assert.Equal("INFO a\nINFO b\n", Lines(cut));
        Assert.Empty(cut.FindAll("[data-testid=log-paused]"));
    }

    [Fact]
    public void FollowNewLines_TellsThePaneWhetherToStayAtItsEnd_AndResumesAPausedView()
    {
        var runtime = new StreamRuntime();
        runtime.Prepare("INFO a");
        using var ctx = Context(runtime, out var pane);
        var cut = Render(ctx);
        WaitForLines(cut, "INFO a\n");
        cut.WaitForAssertion(() => Assert.True(Follows(pane.Invocations["sync"][^1])), Wait);

        cut.ClickAt("[data-testid=log-follow]");

        Assert.Equal("false", cut.Find("[data-testid=log-follow]").GetAttribute("aria-checked"));
        cut.WaitForAssertion(() => Assert.False(Follows(pane.Invocations["sync"][^1])), Wait);

        cut.ClickAt("[data-testid=log-follow]");
        cut.ClickAt("[data-testid=log-pause]");
        Assert.Equal("false", cut.Find("[data-testid=log-follow]").GetAttribute("aria-checked"));
        cut.ClickAt("[data-testid=log-follow]"); // following again means the view moves again

        Assert.Empty(cut.FindAll("[data-testid=log-paused]"));
        Assert.Equal("true", cut.Find("[data-testid=log-follow]").GetAttribute("aria-checked"));
    }

    // ---- the find box and the level filter (changes.md 2.29, review MO-22) ----

    [Fact]
    public void Find_MarksEveryMatchWhateverTheCase_CountsThem_AndPreviousAndNextStepThroughThem()
    {
        var runtime = new StreamRuntime();
        runtime.Prepare("INFO GPU KV cache usage: 30.4%", "WARNING not enough kv cache space, KV CACHE full", "INFO other");
        using var ctx = Context(runtime, out var pane);
        var cut = Render(ctx);
        cut.WaitForAssertion(() => Assert.Equal("All · 3", Words(cut.Find("[data-testid=log-level-all]"))), Wait);
        Assert.Empty(cut.FindAll("[data-testid=log-match], [data-testid=log-prev], [data-testid=log-next]"));

        Type(cut, "kv cache");

        Assert.Equal(["KV cache", "kv cache", "KV CACHE"], cut.FindAll("[data-testid=log-container] mark").Select(m => m.TextContent).ToArray());
        Assert.Equal("3 matches", cut.Find("[data-testid=log-match]").TextContent);
        Assert.Equal("Log of Alpha-9B, matches marked", cut.Find("[data-testid=log-container]").GetAttribute("aria-label"));
        Assert.Equal("INFO GPU KV cache usage: 30.4%\nWARNING not enough kv cache space, KV CACHE full\nINFO other\n", Lines(cut)); // every line stays
        Assert.Empty(cut.FindAll("mark[aria-current]"));

        cut.ClickAt("[data-testid=log-next]");

        Assert.Equal("1 of 3", cut.Find("[data-testid=log-match]").TextContent);
        Assert.Equal(["true", null, null], cut.FindAll("[data-testid=log-container] mark").Select(m => m.GetAttribute("aria-current")).ToArray());
        Assert.Equal("false", cut.Find("[data-testid=log-follow]").GetAttribute("aria-checked")); // the view went to a match
        cut.WaitForAssertion(() => Assert.NotEmpty(pane.Invocations["showMatch"]), Wait);

        cut.ClickAt("[data-testid=log-prev]");
        Assert.Equal("3 of 3", cut.Find("[data-testid=log-match]").TextContent); // it goes round
        Assert.Equal([null, null, "true"], cut.FindAll("[data-testid=log-container] mark").Select(m => m.GetAttribute("aria-current")).ToArray());

        Enter(cut);
        Assert.Equal("1 of 3", cut.Find("[data-testid=log-match]").TextContent);
        Enter(cut, shift: true);
        Assert.Equal("3 of 3", cut.Find("[data-testid=log-match]").TextContent);
        Assert.Equal("Previous match", cut.Find("[data-testid=log-prev]").GetAttribute("aria-label"));
        Assert.Equal("Next match", cut.Find("[data-testid=log-next]").GetAttribute("aria-label"));
    }

    [Fact]
    public void Find_WithNoMatch_SaysSoAndWhatTheSearchCovers_AndClearsFromTheNotice()
    {
        var runtime = new StreamRuntime();
        runtime.Prepare("INFO a", "INFO b");
        using var ctx = Context(runtime, out _);
        var cut = Render(ctx);
        WaitForLines(cut, "INFO a\nINFO b\n");
        Assert.DoesNotContain("c-is-invalid", cut.Find("[data-testid=log-find]").ClassList);

        Type(cut, "cuda");

        Assert.Contains("c-is-invalid", cut.Find("[data-testid=log-find]").ClassList);
        Assert.Equal(
            "No line matches \"cuda\" The search covers the 2 lines shown on this page, not older output. " +
            "Download holds the lines on this page and goes no further back either. Clear the find box",
            Words(cut.Find("[data-testid=log-no-match]")));
        Assert.Empty(cut.FindAll("[data-testid=log-match], [data-testid=log-prev], [data-testid=log-next]"));
        Assert.Equal("INFO a\nINFO b\n", Lines(cut));

        cut.ClickAt("[data-testid=log-find-clear]");

        Assert.Equal("", cut.Find("[data-testid=log-find]").GetAttribute("value") ?? "");
        Assert.Empty(cut.FindAll("[data-testid=log-no-match]"));
        Assert.DoesNotContain("c-is-invalid", cut.Find("[data-testid=log-find]").ClassList);
    }

    [Fact]
    public void TheLevelFilter_CountsEachLevel_ColoursItsLines_AndShowsOnlyTheLevelPressed()
    {
        var runtime = new StreamRuntime();
        runtime.Prepare("INFO a", "WARNING b", "ERROR c", "ValueError: continues the error", "level=error msg=d", "WARN e");
        using var ctx = Context(runtime, out _);
        var cut = Render(ctx);

        cut.WaitForAssertion(() => Assert.Equal("All · 6", Words(cut.Find("[data-testid=log-level-all]"))), Wait);
        Assert.Equal("Warnings · 2", Words(cut.Find("[data-testid=log-level-warnings]")));
        Assert.Equal("Errors · 2", Words(cut.Find("[data-testid=log-level-errors]")));
        Assert.Equal("true", cut.Find("[data-testid=log-level-all]").GetAttribute("aria-pressed"));
        Assert.Equal(["WARNING b\n", "WARN e\n"], cut.FindAll("[data-testid=log-container] pre > .c-w").Select(l => l.TextContent).ToArray());
        Assert.Equal(["ERROR c\n", "level=error msg=d\n"], cut.FindAll("[data-testid=log-container] pre > .c-e").Select(l => l.TextContent).ToArray());

        cut.ClickAt("[data-testid=log-level-errors]");

        Assert.Equal("ERROR c\nlevel=error msg=d\n", Lines(cut));
        Assert.Equal("true", cut.Find("[data-testid=log-level-errors]").GetAttribute("aria-pressed"));
        Assert.Equal("false", cut.Find("[data-testid=log-level-all]").GetAttribute("aria-pressed"));
        Assert.Equal("Log of Alpha-9B, errors only", cut.Find("[data-testid=log-container]").GetAttribute("aria-label"));
        Assert.Equal("All · 6", Words(cut.Find("[data-testid=log-level-all]"))); // the counts are of the page, not of the filter

        cut.ClickAt("[data-testid=log-level-warnings]");

        Assert.Equal("WARNING b\nWARN e\n", Lines(cut));
        Assert.Equal("Log of Alpha-9B, warnings only", cut.Find("[data-testid=log-container]").GetAttribute("aria-label"));

        Type(cut, "warn"); // the find box works on the lines the filter shows
        Assert.Equal("2 matches", cut.Find("[data-testid=log-match]").TextContent);
    }

    [Fact]
    public void ALevelWithNoLine_SaysWhatCountsAsOne_AndLeadsBackToAllLines()
    {
        var runtime = new StreamRuntime();
        runtime.Prepare("INFO a");
        using var ctx = Context(runtime, out _);
        var cut = Render(ctx);
        WaitForLines(cut, "INFO a\n");

        cut.ClickAt("[data-testid=log-level-errors]");

        Assert.Equal(
            "No line on this page carries an error word A line counts as an error when it carries ERROR, CRITICAL or FATAL, and as a warning when it carries " +
            "WARNING or WARN. A line that continues one without such a word is under All. Show all lines",
            Words(cut.Find("[data-testid=log-no-level]")));

        cut.ClickAt("[data-testid=log-level-clear]");

        Assert.Empty(cut.FindAll("[data-testid=log-no-level]"));
        Assert.Equal("true", cut.Find("[data-testid=log-level-all]").GetAttribute("aria-pressed"));
        Assert.Equal("INFO a\n", Lines(cut));
    }

    // ---- Wrap, Timestamps, Download, Jump to end ----

    [Fact]
    public void WrapIsOnAndTimestampsAreOff_AndEachSwitchSaysItsState()
    {
        var runtime = new StreamRuntime();
        runtime.Prepare("INFO a", "ERROR b");
        using var ctx = Context(runtime, out _);
        var cut = Render(ctx);
        WaitForLines(cut, "INFO a\nERROR b\n");

        Assert.Equal("true", cut.Find("[data-testid=log-wrap]").GetAttribute("aria-checked"));
        Assert.Equal("switch", cut.Find("[data-testid=log-wrap]").GetAttribute("role"));
        Assert.Contains("c-log--wrap", cut.Find("[data-testid=log-container] pre").ClassList);
        Assert.Equal("false", cut.Find("[data-testid=log-times]").GetAttribute("aria-checked"));
        Assert.DoesNotContain("times are", Words(cut.Find("[data-testid=log-source]")), StringComparison.Ordinal);

        cut.ClickAt("[data-testid=log-wrap]");

        Assert.Equal("false", cut.Find("[data-testid=log-wrap]").GetAttribute("aria-checked"));
        Assert.DoesNotContain("c-log--wrap", cut.Find("[data-testid=log-container] pre").ClassList);

        cut.ClickAt("[data-testid=log-times]");

        // The product has no time per line from the node: the stamp is when the master received the line, and the page says so.
        Assert.Equal("true", cut.Find("[data-testid=log-times]").GetAttribute("aria-checked"));
        Assert.Matches(@"^\d\d:\d\d:\d\d INFO a\n\d\d:\d\d:\d\d ERROR b\n$", Lines(cut));
        Assert.EndsWith("· times are UTC, when this console received the line", Words(cut.Find("[data-testid=log-source]")), StringComparison.Ordinal);
    }

    [Fact]
    public void Download_SavesEveryLineOnThePageAsTheModelsLogFile_AndSaysWhatItHolds()
    {
        // changes.md 2.31.
        var runtime = new StreamRuntime();
        runtime.Prepare("INFO a", "ERROR b");
        using var ctx = Context(runtime, out _);
        var interop = ctx.JSInterop.SetupModule("./interop.js");
        interop.Mode = JSRuntimeMode.Loose;
        interop.SetupVoid("downloadUrl", _ => true).SetVoidResult();
        var cut = Render(ctx);
        WaitForLines(cut, "INFO a\nERROR b\n");
        var button = cut.Find("[data-testid=log-download]");
        Assert.False(button.HasAttribute("disabled"));
        Assert.Equal("Download the 2 lines on this page as a text file", button.GetAttribute("aria-label"));
        cut.ClickAt("[data-testid=log-level-errors]"); // the filter does not narrow the file

        cut.ClickAt("[data-testid=log-download]");

        cut.WaitForAssertion(() => Assert.Single(interop.Invocations["downloadUrl"]), Wait);
        var saved = interop.Invocations["downloadUrl"][0];
        Assert.Equal("data:text/plain;charset=utf-8," + Uri.EscapeDataString("INFO a\nERROR b\n"), saved.Arguments[0]);
        Assert.Equal("alpha.log", saved.Arguments[1]);
        var toast = Assert.Single(ctx.Services.GetRequiredService<Toasts>().Entries);
        Assert.Equal(Tone.Ready, toast.Outcome.Tone);
        Assert.Equal("Saved the 2 lines on this page as alpha.log. The file holds every line the view has, not only the ones the filter shows.", toast.Outcome.Text);
    }

    [Fact]
    public void ADownloadTheBrowserRefuses_IsSaidSoWithAnotherWay()
    {
        var runtime = new StreamRuntime();
        runtime.Prepare("INFO a");
        using var ctx = Context(runtime, out _);
        var interop = ctx.JSInterop.SetupModule("./interop.js");
        interop.Mode = JSRuntimeMode.Loose;
        interop.SetupVoid("downloadUrl", _ => true).SetException(new JSException("blocked by policy"));
        var cut = Render(ctx);
        WaitForLines(cut, "INFO a\n");

        cut.ClickAt("[data-testid=log-download]");

        var toasts = ctx.Services.GetRequiredService<Toasts>();
        cut.WaitForAssertion(() => Assert.Single(toasts.Entries), Wait);
        Assert.Equal(Tone.Failed, toasts.Entries[0].Outcome.Tone);
        Assert.Equal("alpha.log was not saved: the browser refused the download. Select the lines and copy them instead.", toasts.Entries[0].Outcome.Text);
    }

    [Fact]
    public async Task JumpToEnd_IsOffAtTheEndWithTheReason_AndOnOnceThePaneWasScrolledAway()
    {
        var runtime = new StreamRuntime();
        runtime.Prepare("INFO a");
        using var ctx = Context(runtime, out var pane);
        var cut = Render(ctx);
        WaitForLines(cut, "INFO a\n");

        cut.WaitForAssertion(() => Assert.Equal("at the end", WhyOff(cut, "log-end")), Wait);

        await cut.InvokeAsync(() => cut.Instance.OnAtEnd(false)); // the pane's script, after a scroll by hand

        Assert.False(cut.Find("[data-testid=log-end]").HasAttribute("disabled"));
        int before = pane.Invocations["sync"].Count;

        cut.ClickAt("[data-testid=log-end]");

        cut.WaitForAssertion(() => Assert.Equal("at the end", WhyOff(cut, "log-end")), Wait);
        Assert.True(Follows(pane.Invocations["sync"][before])); // it moved the pane to its end
    }
}
