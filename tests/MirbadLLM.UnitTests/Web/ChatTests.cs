using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Core;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>bUnit tests for the Playground (option C, redesign changes.md 2.38 to 2.46): the live model list and
/// what a link may choose, the conversation and its stats, a stopped and a failed reply, Copy, Regenerate and Retry,
/// New chat, the conversation kept while other pages are visited, images, the reasons Send is off, and the
/// settings.</summary>
public sealed class ChatTests
{
    private static List<ModelEndpoint> ReadyEndpoints(params string[] servedNames) =>
        servedNames.Select(n => new ModelEndpoint(n, n, new Uri($"http://ss-{n}:8000/"), ModelState.Ready)).ToList();

    private static BunitContext Context(IReadOnlyList<ModelEndpoint> endpoints, IChatClient? client = null, IEnumerable<ModelDefinition>? models = null)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelEndpointResolver>(new FakeModelEndpointResolver(endpoints));
        ctx.Services.AddSingleton(client ?? new FakeChatClient());
        if (models is not null)
        {
            ctx.Services.AddSingleton<IModelRegistry>(new FakeModelRegistry(models));
        }

        return ctx;
    }

    private static IRenderedComponent<Chat> Send(IRenderedComponent<Chat> cut, string text = "hi")
    {
        cut.Find("[data-testid=chat-input]").Input(text);
        cut.Find("[data-testid=chat-send]").Click();
        return cut;
    }

    /// <summary>Sends and waits until the reply has ended and the page has drawn it, so the next press meets no render of the ending stream.</summary>
    private static async Task SendAndWaitAsync(IRenderedComponent<Chat> cut, string text = "hi")
    {
        cut.Find("[data-testid=chat-input]").Input(text);
        await cut.Find("[data-testid=chat-send]").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
    }

    /// <summary>The element's text as a reader sees it: the text of its parts, one space between them.</summary>
    private static string Words(IElement element) =>
        string.Join(' ', element.Descendants<IText>().SelectMany(t => t.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));

    // ---- the model list ----

    [Fact]
    public async Task ReadyChatModels_AreCardsToChoose_WithNodeRuntimeWhatTheyReadAndTheSpeedOfAllTheirClients()
    {
        var history = new FakeMetricsHistory
        {
            LatestKpis = new Dictionary<string, ModelKpis>
            {
                ["a"] = new(new ModelMetrics(0, 0, 0, 48.2, 0), 0, null, null, null, null, null, null, 0, new Dictionary<string, double>(), 0),
            },
        };
        await using var ctx = Context(
            [new("a", "model-a", new Uri("http://a/"), ModelState.Ready), new("v", "model-v", new Uri("http://v/"), ModelState.Ready)],
            models:
            [
                new ModelDefinition { Id = "a", ServedName = "model-a", ModelPath = "a", Runtime = RuntimeKind.LlamaCpp, Placement = new ModelPlacement("pc") },
                new ModelDefinition { Id = "v", ServedName = "model-v", ModelPath = "v", Tags = [ModelTags.Vision], Placement = new ModelPlacement("dgx") },
            ]);
        ctx.Services.AddSingleton<IMetricsHistory>(history);
        ctx.Services.AddScoped<LiveDataService>();

        var cut = ctx.Render<Chat>();

        var group = cut.Find("[data-testid=chat-ready-models]");
        Assert.Equal("group", group.GetAttribute("role"));
        Assert.Equal("Ready chat models", group.GetAttribute("aria-label"));
        var first = cut.Find("[data-testid=chat-pick-a]");
        Assert.Equal("BUTTON", first.TagName);
        Assert.Equal("true", first.GetAttribute("aria-pressed")); // the page's one choice: the first model that can chat
        Assert.Equal("model-a pc · llama.cpp · text only 48.2 tok/s now, all its clients", Words(first));
        var second = cut.Find("[data-testid=chat-pick-v]");
        Assert.Equal("false", second.GetAttribute("aria-pressed"));
        Assert.Equal("model-v dgx · vLLM · text and images speed not reported yet", Words(second));
        Assert.Contains("2 of 2 can chat now", cut.Find("[data-testid=chat-picker]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Speed is the model's total for all its clients; each reply shows its own.", cut.Find("[data-testid=chat-picker]").TextContent, StringComparison.Ordinal);
        Assert.Equal("playground-model", cut.Find("[data-testid=chat-picker]").GetAttribute("data-tour"));

        second.Click();

        Assert.Equal("true", cut.Find("[data-testid=chat-pick-v]").GetAttribute("aria-pressed"));
        Assert.Equal("false", cut.Find("[data-testid=chat-pick-a]").GetAttribute("aria-pressed"));
        Assert.Equal("Message model-v", cut.Find("[data-testid=chat-input]").GetAttribute("placeholder"));
    }

    [Fact]
    public void ModelsThatCannotBeChosen_AreListedWithTheReasonAndALinkToTheirOwnPages()
    {
        using var ctx = Context(
            [
                new("a", "model-a", new Uri("http://a/"), ModelState.Ready),
                new("e", "embed", new Uri("http://e/"), ModelState.Ready),
                new("s", "starting", new Uri("http://s/"), ModelState.Starting),
                new("f", "failed", new Uri("http://f/"), ModelState.Failed),
                new("x", "stopped", new Uri("http://x/"), ModelState.Stopped),
                new("y", "stopping", new Uri("http://y/"), ModelState.Stopping),
            ],
            models:
            [
                new ModelDefinition { Id = "a", ServedName = "model-a", ModelPath = "a" },
                new ModelDefinition { Id = "e", ServedName = "embed", ModelPath = "e", Tags = [ModelTags.Embedding] },
                new ModelDefinition { Id = "s", ServedName = "starting", ModelPath = "s" },
                new ModelDefinition { Id = "f", ServedName = "failed", ModelPath = "f" },
                new ModelDefinition { Id = "x", ServedName = "stopped", ModelPath = "x" },
                new ModelDefinition { Id = "y", ServedName = "stopping", ModelPath = "y" },
            ]);

        var cut = ctx.Render<Chat>();

        Assert.Contains("1 of 6 can chat now", cut.Find("[data-testid=chat-picker]").TextContent, StringComparison.Ordinal);
        Assert.Single(cut.FindAll("[data-testid=chat-ready-models] button"));
        var table = cut.Find("[data-testid=chat-other-models]");
        Assert.Equal(["Ready, cannot chat · 1", "Not Ready · 4"], table.QuerySelectorAll("tr.c-group").Select(Words).ToArray());

        var embed = cut.Find("[data-testid=chat-cannot-e]");
        Assert.Equal("embed takes no chat messages Connect", Words(embed));
        Assert.Equal(ObjectLinks.Model("e"), embed.QuerySelector("a.c-name")!.GetAttribute("href"));
        Assert.Equal("access", embed.QuerySelector("td.c-act a")!.GetAttribute("href"));

        void Row(string id, string text, string state, string link)
        {
            var row = cut.Find($"[data-testid=chat-not-ready-{id}]");
            Assert.Equal(text, Words(row));
            Assert.Equal(state, row.QuerySelector(".c-st")!.GetAttribute("data-state"));
            Assert.Equal(ObjectLinks.Model(id), row.QuerySelector("a.c-name")!.GetAttribute("href"));
            Assert.Equal(link, row.QuerySelector("td.c-act a")!.GetAttribute("href"));
        }

        // The page starts no model: each link opens the model's own page, where its action is.
        Row("s", "starting Starting Log", "starting", ObjectLinks.ModelLogs("s"));
        Row("f", "failed Failed · its page says why Fix", "failed", ObjectLinks.Model("f"));
        Row("x", "stopped Stopped · start it to chat Start", "stopped", ObjectLinks.Model("x"));
        Row("y", "stopping Stopping Open", "stopping", ObjectLinks.Model("y"));
        Assert.Empty(cut.FindAll("[data-testid=chat-other-models] button"));
    }

    [Fact]
    public void ALinkThatNamesAModel_ChoosesIt()
    {
        var client = new FakeChatClient();
        client.ChunksToYield.Add(new ChatChunk(Content: "ok"));
        using var ctx = Context(ReadyEndpoints("model-a", "model-b"), client);
        var http = new DefaultHttpContext();
        http.Request.QueryString = new QueryString("?model=model-b");

        var cut = Send(ctx.Render<Chat>(p => p.AddCascadingValue(http)));

        cut.WaitForAssertion(() => Assert.Equal("model-b", client.LastRequest?.ServedName));
        Assert.Empty(cut.FindAll("[data-testid=chat-asked]"));
    }

    [Theory]
    [InlineData("embed", "embed cannot chat", "It is Ready and takes no chat messages.", "chat-cannot-e")]
    [InlineData("cold", "cold cannot chat now", "It is Stopped.", "chat-not-ready-x")]
    [InlineData("nobody", "No model is served as \"nobody\"", "", null)]
    public void ALinkThatNamesAModelWhichCannotChat_ShowsItAsSuch_AndNoOtherModelTakesItsPlace(string asked, string title, string why, string? row)
    {
        // Review D-01: the page used to fall back to its first model without a word.
        using var ctx = Context(
            [
                new("a", "model-a", new Uri("http://a/"), ModelState.Ready),
                new("e", "embed", new Uri("http://e/"), ModelState.Ready),
                new("x", "cold", new Uri("http://x/"), ModelState.Stopped),
            ],
            models:
            [
                new ModelDefinition { Id = "a", ServedName = "model-a", ModelPath = "a" },
                new ModelDefinition { Id = "e", ServedName = "embed", ModelPath = "e", Tags = [ModelTags.Embedding] },
                new ModelDefinition { Id = "x", ServedName = "cold", ModelPath = "x" },
            ]);
        var http = new DefaultHttpContext();
        http.Request.QueryString = new QueryString($"?model={asked}");

        var cut = ctx.Render<Chat>(p => p.AddCascadingValue(http));

        var note = Words(cut.Find("[data-testid=chat-asked]"));
        Assert.StartsWith(title, note, StringComparison.Ordinal);
        Assert.Contains(why, note, StringComparison.Ordinal);
        Assert.EndsWith("No model is chosen: pick one of the Ready chat models.", note, StringComparison.Ordinal);
        Assert.Equal("false", cut.Find("[data-testid=chat-pick-a]").GetAttribute("aria-pressed"));
        if (row is not null)
        {
            Assert.Equal("true", cut.Find($"[data-testid={row}]").GetAttribute("aria-current"));
            Assert.Contains("c-sel", cut.Find($"[data-testid={row}]").ClassList);
        }

        cut.Find("[data-testid=chat-input]").Input("hi");
        Assert.True(cut.Find("[data-testid=chat-send]").HasAttribute("disabled"));
        Assert.Equal("Choose a model to send.", cut.Find("[data-testid=chat-send-reason]").TextContent);

        cut.Find("[data-testid=chat-pick-a]").Click(); // the user's own choice ends the notice

        Assert.Empty(cut.FindAll("[data-testid=chat-asked]"));
        Assert.False(cut.Find("[data-testid=chat-send]").HasAttribute("disabled"));
    }

    [Fact]
    public async Task TheModelALinkNamed_IsChosenOnceItCanChat_WhileNothingElseIsChosen()
    {
        var endpoints = new List<ModelEndpoint>
        {
            new("a", "model-a", new Uri("http://a/"), ModelState.Ready),
            new("x", "cold", new Uri("http://x/"), ModelState.Starting),
        };
        await using var ctx = Context(endpoints);
        ctx.Services.AddScoped<LiveDataService>();
        var http = new DefaultHttpContext();
        http.Request.QueryString = new QueryString("?model=cold");
        var cut = ctx.Render<Chat>(p => p.AddCascadingValue(http));
        Assert.StartsWith("cold cannot chat now It is Starting.", Words(cut.Find("[data-testid=chat-asked]")), StringComparison.Ordinal);

        endpoints[1] = endpoints[1] with { State = ModelState.Ready };
        await ctx.Services.GetRequiredService<LiveDataService>().RefreshAsync(Xunit.TestContext.Current.CancellationToken);

        cut.WaitForAssertion(() => Assert.Equal("true", cut.Find("[data-testid=chat-pick-x]").GetAttribute("aria-pressed")));
        Assert.Empty(cut.FindAll("[data-testid=chat-asked]"));
        Assert.EndsWith("It is the chosen model, because none was chosen.", Words(cut.Find("[data-testid=chat-became-ready]")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AModelThatBecomesReady_JoinsTheListWithoutAReload_AndTheChoiceStays()
    {
        // Review MO-25: the list was read once, and again only when the select got the focus.
        var endpoints = new List<ModelEndpoint>
        {
            new("a", "model-a", new Uri("http://a/"), ModelState.Ready),
            new("b", "model-b", new Uri("http://b/"), ModelState.Starting),
        };
        await using var ctx = Context(endpoints);
        ctx.Services.AddScoped<LiveDataService>();
        var cut = ctx.Render<Chat>();
        Assert.Empty(cut.FindAll("[data-testid=chat-pick-b]"));
        Assert.NotEmpty(cut.FindAll("[data-testid=chat-not-ready-b]"));

        endpoints[1] = endpoints[1] with { State = ModelState.Ready };
        await ctx.Services.GetRequiredService<LiveDataService>().RefreshAsync(Xunit.TestContext.Current.CancellationToken);

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-testid=chat-pick-b]")));
        Assert.Equal("model-b is Ready Added to the list without a reload. Your chat stays on model-a.", Words(cut.Find("[data-testid=chat-became-ready]")));
        Assert.Equal("status", cut.Find("[data-testid=chat-became-ready]").GetAttribute("role"));
        Assert.Equal("true", cut.Find("[data-testid=chat-pick-a]").GetAttribute("aria-pressed"));
        Assert.Equal("false", cut.Find("[data-testid=chat-pick-b]").GetAttribute("aria-pressed"));
        Assert.Contains("new", cut.Find("[data-testid=chat-pick-b] .c-tag").TextContent, StringComparison.Ordinal);
        Assert.Contains("2 of 2 can chat now", cut.Find("[data-testid=chat-picker]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheChosenModelIsNeverReplaced_WhenItStopsBeingReadySendSaysSo()
    {
        var endpoints = new List<ModelEndpoint>
        {
            new("a", "model-a", new Uri("http://a/"), ModelState.Ready),
            new("b", "model-b", new Uri("http://b/"), ModelState.Ready),
        };
        await using var ctx = Context(endpoints);
        ctx.Services.AddScoped<LiveDataService>();
        var cut = ctx.Render<Chat>();
        cut.Find("[data-testid=chat-input]").Input("hi");

        endpoints[0] = endpoints[0] with { State = ModelState.Stopped };
        await ctx.Services.GetRequiredService<LiveDataService>().RefreshAsync(Xunit.TestContext.Current.CancellationToken);

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-testid=chat-not-ready-a]")));
        Assert.Equal("false", cut.Find("[data-testid=chat-pick-b]").GetAttribute("aria-pressed")); // model-b did not take its place
        Assert.Equal("true", cut.Find("[data-testid=chat-not-ready-a]").GetAttribute("aria-current"));
        Assert.True(cut.Find("[data-testid=chat-send]").HasAttribute("disabled"));
        Assert.Equal("model-a is not Ready now. Choose a Ready model, or start it.", cut.Find("[data-testid=chat-send-reason]").TextContent);
    }

    [Fact]
    public async Task WithNoChatModel_ThePageSaysWhichModelIsReadyAndCannotChat_AndTakesTheFirstThatBecomesReady()
    {
        // Review MO-23, D-27: with only an embedding model Ready the page said "No model is Ready".
        var endpoints = new List<ModelEndpoint>
        {
            new("e", "embed", new Uri("http://e/"), ModelState.Ready),
            new("a", "model-a", new Uri("http://a/"), ModelState.Starting),
        };
        await using var ctx = Context(endpoints, models:
        [
            new ModelDefinition { Id = "e", ServedName = "embed", ModelPath = "e", Tags = [ModelTags.Embedding] },
            new ModelDefinition { Id = "a", ServedName = "model-a", ModelPath = "a" },
        ]);
        ctx.Services.AddScoped<LiveDataService>();

        var cut = ctx.Render<Chat>();

        Assert.Contains("0 of 2 can chat now", cut.Find("[data-testid=chat-picker]").TextContent, StringComparison.Ordinal);
        Assert.StartsWith("No model can chat now 1 model is Ready and cannot chat (below).", Words(cut.Find("[data-testid=chat-none]")), StringComparison.Ordinal);
        var empty = cut.Find("[data-testid=chat-empty]");
        Assert.StartsWith("No model is Ready for chat", Words(empty), StringComparison.Ordinal);
        Assert.Contains("embed is Ready and takes no chat messages.", Words(empty), StringComparison.Ordinal);
        Assert.Equal("models", empty.QuerySelector("a")!.GetAttribute("href"));
        Assert.Equal("Send needs a Ready chat model; none is Ready.", cut.Find("[data-testid=chat-send-reason]").TextContent);
        Assert.Equal("Playground", cut.Find("[data-testid=page-title]").TextContent);

        endpoints[1] = endpoints[1] with { State = ModelState.Ready };
        await ctx.Services.GetRequiredService<LiveDataService>().RefreshAsync(Xunit.TestContext.Current.CancellationToken);

        // Nothing was chosen, so the first model that can chat is: that replaces no choice.
        cut.WaitForAssertion(() => Assert.Equal("true", cut.Find("[data-testid=chat-pick-a]").GetAttribute("aria-pressed")));
        Assert.EndsWith("It is the chosen model, because none was chosen.", Words(cut.Find("[data-testid=chat-became-ready]")), StringComparison.Ordinal);
    }

    // ---- the conversation ----

    [Fact]
    public void TheShellsChatIsOpenSelector_FindsTheConversationsMessages_AndNothingBeforeTheFirst()
    {
        // js/shell.js asks before the n key clears a chat when this selector finds something on the page.
        string shell = ShortcutsTests.RepoFile("src/MirbadLLM.Web/wwwroot/js/shell.js");
        string selector = System.Text.RegularExpressions.Regex.Match(shell,
            @"function chatIsOpen\(\) \{\s*return !!document\.querySelector\('\[data-chat-open\], (?<s>[^']+)'\);").Groups["s"].Value;
        Assert.StartsWith("#chat-conversation ", selector, StringComparison.Ordinal);
        var client = new FakeChatClient();
        client.ChunksToYield.AddRange([new ChatChunk(Content: "Hello"), new ChatChunk(FinishReason: "stop")]);
        using var ctx = Context(ReadyEndpoints("model-a"), client);
        var cut = ctx.Render<Chat>();

        Assert.Empty(cut.FindAll(selector));
        cut = Send(cut, "hi there");
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(selector).Count(e => e.TagName == "DD")), TimeSpan.FromSeconds(10));
    }

    [Fact]
    public void SendingStreamsTheReplyIntoTheTranscriptWithItsStats_AndCopyAndRegenerate()
    {
        var client = new FakeChatClient();
        client.ChunksToYield.AddRange(
        [
            new ChatChunk(Content: "Hel"),
            new ChatChunk(Content: "lo"),
            new ChatChunk(Reasoning: "thinking..."),
            new ChatChunk(FinishReason: "stop", Usage: new ChatUsage(3, 2)),
        ]);
        using var ctx = Context(ReadyEndpoints("model-a"), client);

        var cut = Send(ctx.Render<Chat>(), "hi there");

        // The fake client yields chunks across real async continuations, so the stream keeps
        // running past the initial event dispatch; wait for the final render to land.
        cut.WaitForAssertion(() => Assert.Contains("finish: stop", cut.Find("[data-testid=chat-stats-1]").TextContent));

        Assert.Equal(["You", "model-a"], cut.FindAll("[data-testid=chat-conversation] dt").Select(d => d.TextContent).ToArray());
        Assert.Equal("hi there", Words(cut.Find("[data-testid=chat-message-user]")));
        var reply = cut.Find("[data-testid=chat-message-assistant]");
        Assert.Contains("Hello", reply.TextContent);
        Assert.Contains("thinking...", cut.Find("[data-testid=chat-reasoning]").TextContent);
        var stats = cut.Find("[data-testid=chat-stats-1]").TextContent;
        Assert.StartsWith("first token ", stats, StringComparison.Ordinal);
        Assert.Contains("prompt 3 / completion 2 tok", stats, StringComparison.Ordinal);
        Assert.Equal("Copy", Words(cut.Find("[data-testid=chat-copy]")));
        Assert.Equal("Regenerate", Words(cut.Find("[data-testid=chat-regenerate]")));
        Assert.Empty(cut.FindAll("[data-testid=chat-stopped], [data-testid=chat-replying], [data-testid=chat-message-error]"));
        Assert.Contains("2 messages · kept until New chat", cut.Find("[data-testid=chat-main]").TextContent, StringComparison.Ordinal);

        Assert.Equal("model-a", client.LastRequest?.ServedName);
        Assert.Equal("hi there", client.LastRequest?.Messages[0].Content);
        Assert.Equal(0.7, client.LastRequest?.Temperature);
        Assert.Equal(1024, client.LastRequest?.MaxTokens);
    }

    [Fact]
    public async Task TheReasoningToggle_HidesAndShowsTheReasoning()
    {
        var client = new FakeChatClient();
        client.ChunksToYield.AddRange([new ChatChunk(Reasoning: "plan"), new ChatChunk(Content: "answer")]);
        using var ctx = Context(ReadyEndpoints("model-a"), client);
        var cut = ctx.Render<Chat>();
        await SendAndWaitAsync(cut);

        // Collapsed once the answer begins, as before; the button says so and opens it again.
        var toggle = cut.Find("[data-testid=chat-reasoning-toggle]");
        Assert.Equal("false", toggle.GetAttribute("aria-expanded"));
        Assert.True(cut.Find("[data-testid=chat-reasoning]").HasAttribute("hidden"));
        Assert.Equal(cut.Find("[data-testid=chat-reasoning]").Id, toggle.GetAttribute("aria-controls"));

        toggle.Click();

        Assert.Equal("true", cut.Find("[data-testid=chat-reasoning-toggle]").GetAttribute("aria-expanded"));
        Assert.False(cut.Find("[data-testid=chat-reasoning]").HasAttribute("hidden"));
    }

    private sealed class GatedChatClient : IChatClient
    {
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async IAsyncEnumerable<ChatChunk> StreamAsync(ChatRequest request, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
        {
            await Task.Yield();
            yield return new ChatChunk(Content: "Hel");
            await Release.Task.WaitAsync(ct);
            yield return new ChatChunk(Content: "lo there");
            yield return new ChatChunk(FinishReason: "stop", Usage: new ChatUsage(3, 2));
        }
    }

    [Fact]
    public void StreamingReplyIsSilentWhileInFlightAndTheFinishedReplyIsAnnouncedOnce()
    {
        var client = new GatedChatClient();
        using var ctx = Context(ReadyEndpoints("model-a"), client);

        var cut = Send(ctx.Render<Chat>());

        // In flight: the log keeps its polite semantics, but the growing reply opts out and nothing is announced.
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-testid=chat-message-assistant]")));
        var log = cut.Find("[data-testid=chat-conversation]");
        Assert.Equal("log", log.GetAttribute("role"));
        Assert.Equal("off", cut.Find("[data-testid=chat-message-assistant]").GetAttribute("aria-live"));
        Assert.Equal("true", cut.Find("[data-testid=chat-message-assistant]").GetAttribute("aria-busy"));
        Assert.Equal("", cut.Find("[data-testid=chat-announcer]").TextContent);
        Assert.Equal("Replying", Words(cut.Find("[data-testid=chat-replying]")));
        Assert.Contains("replying…", cut.Find("[data-testid=chat-main]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=chat-send], [data-testid=chat-regenerate]"));
        Assert.Equal("Stop", Words(cut.Find("[data-testid=chat-stop]")));

        client.Release.SetResult();

        // Done: the whole reply goes to the status region once.
        cut.WaitForAssertion(() => Assert.Equal("model-a replied: Hello there", cut.Find("[data-testid=chat-announcer]").TextContent));
        Assert.Equal("status", cut.Find("[data-testid=chat-announcer]").GetAttribute("role"));
        Assert.Null(cut.Find("[data-testid=chat-message-assistant]").GetAttribute("aria-busy"));
    }

    [Fact]
    public void AStoppedReply_KeepsWhatArrived_AndIsMarkedStoppedByYou()
    {
        // changes.md 2.43: Stop left the partial text with no mark.
        using var ctx = Context(ReadyEndpoints("model-a"), new GatedChatClient());
        var cut = Send(ctx.Render<Chat>());
        cut.WaitForAssertion(() => Assert.Contains("Hel", cut.Find("[data-testid=chat-message-assistant]").TextContent));

        cut.Find("[data-testid=chat-stop]").Click();

        cut.WaitForAssertion(() => Assert.Equal("Stopped by you", Words(cut.Find("[data-testid=chat-stopped]"))));
        Assert.Contains("Hel", cut.Find("[data-testid=chat-message-assistant]").TextContent);
        Assert.EndsWith("finish: stopped", cut.Find("[data-testid=chat-stats-1]").TextContent, StringComparison.Ordinal);
        Assert.Equal("Stopped by you. model-a had replied: Hel", cut.Find("[data-testid=chat-announcer]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=chat-message-error]"));
        Assert.NotEmpty(cut.FindAll("[data-testid=chat-send]"));
        Assert.NotEmpty(cut.FindAll("[data-testid=chat-regenerate]"));
    }

    private sealed class ScriptedChatClient(params string[] replies) : IChatClient
    {
        public List<ChatRequest> Requests { get; } = [];

        public async IAsyncEnumerable<ChatChunk> StreamAsync(ChatRequest request, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
        {
            Requests.Add(request);
            await Task.Yield();
            yield return new ChatChunk(Content: replies[Math.Min(Requests.Count, replies.Length) - 1]);
        }
    }

    [Fact]
    public async Task Regenerate_AsksAgainWithTheConversationBeforeThatReply_AndTheNewReplyTakesItsPlace()
    {
        var client = new ScriptedChatClient("alpha", "beta", "gamma");
        using var ctx = Context(ReadyEndpoints("model-a", "model-b"), client);
        var cut = ctx.Render<Chat>();
        await SendAndWaitAsync(cut, "one");
        await SendAndWaitAsync(cut, "two");
        Assert.Equal(2, cut.FindAll("[data-testid=chat-regenerate]").Count);

        cut.Find("[data-testid=chat-pick-model-b]").Click(); // the chosen model is asked, so two models can be compared on one message
        cut.FindAll("[data-testid=chat-regenerate]")[0].Click();

        cut.WaitForAssertion(() => Assert.Equal(3, client.Requests.Count));
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-testid=chat-regenerate]").Count));
        Assert.Equal("model-b", client.Requests[2].ServedName);
        Assert.Equal(["one"], client.Requests[2].Messages.Select(m => m.Content).ToArray());
        Assert.Equal(["You", "model-b", "You", "model-a"], cut.FindAll("[data-testid=chat-conversation] dt").Select(d => d.TextContent).ToArray());
        var replies = cut.FindAll("[data-testid=chat-message-assistant]");
        Assert.Contains("gamma", replies[0].TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("alpha", replies[0].TextContent, StringComparison.Ordinal);
        Assert.Contains("beta", replies[1].TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Copy_SaysWhatHappenedBesideTheButton()
    {
        var client = new ScriptedChatClient("the answer");
        using var ctx = Context(ReadyEndpoints("model-a"), client);
        var module = ctx.JSInterop.SetupModule("./interop.js");
        module.Mode = JSRuntimeMode.Loose;
        var copy = module.Setup<bool>("copyText", "the answer").SetResult(true);
        var cut = Send(ctx.Render<Chat>());
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-testid=chat-copy]")));
        Assert.Equal("", cut.Find("[data-testid=chat-copy-result]").TextContent);

        cut.Find("[data-testid=chat-copy]").Click();

        cut.WaitForAssertion(() => Assert.Equal("Reply copied", Words(cut.Find("[data-testid=chat-copy-result]"))));
        Assert.Single(copy.Invocations);
    }

    // ---- a reply that fails ----

    private sealed class Paused(MaintenanceState window) : IMaintenanceMode
    {
        public MaintenanceState? Current => window;
    }

    [Fact]
    public void AFailedReply_NamesAPauseOfTheApi_KeepsTheMessage_AndLinksTheJob()
    {
        // changes.md 2.44, review XC-05: the exception text was printed.
        var client = new FakeChatClient { ThrowBeforeYielding = new InvalidOperationException("mirbadllm is running a benchmark on other; API paused until ~14:05 UTC.") };
        using var ctx = Context(ReadyEndpoints("model-a"), client);
        var window = new MaintenanceState("job-1", MaintenanceJobKinds.Benchmark, "other", DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddMinutes(30));
        ctx.Services.AddSingleton<IMaintenanceMode>(new Paused(window));

        var cut = Send(ctx.Render<Chat>(), "keep me");

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-testid=chat-message-error]")));
        var error = Words(cut.Find("[data-testid=chat-message-error]"));
        Assert.StartsWith("model-a did not reply: the API is paused for a benchmark", error, StringComparison.Ordinal);
        Assert.Contains("A benchmark on other pauses every model; until it ends the paused models answer 503.", error, StringComparison.Ordinal);
        Assert.Contains("Your message is kept. Nothing was generated.", error, StringComparison.Ordinal);
        Assert.DoesNotContain("mirbadllm is running", error, StringComparison.Ordinal);
        // The job's estimate, as the pause banner prints it: the viewer's own time once the script has run.
        var ends = cut.Find("[data-testid=chat-message-error] time");
        Assert.Equal((UiFormat.IsoUtc(window.EstimatedEnd), "hm", UiFormat.ClockTimeUtc(window.EstimatedEnd)), (ends.GetAttribute("datetime"), ends.GetAttribute("data-fmt"), ends.TextContent));
        Assert.Contains($"Press Retry when it has ended. It should end at about {UiFormat.ClockTimeUtc(window.EstimatedEnd)}. Your message is kept.",
            cut.Find("[data-testid=chat-message-error]").TextContent, StringComparison.Ordinal); // as written, with its spaces
        Assert.EndsWith($"It should end at about {UiFormat.ClockTimeUtc(window.EstimatedEnd)}.", cut.Find("[data-testid=chat-announcer]").TextContent, StringComparison.Ordinal);
        Assert.Equal("keep me", Words(cut.Find("[data-testid=chat-message-user]")));
        Assert.Equal(ObjectLinks.Paused(window), cut.Find("[data-testid=chat-failure-link]").GetAttribute("href"));
        Assert.Equal("See the job", Words(cut.Find("[data-testid=chat-failure-link]")));
        Assert.Equal("Retry", Words(cut.Find("[data-testid=chat-retry]")));
        Assert.StartsWith("model-a did not reply: the API is paused for a benchmark.", cut.Find("[data-testid=chat-announcer]").TextContent, StringComparison.Ordinal);
        Assert.Equal("first token — · — tok/s · prompt — / completion — tok · finish: —", cut.Find("[data-testid=chat-stats-1]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=chat-regenerate], [data-testid=chat-copy]"));
    }

    [Theory]
    [InlineData(ModelState.Stopped, "it is Stopped", "Start it on its page, then press Retry.", "Open the model")]
    [InlineData(ModelState.Failed, "it is Failed", "Its page says why it failed and what fixes it.", "Fix")]
    [InlineData(ModelState.Starting, "it is Starting", "It is still loading. Press Retry when it is Ready.", "Log")]
    public void AFailedReply_NamesTheStateTheModelIsInNow(ModelState now, string cause, string detail, string link)
    {
        var endpoints = ReadyEndpoints("model-a");
        var client = new StateChangingClient(() => endpoints[0] = endpoints[0] with { State = now });
        using var ctx = Context(endpoints, client);

        var cut = Send(ctx.Render<Chat>());

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-testid=chat-message-error]")));
        var error = Words(cut.Find("[data-testid=chat-message-error]"));
        Assert.StartsWith($"model-a did not reply: {cause}", error, StringComparison.Ordinal);
        Assert.Contains(detail, error, StringComparison.Ordinal);
        Assert.DoesNotContain("secret exception text", error, StringComparison.Ordinal);
        Assert.Equal(link, Words(cut.Find("[data-testid=chat-failure-link]")));
        Assert.Equal(now == ModelState.Starting ? ObjectLinks.ModelLogs("model-a") : ObjectLinks.Model("model-a"), cut.Find("[data-testid=chat-failure-link]").GetAttribute("href"));

        // The list is read at once, and the choice stays on the model that failed: Retry says what it waits for.
        Assert.NotEmpty(cut.FindAll("[data-testid=chat-not-ready-model-a]"));
        Assert.True(cut.Find("[data-testid=chat-retry]").HasAttribute("disabled"));
        Assert.Equal("needs a Ready chat model", cut.Find("[data-testid=chat-retry-why]").TextContent);
    }

    private sealed class StateChangingClient(Action change) : IChatClient
    {
        public async IAsyncEnumerable<ChatChunk> StreamAsync(ChatRequest request, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
        {
            await Task.Yield();
            change();
            if (request.Messages.Count > 0)
            {
                throw new InvalidOperationException("secret exception text");
            }

            yield break;
        }
    }

    public static TheoryData<Exception, string> OtherFailures => new()
    {
        { new HttpRequestException("secret exception text"), "its server did not answer" },
        { new TaskCanceledException("secret exception text"), "its server did not answer" },
        { new InvalidOperationException("secret exception text", new MirbadLLM.Agent.Contracts.AgentUnreachableException("secret exception text")), "its server did not answer" },
        { new InvalidOperationException("Upstream returned 400 for model 'model-a'. secret exception text"), "its server refused the request" },
    };

    [Theory]
    [MemberData(nameof(OtherFailures))]
    public void AFailedReply_TellsNoAnswerFromARefusal_NeverWithTheExceptionText_AndRetryAsksAgain(Exception thrown, string cause)
    {
        var client = new FakeChatClient { ThrowBeforeYielding = thrown };
        client.ChunksToYield.Add(new ChatChunk(Content: "second try"));
        using var ctx = Context(ReadyEndpoints("model-a"), client);

        var cut = Send(ctx.Render<Chat>(), "keep me");

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-testid=chat-message-error]")));
        Assert.StartsWith($"model-a did not reply: {cause}", Words(cut.Find("[data-testid=chat-message-error]")), StringComparison.Ordinal);
        Assert.DoesNotContain("secret exception text", cut.Markup, StringComparison.Ordinal);
        Assert.Equal(ObjectLinks.ModelLogs("model-a"), cut.Find("[data-testid=chat-failure-link]").GetAttribute("href"));

        client.ThrowBeforeYielding = null;
        cut.Find("[data-testid=chat-retry]").Click();

        cut.WaitForAssertion(() => Assert.Contains("second try", cut.Find("[data-testid=chat-message-assistant]").TextContent));
        Assert.Empty(cut.FindAll("[data-testid=chat-message-error]"));
        Assert.Equal(["keep me"], client.LastRequest!.Messages.Select(m => m.Content).ToArray()); // the kept message, once
        Assert.Single(cut.FindAll("[data-testid=chat-message-user]"));
    }

    // ---- New chat, and the conversation while other pages are visited ----

    [Fact]
    public void NewChat_IsOffWhileTheChatIsEmpty_AsksFirstWithTheNumberOfMessages_AndKeepsModelAndSettings()
    {
        // changes.md 2.42, review MO-26 and XC-03: New chat and its key cleared the conversation at once.
        var client = new ScriptedChatClient("reply");
        using var ctx = Context(ReadyEndpoints("model-a", "model-b"), client);
        ctx.Services.AddScoped<Toasts>();
        var cut = ctx.Render<Chat>();

        var off = cut.Find("[data-testid=chat-new]");
        Assert.True(off.HasAttribute("disabled"));
        Assert.Equal("the chat is empty", cut.Find($"#{off.GetAttribute("aria-describedby")}").TextContent);
        Assert.False(off.HasAttribute("aria-haspopup")); // nothing to open while it is off
        // The n key presses this button (js/shell.js); "asks" tells it that the button puts the question itself.
        Assert.Equal("new-chat", off.GetAttribute("data-shortcut"));
        Assert.True(off.HasAttribute("data-shortcut-asks"));

        cut.Find("[data-testid=chat-pick-model-b]").Click();
        cut.Find("[data-testid=chat-system-prompt]").Change("be brief");
        Send(cut);
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-testid=chat-copy]")));
        var on = cut.Find("[data-testid=chat-new]");
        Assert.False(on.HasAttribute("disabled"));
        Assert.Equal("dialog", on.GetAttribute("aria-haspopup"));
        Assert.Equal("new-chat", on.GetAttribute("data-shortcut"));
        Assert.True(on.HasAttribute("data-shortcut-asks"));
        Assert.Equal("false", cut.Find("[data-testid=chat-newchat]").GetAttribute("data-open"));

        on.Click();

        var dialog = cut.Find("[data-testid=chat-newchat]");
        Assert.Equal("true", dialog.GetAttribute("data-open"));
        Assert.Equal("Start a new chat?", dialog.QuerySelector("h2")!.TextContent);
        Assert.Equal("The 2 messages of this conversation are cleared and cannot be brought back. A reply that is still arriving is stopped.", Words(cut.Find("[data-testid=chat-newchat-body]")));
        Assert.Equal("Keep this chat", Words(cut.Find("[data-testid=chat-newchat-cancel]")));
        Assert.True(cut.Find("[data-testid=chat-newchat-cancel]").HasAttribute("autofocus"));
        Assert.Contains("c-btn--confirm-danger", cut.Find("[data-testid=chat-newchat-confirm]").ClassList);

        cut.Find("[data-testid=chat-newchat-cancel]").Click();

        Assert.Equal("false", cut.Find("[data-testid=chat-newchat]").GetAttribute("data-open"));
        Assert.Single(cut.FindAll("[data-testid=chat-message-assistant]"));

        cut.Find("[data-testid=chat-new]").Click();
        cut.Find("[data-testid=chat-newchat-confirm]").Click();

        Assert.Empty(cut.FindAll("[data-testid=chat-message-user], [data-testid=chat-message-assistant]"));
        Assert.NotEmpty(cut.FindAll("[data-testid=chat-empty]"));
        Assert.True(cut.Find("[data-testid=chat-new]").HasAttribute("disabled"));
        Assert.Equal("true", cut.Find("[data-testid=chat-pick-model-b]").GetAttribute("aria-pressed"));
        Assert.Equal("be brief", cut.Find("[data-testid=chat-system-prompt]").GetAttribute("value"));
        Assert.Equal("New chat started. The model and the settings are unchanged.", Words(cut.Find("[data-testid=toast]")));
    }

    [Fact]
    public void NewChat_StopsAReplyThatIsStillArriving_AndTheNextReplyIsNotEndedByIt()
    {
        var gated = new GatedChatClient();
        using var ctx = Context(ReadyEndpoints("model-a"), gated);
        var session = new ChatSession();
        ctx.Services.AddSingleton(session);
        var cut = Send(ctx.Render<Chat>());
        cut.WaitForAssertion(() => Assert.True(session.Sending));

        cut.Find("[data-testid=chat-new]").Click();
        cut.Find("[data-testid=chat-newchat-confirm]").Click();

        Assert.False(session.Sending);
        Assert.Empty(session.Messages);
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-testid=chat-send]")));
        Assert.Null(session.Announcement); // the stopped stream says nothing into the new chat
    }

    [Fact]
    public async Task TheConversationTheModelAndTheSettings_AreStillThereAfterAVisitToAnotherPage()
    {
        var client = new ScriptedChatClient("kept reply");
        using var ctx = Context(ReadyEndpoints("model-a", "model-b"), client);
        ctx.Services.AddScoped<ChatSession>(); // one per browser tab, as in Program.cs
        var first = ctx.Render<Chat>();
        first.Find("[data-testid=chat-pick-model-b]").Click();
        first.Find("[data-testid=chat-max-tokens]").Change("256");
        Send(first, "remember me");
        first.WaitForAssertion(() => Assert.NotEmpty(first.FindAll("[data-testid=chat-copy]")));
        first.Find("[data-testid=chat-input]").Input("half a thought");

        await ctx.DisposeComponentsAsync(); // the user opens another page

        var back = ctx.Render<Chat>();

        Assert.Equal("remember me", Words(back.Find("[data-testid=chat-message-user]")));
        Assert.Contains("kept reply", back.Find("[data-testid=chat-message-assistant]").TextContent, StringComparison.Ordinal);
        Assert.Equal("true", back.Find("[data-testid=chat-pick-model-b]").GetAttribute("aria-pressed"));
        Assert.Equal("256", back.Find("[data-testid=chat-max-tokens]").GetAttribute("value"));
        Assert.Equal("half a thought", back.Find("[data-testid=chat-input]").GetAttribute("value"));
        Assert.False(back.Find("[data-testid=chat-new]").HasAttribute("disabled"));
    }

    [Fact]
    public async Task AReplyThatIsStillArriving_KeepsArrivingWhileTheUserIsOnAnotherPage()
    {
        var gated = new GatedChatClient();
        using var ctx = Context(ReadyEndpoints("model-a"), gated);
        ctx.Services.AddScoped<ChatSession>();
        var first = Send(ctx.Render<Chat>());
        first.WaitForAssertion(() => Assert.Contains("Hel", first.Find("[data-testid=chat-message-assistant]").TextContent));

        await ctx.DisposeComponentsAsync(); // leaving does not stop it
        var session = ctx.Services.GetRequiredService<ChatSession>();
        Assert.True(session.Sending);

        var back = ctx.Render<Chat>(); // back while it still arrives: Stop is offered
        Assert.NotEmpty(back.FindAll("[data-testid=chat-stop]"));
        Assert.Equal("Replying", Words(back.Find("[data-testid=chat-replying]")));

        gated.Release.SetResult();

        back.WaitForAssertion(() => Assert.Contains("Hello there", back.Find("[data-testid=chat-message-assistant]").TextContent));
        Assert.False(session.Sending);
        Assert.Empty(back.FindAll("[data-testid=chat-stopped]"));
        Assert.Contains("finish: stop", back.Find("[data-testid=chat-stats-1]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AReplyFinishesWhileNoPlaygroundIsOpen_AndTheSessionEndingStopsOne()
    {
        var gated = new GatedChatClient();
        using var session = new ChatSession();
        var send = new ChatSend("model-a", RuntimeKind.Vllm, null, _ => Task.FromResult(ChatFailures.Refused("model-a", null)));

        var running = session.SendAsync(gated, send, "hi");
        gated.Release.SetResult();
        await running;

        Assert.Equal("Hello there", session.Messages[1].Content);
        Assert.False(session.Messages[1].Stopped);

        // The circuit ends (the tab closes): a reply that still arrives is cancelled.
        var second = new GatedChatClient();
        var stopped = session.SendAsync(second, send, "again");
        session.Dispose();
        await stopped;

        Assert.True(session.Messages[3].Stopped);
    }

    // ---- images ----

    private static readonly ModelDefinition[] VisionAndText =
    [
        new() { Id = "v", ServedName = "vision-model", ModelPath = "v", Tags = [ModelTags.Vision] },
        new() { Id = "t", ServedName = "text-model", ModelPath = "t" },
    ];

    private static readonly ModelEndpoint[] VisionAndTextEndpoints =
    [
        new("v", "vision-model", new Uri("http://v/"), ModelState.Ready),
        new("t", "text-model", new Uri("http://t/"), ModelState.Ready),
    ];

    [Fact]
    public void TheImageButton_IsShownForEveryModel_OffWithItsReasonForATextOnlyModel()
    {
        // changes.md 2.46: the button was absent for a text-only model.
        using var ctx = Context(VisionAndTextEndpoints, models: VisionAndText);
        var cut = ctx.Render<Chat>();

        cut.Find("[data-testid=chat-pick-t]").Click();

        var off = cut.Find("[data-testid=chat-attach-button]");
        Assert.Equal("BUTTON", off.TagName);
        Assert.True(off.HasAttribute("disabled"));
        Assert.Equal("chat-image-reason", off.GetAttribute("aria-describedby"));
        Assert.Equal("No images: text-only model", cut.Find("#chat-image-reason").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=chat-attach]"));

        cut.Find("[data-testid=chat-pick-v]").Click();

        Assert.Equal("LABEL", cut.Find("[data-testid=chat-attach-button]").TagName);
        Assert.Equal("image/png,image/jpeg,image/webp,image/gif", cut.Find("[data-testid=chat-attach]").GetAttribute("accept"));
        Assert.Equal("This model reads images: up to 4, 8 MB each.", cut.Find("[data-testid=chat-image-note]").TextContent);
        Assert.Empty(cut.FindAll("#chat-image-reason"));
    }

    [Fact]
    public void AVisionModelTakesAnImageAndSendsIt()
    {
        var client = new FakeChatClient();
        using var ctx = Context(VisionAndTextEndpoints, client, VisionAndText);
        var cut = ctx.Render<Chat>();
        cut.Find("[data-testid=chat-pick-v]").Click();

        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary([1, 2, 3], "cat.png", contentType: "image/png"));

        Assert.Equal("cat.png · 1 KB", Words(cut.Find("[data-testid=chat-attachments] li")));
        Assert.Equal("Remove cat.png", cut.Find("[data-testid=chat-attachment-remove]").GetAttribute("aria-label"));
        Assert.Equal("1 of 4 images", cut.Find("[data-testid=chat-attachment-count]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=chat-error]"));

        // An image alone can be sent.
        cut.Find("[data-testid=chat-send]").Click();

        cut.WaitForAssertion(() => Assert.NotNull(client.LastRequest));
        Assert.Equal(["data:image/png;base64,AQID"], client.LastRequest!.Messages[^1].Images);
        Assert.Empty(cut.FindAll("[data-testid=chat-attachments]"));
        Assert.Equal("cat.png", cut.Find("[data-testid=chat-message-images] img").GetAttribute("alt"));
        Assert.Equal("cat.png · 1 KB", Words(cut.Find("[data-testid=chat-message-images]")));
    }

    [Fact]
    public void MoreFilesThanTheLimit_AttachTheFirstFour_AndNameEveryOtherFileWithItsReason()
    {
        // Review D-03: asking the browser for at most four files threw before any check, and the page stopped.
        using var ctx = Context(VisionAndTextEndpoints, models: VisionAndText);
        var cut = ctx.Render<Chat>();
        cut.Find("[data-testid=chat-pick-v]").Click();

        cut.FindComponent<InputFile>().UploadFiles(
            InputFileContent.CreateFromBinary([1], "scan-1.png", contentType: "image/png"),
            InputFileContent.CreateFromBinary([1], "notes.txt", contentType: "text/plain"),
            InputFileContent.CreateFromBinary([1], "scan-2.jpg", contentType: "image/jpeg"),
            InputFileContent.CreateFromBinary(new byte[(8 * 1024 * 1024) + 1], "huge.png", contentType: "image/png"),
            InputFileContent.CreateFromBinary([1], "photo.tiff", contentType: "image/tiff"),
            InputFileContent.CreateFromBinary([1], "scan-3.webp", contentType: "image/webp"),
            InputFileContent.CreateFromBinary([1], "scan-4.gif", contentType: "image/gif"),
            InputFileContent.CreateFromBinary([1], "scan-5.png", contentType: "image/png"));

        Assert.Equal(["scan-1.png", "scan-2.jpg", "scan-3.webp", "scan-4.gif"], cut.FindAll("[data-testid=chat-attachments] li .c-tag").Select(t => t.TextContent.Split(' ')[0]).ToArray());
        Assert.Equal("4 of 4 images", cut.Find("[data-testid=chat-attachment-count]").TextContent);
        var notice = Words(cut.Find("[data-testid=chat-error]"));
        Assert.StartsWith("4 of 8 files were not attached", notice, StringComparison.Ordinal);
        Assert.Contains("notes.txt: only PNG, JPEG, WebP or GIF can be sent.", notice, StringComparison.Ordinal);
        Assert.Contains("huge.png (8.0 MB): over the limit of 8 MB.", notice, StringComparison.Ordinal);
        Assert.Contains("photo.tiff: only PNG, JPEG, WebP or GIF can be sent.", notice, StringComparison.Ordinal);
        Assert.Contains("scan-5.png: a message takes up to 4 images.", notice, StringComparison.Ordinal);
        Assert.EndsWith("The 4 above are attached.", notice, StringComparison.Ordinal);
        Assert.Equal("status", cut.Find("[data-testid=chat-error]").GetAttribute("role")); // read out when it appears

        // Each image has its own remove button; the page goes on.
        cut.FindAll("[data-testid=chat-attachment-remove]")[3].Click();

        Assert.Equal("3 of 4 images", cut.Find("[data-testid=chat-attachment-count]").TextContent);
    }

    // ---- why Send is off ----

    [Fact]
    public void Send_SaysInVisibleTextWhyItIsOff_AndTheSuggestedPromptFillsTheMessage()
    {
        using var ctx = Context(VisionAndTextEndpoints, models: VisionAndText);
        var cut = ctx.Render<Chat>();

        // 1. nothing typed
        cut.Find("[data-testid=chat-pick-v]").Click();
        var send = cut.Find("[data-testid=chat-send]");
        Assert.True(send.HasAttribute("disabled"));
        Assert.Equal("chat-send-reason", send.GetAttribute("aria-describedby"));
        Assert.Equal("Type a message to send.", cut.Find("#chat-send-reason").TextContent);
        Assert.Contains("c-why-off", cut.Find("#chat-send-reason").ClassList);
        Assert.Contains("Enter sends · Shift+Enter adds a line", cut.Find("[data-testid=chat-main]").TextContent, StringComparison.Ordinal);

        // 2. images waiting and a model that reads none
        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary([1], "cat.png", contentType: "image/png"));
        Assert.False(cut.Find("[data-testid=chat-send]").HasAttribute("disabled"));
        cut.Find("[data-testid=chat-pick-t]").Click();
        Assert.True(cut.Find("[data-testid=chat-send]").HasAttribute("disabled"));
        Assert.Equal("This model reads no images. Remove them, or choose a model that reads text and images.", cut.Find("#chat-send-reason").TextContent);
        cut.Find("[data-testid=chat-attachment-remove]").Click();

        // 3. and 4. (no model chosen, no Ready chat model) are in the tests of the model list above.
        Assert.Equal("Type a message to send.", cut.Find("#chat-send-reason").TextContent);
        Assert.StartsWith("Check a model before you hand it out", Words(cut.Find("[data-testid=chat-empty]")), StringComparison.Ordinal);
        Assert.Contains($"A first prompt: \"{Chat.SuggestedPrompt}\"", Words(cut.Find("[data-testid=chat-empty]")), StringComparison.Ordinal);

        cut.Find("[data-testid=chat-suggestion]").Click();

        Assert.Equal(Chat.SuggestedPrompt, cut.Find("[data-testid=chat-input]").GetAttribute("value"));
        Assert.False(cut.Find("[data-testid=chat-send]").HasAttribute("disabled"));
        Assert.Empty(cut.FindAll("[data-testid=chat-send-reason]"));
    }

    [Fact]
    public async Task EnterKeySendsTheFieldsCurrentTextEvenBeforeTheServerSawIt()
    {
        var client = new FakeChatClient();
        client.ChunksToYield.Add(new ChatChunk(Content: "ok"));
        using var ctx = Context(ReadyEndpoints("model-a"), client);
        var cut = ctx.Render<Chat>(parameters => parameters.AddCascadingValue(new DefaultHttpContext()));

        // The JS Enter handler hands over the textarea's value; no input/change event reached the server.
        await cut.InvokeAsync(() => cut.Instance.SendFromJsAsync("typed then Enter"));

        cut.WaitForAssertion(() => Assert.NotNull(client.LastRequest));
        Assert.Equal("typed then Enter", client.LastRequest!.Messages[^1].Content);
    }

    // ---- settings ----

    [Fact]
    public void TheSettingsAreAlwaysOpen_WithTheirDefaults_AndEveryControlIsLabelled()
    {
        // changes.md 2.38: below 1200 px they were behind a toggle.
        using var ctx = Context(ReadyEndpoints("model-a"));

        var cut = ctx.Render<Chat>();

        Assert.Empty(cut.FindAll("[data-testid=chat-settings-toggle]"));
        var settings = cut.Find("[data-testid=chat-settings]");
        Assert.Contains("sent with every message", settings.TextContent, StringComparison.Ordinal);
        Assert.Contains("Settings and the chosen model stay when you start a new chat.", settings.TextContent, StringComparison.Ordinal);
        var temperature = cut.Find("[data-testid=chat-temperature]");
        Assert.Equal(("0", "2", "0.05", "0.7"), (temperature.GetAttribute("min"), temperature.GetAttribute("max"), temperature.GetAttribute("step"), temperature.GetAttribute("value")));
        Assert.Equal("0.70", cut.Find("[data-testid=chat-temperature-value]").TextContent);
        Assert.Equal("1024", cut.Find("[data-testid=chat-max-tokens]").GetAttribute("value"));
        Assert.Equal("1", cut.Find("[data-testid=chat-max-tokens]").GetAttribute("min"));
        var thinking = cut.Find("[data-testid=chat-thinking]");
        Assert.Equal(("switch", "false"), (thinking.GetAttribute("role"), thinking.GetAttribute("aria-checked")));
        Assert.Equal("", cut.Find("[data-testid=chat-system-prompt]").GetAttribute("value") ?? "");

        foreach (var control in cut.FindAll("input:not([type=file]), select, textarea"))
        {
            string id = control.GetAttribute("id") ?? "";
            Assert.True(id.Length > 0 && cut.FindAll($"label[for='{id}']").Count > 0, $"Unlabelled control: {control.OuterHtml}");
        }

        var conversation = cut.Find("[data-testid=chat-conversation]");
        Assert.Equal(("log", "polite", "chat-conversation"), (conversation.GetAttribute("role"), conversation.GetAttribute("aria-live"), conversation.Id));
        Assert.Equal("sent through /v1", cut.Find("[data-testid=page-stamp]").TextContent);
        Assert.Equal("access", cut.Find("[data-testid=chat-connect]").GetAttribute("href"));
    }

    [Fact]
    public void MaxTokens_IsBoundedByTheContextOfTheChosenModel_WhenThatIsKnown()
    {
        // changes.md 2.41: it had no upper bound.
        using var ctx = Context(
            [new("s", "small", new Uri("http://s/"), ModelState.Ready), new("u", "unknown", new Uri("http://u/"), ModelState.Ready)],
            models: [new ModelDefinition { Id = "s", ServedName = "small", ModelPath = "s", MaxModelLen = 4096 }]);
        var cut = ctx.Render<Chat>();
        cut.Find("[data-testid=chat-input]").Input("hi");

        Assert.Equal("4096", cut.Find("[data-testid=chat-max-tokens]").GetAttribute("max"));
        Assert.Equal("1 to 4,096, the context of small.", cut.Find("[data-testid=chat-max-tokens-hint]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=chat-max-tokens-error]"));

        cut.Find("[data-testid=chat-max-tokens]").Change("5000");

        Assert.Equal("Max tokens must be 1 to 4,096: small has no larger context.", Words(cut.Find("[data-testid=chat-max-tokens-error]")));
        Assert.Equal("true", cut.Find("[data-testid=chat-max-tokens]").GetAttribute("aria-invalid"));
        Assert.True(cut.Find("[data-testid=chat-send]").HasAttribute("disabled"));
        Assert.Equal("Max tokens must be 1 to 4,096: small has no larger context.", cut.Find("#chat-send-reason").TextContent);

        // A model whose definition the console cannot read: the product does not know its context and checks no upper limit.
        cut.Find("[data-testid=chat-pick-u]").Click();

        Assert.False(cut.Find("[data-testid=chat-max-tokens]").HasAttribute("max"));
        Assert.Equal("At least 1. The context of unknown is not known here, so no upper limit is checked.", cut.Find("[data-testid=chat-max-tokens-hint]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=chat-max-tokens-error]"));
        Assert.False(cut.Find("[data-testid=chat-send]").HasAttribute("disabled"));

        cut.Find("[data-testid=chat-max-tokens]").Change("0");

        Assert.Equal("Max tokens must be at least 1.", Words(cut.Find("[data-testid=chat-max-tokens-error]")));
        Assert.True(cut.Find("[data-testid=chat-send]").HasAttribute("disabled"));
    }

    [Fact]
    public void ThinkingOff_OnAModelThatAlwaysThinks_SaysSo()
    {
        using var ctx = Context(
            [new("g", "Muse-Glimmer-1.5", new Uri("http://g/"), ModelState.Ready)], new FakeChatClient(),
            [new ModelDefinition { Id = "g", ServedName = "Muse-Glimmer-1.5", ModelPath = "g", Runtime = RuntimeKind.Basalt, Tags = [ModelTags.Reasoning], Basalt = new BasaltSettings { ModelFile = "g.basalt" } }]);
        var cut = ctx.Render<Chat>();

        Assert.Contains("cannot turn thinking off", cut.Find("[data-testid=chat-always-thinks]").TextContent, StringComparison.Ordinal);
        cut.Find("[data-testid=chat-thinking]").Click();
        Assert.Empty(cut.FindAll("[data-testid=chat-always-thinks]"));
    }

    [Fact]
    public void ReasoningEffort_IsOfferedWhileThinkingIsOnAndTheModelHasADefaultEffort_AndIsSent()
    {
        var client = new FakeChatClient();
        client.ChunksToYield.Add(new ChatChunk(Content: "ok"));
        using var ctx = Context(
            [new("r", "reasoner", new Uri("http://r/"), ModelState.Ready)], client,
            [new ModelDefinition { Id = "r", ServedName = "reasoner", ModelPath = "r", Tags = [ModelTags.Reasoning], DefaultReasoningEffort = "medium" }]);
        var cut = ctx.Render<Chat>();

        var effort = cut.Find("[data-testid=chat-effort]");
        Assert.True(effort.HasAttribute("disabled"));
        Assert.Equal("Offered while Thinking is on and the model has a default effort.", cut.Find($"#{effort.GetAttribute("aria-describedby")}").TextContent);

        cut.Find("[data-testid=chat-thinking]").Click();

        Assert.Equal("true", cut.Find("[data-testid=chat-thinking]").GetAttribute("aria-checked"));
        effort = cut.Find("[data-testid=chat-effort]");
        Assert.False(effort.HasAttribute("disabled"));
        Assert.Equal(["Model default (medium)", .. ReasoningEffort.Levels], effort.QuerySelectorAll("option").Select(o => o.TextContent).ToArray());

        effort.Change("high");
        Send(cut);

        cut.WaitForAssertion(() => Assert.NotNull(client.LastRequest));
        Assert.True(client.LastRequest!.EnableThinking);
        Assert.Equal("high", client.LastRequest.Effort);
    }
}
