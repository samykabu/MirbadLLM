using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Router;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The "Stable names" card, the second view of Models in option C's look (each name, its mode, its ordered list, which
/// model answers now and why; add, edit and delete through the product's dialogs, with the outcome as a toast), and
/// the stable names offered by the Playground and Connect pages.
/// </summary>
public sealed class StableNamesCardTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mirbadllm-stable-card-" + Guid.NewGuid().ToString("N"));
    private readonly BunitContext _ctx = new();
    private readonly StableNameStore _store;
    private readonly List<AuditRecord> _audit = [];
    private readonly Toasts _toasts = new();
    private readonly FakeModelEndpointResolver _resolver;

    private static readonly ModelDefinition[] Models =
    [
        new() { Id = "a", ServedName = "qwen-a", ModelPath = "a", Tags = [ModelTags.Reasoning] },
        new() { Id = "b", ServedName = "qwen-b", ModelPath = "b" },
        new() { Id = "c", ServedName = "qwen-c", ModelPath = "c" },
    ];

    public StableNamesCardTests()
    {
        _store = new StableNameStore(Path.Combine(_root, StableNameStore.FileName));
        _ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var registry = new FakeModelRegistry(Models);
        _ctx.Services.AddSingleton<IModelRegistry>(registry);
        _resolver = new FakeModelEndpointResolver(
        [
            new("a", "qwen-a", new Uri("http://a/"), ModelState.Stopped),
            new("b", "qwen-b", new Uri("http://b/"), ModelState.Ready),
            new("c", "qwen-c", new Uri("http://c/"), ModelState.Ready),
        ]);
        _ctx.Services.AddSingleton<IModelEndpointResolver>(_resolver);
        _ctx.Services.AddSingleton(_toasts);
        _ctx.Services.AddSingleton(Options.Create(new MirbadLLMOptions()));
        _ctx.Services.AddSingleton<IStableNames>(_store);
        _ctx.Services.AddSingleton(new StableNameRouter(new RouterStats(), _store));
        _ctx.Services.AddSingleton(new StableNameSettings(_store, registry, new ListAudit(_audit)));
    }

    public void Dispose()
    {
        _ctx.Dispose();
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    // Inside a rebuilt page, as on Models: the shared parts draw option C.
    private IRenderedComponent<StableNamesCard> Render() => _ctx.Render<StableNamesCard>(p => p.Add(c => c.Models, Models).AddCascadingValue(UiKit.C));

    private static string Text(IRenderedComponent<StableNamesCard> cut, string testId) =>
        string.Join(' ', cut.Find($"[data-testid={testId}]").TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    [Fact]
    public void ShowsEachName_ItsMode_ItsOrderedList_AndWhichModelAnswersNowAndWhy()
    {
        _store.Write(
        [
            new StableName { Name = "home", Models = ["a", "b", "c"] },
            new StableName { Name = "spread", Models = ["c", "b"], Mode = StableNameMode.Balance },
            new StableName { Name = "cold", Models = ["a"], Mode = StableNameMode.Balance, Balancing = StableNameBalancing.RoundRobin, KeepConversation = false },
        ]);

        var cut = Render();

        Assert.Equal("Failover", Text(cut, "stable-name-mode-home"));
        Assert.Equal(["qwen-a Stopped", "qwen-b Ready", "qwen-c Ready"], cut.FindAll("[data-testid=stable-name-models-home] li").Select(li => li.TextContent.Trim()));
        Assert.Equal("qwen-b: first Ready", Text(cut, "stable-name-answers-home"));
        Assert.Equal("Balance · least busy · keeps conversations", Text(cut, "stable-name-mode-spread"));
        Assert.Equal("balancing over 2 Ready: qwen-c, qwen-b", Text(cut, "stable-name-answers-spread"));
        Assert.Equal("Balance · round robin", Text(cut, "stable-name-mode-cold"));
        Assert.Equal("Nothing Ready: requests get 503", Text(cut, "stable-name-answers-cold"));
        Assert.Equal("models/a/overview", cut.Find("[data-testid=stable-name-models-home] a").GetAttribute("href"));

        // Option C: one card with the names as a table; a name that answers 503 reads as failed, in words and colour.
        Assert.NotNull(cut.Find("section.c-card[data-testid=stable-names] table.c-tbl[data-testid=stable-names-table]"));
        Assert.Contains("c-bad-t", cut.Find("[data-testid=stable-name-answers-cold]").ClassName, StringComparison.Ordinal);
        Assert.Null(cut.Find("[data-testid=stable-name-answers-home]").GetAttribute("class"));
        Assert.Equal(["Edit home", "Delete home"], cut.FindAll("[data-testid=stable-name-row-home] button").Select(b => b.GetAttribute("aria-label")));
        Assert.All(cut.FindAll("[data-testid=stable-name-row-home] button"), b => Assert.Equal("dialog", b.GetAttribute("aria-haspopup")));
        // A phone hides the Mode and Models columns (c-p2), so the name's own cell says both there.
        Assert.Equal("Failover · 1. qwen-a Stopped, 2. qwen-b Ready, 3. qwen-c Ready", Text(cut, "stable-name-phone-home"));
        Assert.Equal("Balance · round robin · 1. qwen-a Stopped", Text(cut, "stable-name-phone-cold"));
        Assert.NotNull(cut.Find("[data-testid=stable-name-add]")); // with names, Add is the card's header action
    }

    [Fact]
    public void WhenTheModelsStateCannotBeRead_TheCardSaysSo_WithoutTheExceptionText_AndReadAgainBringsItBack()
    {
        _store.Write([new StableName { Name = "home", Models = ["a", "b"] }]);
        _resolver.ListFailure = new InvalidOperationException("secret-host:8443 refused the connection");

        var cut = Render();

        Assert.Contains("The stable names were not read", Text(cut, "stable-names-error"), StringComparison.Ordinal);
        Assert.DoesNotContain("secret-host", cut.Markup, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=stable-names-table]"));

        _resolver.ListFailure = null;
        cut.Find("[data-testid=stable-names-read-again]").Click();

        Assert.Equal("qwen-b: first Ready", Text(cut, "stable-name-answers-home"));
    }

    [Fact]
    public void WithNoNames_SaysWhatAStableNameIsFor()
    {
        var cut = Render();

        // The empty state replaces the table, says what a stable name is for and offers the next step.
        Assert.Contains("No stable name yet", Text(cut, "stable-names-empty"), StringComparison.Ordinal);
        Assert.Contains("for example home, then change the model behind it here", Text(cut, "stable-names-empty"), StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=stable-names-table]"));
        Assert.Empty(cut.FindAll("[data-testid=stable-name-add]")); // one "Add stable name" in the empty card, not two
        cut.Find("[data-testid=stable-names-empty-add]").Click();
        Assert.Equal("true", cut.Find("[data-testid=stable-name-dialog]").GetAttribute("data-open"));
    }

    [Fact]
    public void Add_TakesAName_ModelsInTheChosenOrder_AndSavesAudited()
    {
        var cut = Render();
        cut.Find("[data-testid=stable-names-empty-add]").Click();
        Assert.Equal("true", cut.Find("[data-testid=stable-name-dialog]").GetAttribute("data-open"));
        Assert.True(cut.Find("[data-testid=stable-name-dialog-confirm]").HasAttribute("disabled")); // no name, no model yet
        Assert.Equal("Give it a name", Text(cut, "stable-name-dialog-why")); // the button that is off says what turns it on

        cut.Find("[data-testid=stable-name-name]").Input("home");
        cut.Find("[data-testid=stable-name-pick]").Change("b");
        cut.Find("[data-testid=stable-name-pick]").Change("a");
        cut.Find("[data-testid=stable-name-pick]").Change("c");
        // A move that is not possible is not drawn: the first has no "up", the last no "down".
        Assert.Empty(cut.FindAll("[data-testid=stable-name-up-b]"));
        Assert.Empty(cut.FindAll("[data-testid=stable-name-down-c]"));
        cut.Find("[data-testid=stable-name-up-a]").Click();     // a, b, c
        cut.Find("[data-testid=stable-name-down-b]").Click();   // a, c, b
        cut.Find("[data-testid=stable-name-remove-c]").Click(); // a, b
        Assert.Equal(["qwen-c"], cut.Find("[data-testid=stable-name-pick]").QuerySelectorAll("option").Skip(1).Select(o => o.TextContent));
        cut.Find("[data-testid=stable-name-dialog-confirm]").Click();

        var saved = Assert.Single(_store.List());
        Assert.Equal(("home", StableNameMode.Failover), (saved.Name, saved.Mode));
        Assert.Equal(["a", "b"], saved.Models);
        Assert.Equal("false", cut.Find("[data-testid=stable-name-dialog]").GetAttribute("data-open"));
        Assert.Equal("qwen-b: first Ready", Text(cut, "stable-name-answers-home"));
        var line = Assert.Single(_audit);
        Assert.Equal((AuditActions.StableNames, "home", AuditResults.Succeeded), (line.Action, line.Target, line.Result));
        Assert.Equal("Stable name home added. It applies to the next request.", Assert.Single(_toasts.Entries).Outcome.Text);
    }

    [Fact]
    public void Add_ARefusedName_IsExplainedInTheDialog_AndNothingIsSaved()
    {
        _store.Write([new StableName { Name = "home", Models = ["a"] }]);
        var cut = Render();
        cut.Find("[data-testid=stable-name-add]").Click();
        cut.Find("[data-testid=stable-name-pick]").Change("b");

        cut.Find("[data-testid=stable-name-name]").Input("qwen-a");
        cut.Find("[data-testid=stable-name-dialog-confirm]").Click();
        Assert.Contains("is the served name of model 'a'", Text(cut, "stable-name-dialog-refusal"), StringComparison.Ordinal);

        cut.Find("[data-testid=stable-name-name]").Input("Home");
        cut.Find("[data-testid=stable-name-dialog-confirm]").Click();
        Assert.Equal("There is already a stable name 'Home'.", Text(cut, "stable-name-dialog-refusal"));
        Assert.Equal("alert", cut.Find("[data-testid=stable-name-dialog-refusal]").GetAttribute("role"));
        Assert.Empty(_toasts.Entries);

        Assert.Equal("true", cut.Find("[data-testid=stable-name-dialog]").GetAttribute("data-open"));
        Assert.Equal(["a"], Assert.Single(_store.List()).Models);
    }

    [Fact]
    public void Edit_KeepsTheName_AndBalanceOffersItsAlgorithmAndKeepingConversations()
    {
        _store.Write([new StableName { Name = "home", Models = ["a", "b"] }]);
        var cut = Render();
        cut.Find("[data-testid=stable-name-edit-home]").Click();

        // The name cannot change, and the text tied to the field says why.
        var name = cut.Find("[data-testid=stable-name-name]");
        Assert.True(name.HasAttribute("disabled"));
        Assert.StartsWith("Clients are set up with this name, so it stays.", cut.Find($"#{name.GetAttribute("aria-describedby")}").TextContent.Trim(), StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=stable-name-balancing]"));
        cut.Find("[data-testid=stable-name-mode]").Change(nameof(StableNameMode.Balance));
        Assert.True(cut.Find("[data-testid=stable-name-keep]").HasAttribute("checked")); // on by default
        cut.Find("[data-testid=stable-name-balancing]").Change(nameof(StableNameBalancing.RoundRobin));
        cut.Find("[data-testid=stable-name-keep]").Change(false);
        cut.Find("[data-testid=stable-name-remove-a]").Click();
        cut.Find("[data-testid=stable-name-dialog-confirm]").Click();

        var saved = Assert.Single(_store.List());
        Assert.Equal((StableNameMode.Balance, StableNameBalancing.RoundRobin, false), (saved.Mode, saved.Balancing, saved.KeepConversation));
        Assert.Equal(["b"], saved.Models);
        Assert.Equal("Balance · round robin", Text(cut, "stable-name-mode-home"));
    }

    [Fact]
    public void Edit_WithTheListEmptied_CannotBeSaved()
    {
        _store.Write([new StableName { Name = "home", Models = ["a"] }]);
        var cut = Render();
        cut.Find("[data-testid=stable-name-edit-home]").Click();

        cut.Find("[data-testid=stable-name-remove-a]").Click();

        Assert.True(cut.Find("[data-testid=stable-name-dialog-confirm]").HasAttribute("disabled"));
        Assert.Equal("Add at least one model.", Text(cut, "stable-name-list-empty"));
        Assert.Equal("Add at least one model", Text(cut, "stable-name-dialog-why"));
    }

    [Fact]
    public void Delete_AsksFirst_AndOnlyTheConfirmationDeletes()
    {
        _store.Write([new StableName { Name = "home", Models = ["a"] }, new StableName { Name = "other", Models = ["b"] }]);
        var cut = Render();

        cut.Find("[data-testid=stable-name-delete-home]").Click();

        Assert.Equal("true", cut.Find("[data-testid=stable-name-delete-dialog]").GetAttribute("data-open"));
        Assert.Contains("Clients that send home as their model get 404", Text(cut, "stable-name-delete-body"), StringComparison.Ordinal);
        Assert.Equal(2, _store.List().Count);

        cut.Find("[data-testid=stable-name-delete-dialog-cancel]").Click();
        Assert.Equal(2, _store.List().Count);

        cut.Find("[data-testid=stable-name-delete-home]").Click();
        cut.Find("[data-testid=stable-name-delete-dialog-confirm]").Click();

        Assert.Equal("other", Assert.Single(_store.List()).Name);
        Assert.Empty(cut.FindAll("[data-testid=stable-name-row-home]"));
        Assert.Equal("deleted", Assert.Single(_audit).Detail);
        Assert.Equal("Stable name home deleted. Clients that send it get 404.", Assert.Single(_toasts.Entries).Outcome.Text);
        Assert.Equal("false", cut.Find("[data-testid=stable-name-delete-dialog]").GetAttribute("data-open"));
    }

    // ---- The pages ----

    [Fact]
    public void TheModelsPage_HasStableNamesAsItsSecondView_SoTheScreenKeepsItsHeight()
    {
        _store.Write([new StableName { Name = "home", Models = ["b"] }, new StableName { Name = "cold", Models = ["a"] }]);
        _ctx.Services.AddSingleton<IModelRuntime>(new FakeModelRuntime());
        _ctx.Services.AddSingleton<IMemoryProbe>(new FakeMemoryProbe(new MemorySnapshot(128, 90)));
        _ctx.Services.AddSingleton<IModelMetricsReader>(new FakeModelMetricsReader());
        var nav = _ctx.Services.GetRequiredService<NavigationManager>();

        var cut = _ctx.Render<Models>();

        // The switch names both views with their counts, and says that a name answers nobody now.
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=models-table]")));
        Assert.Equal("Models · 3", cut.Find("[data-testid=models-view-models]").TextContent.Trim());
        Assert.Equal("true", cut.Find("[data-testid=models-view-models]").GetAttribute("aria-pressed"));
        Assert.StartsWith("Stable names · 2", cut.Find("[data-testid=models-view-names]").TextContent.Trim(), StringComparison.Ordinal);
        Assert.Equal("1 get 503", cut.Find("[data-testid=models-view-names-503]").TextContent.Trim());
        Assert.Empty(cut.FindAll("[data-testid=stable-names]"));

        cut.Find("[data-testid=models-view-names]").Click();

        // One of the two is drawn, in the same place.
        Assert.Contains("qwen-b: first Ready", cut.Find("[data-testid=stable-name-answers-home]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=models-table]"));
        Assert.Equal("true", cut.Find("[data-testid=models-view-names]").GetAttribute("aria-pressed"));
        Assert.EndsWith("?view=names", nav.Uri, StringComparison.Ordinal);

        // A change on the card is counted by the switch at once.
        cut.Find("[data-testid=stable-name-delete-cold]").Click();
        cut.Find("[data-testid=stable-name-delete-dialog-confirm]").Click();
        cut.WaitForAssertion(() => Assert.Equal("Stable names · 1", cut.Find("[data-testid=models-view-names]").TextContent.Trim()));

        cut.Find("[data-testid=models-view-models]").Click();
        Assert.NotNull(cut.Find("[data-testid=models-table]"));
        Assert.DoesNotContain("view=", nav.Uri, StringComparison.Ordinal);
    }

    [Fact]
    public void TheModelsPage_OpensOnTheStableNamesView_FromItsAddress_AndHasNoSwitchWithoutTheFeature()
    {
        _store.Write([new StableName { Name = "home", Models = ["b"] }]);
        _ctx.Services.AddSingleton<IModelRuntime>(new FakeModelRuntime());
        _ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("models?view=names");

        var cut = _ctx.Render<Models>();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=stable-names-table]")));
        Assert.Empty(cut.FindAll("[data-testid=models-table]"));

        // A controller without stable names: the same address shows the models, and no switch is drawn.
        using var plain = new BunitContext();
        plain.JSInterop.Mode = JSRuntimeMode.Loose;
        plain.Services.AddSingleton<IModelRegistry>(new FakeModelRegistry(Models));
        plain.Services.AddSingleton<IModelRuntime>(new FakeModelRuntime());
        plain.Services.GetRequiredService<NavigationManager>().NavigateTo("models?view=names");
        var without = plain.Render<Models>();
        Assert.NotNull(without.Find("[data-testid=models-table]"));
        Assert.Empty(without.FindAll("[data-testid=models-view]"));
    }

    [Fact]
    public void TheModelsPage_WhenTheNamesWereNotReadOnOpening_StillOffersTheView_AndSaysNotRead()
    {
        _store.Write([new StableName { Name = "home", Models = ["b"] }]);
        _ctx.Services.AddSingleton<IModelRuntime>(new FakeModelRuntime());
        _resolver.ListFailure = new InvalidOperationException("secret-host:8443 refused the connection");

        var cut = _ctx.Render<Models>();

        // Without the switch nobody could reach the card that says what happened and offers "Read again".
        cut.WaitForAssertion(() => Assert.Equal("Stable names · not read", cut.Find("[data-testid=models-view-names]").TextContent.Trim()));
        cut.Find("[data-testid=models-view-names]").Click();
        Assert.Contains("The stable names were not read", cut.Find("[data-testid=stable-names-error]").TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-host", cut.Markup, StringComparison.Ordinal);

        _resolver.ListFailure = null;
        cut.Find("[data-testid=stable-names-read-again]").Click();
        Assert.Contains("qwen-b: first Ready", cut.Find("[data-testid=stable-name-answers-home]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePlayground_OffersAStableNameWhileAModelBehindItCanAnswer_AndSendsThatName()
    {
        _store.Write([new StableName { Name = "home", Models = ["a", "b"] }, new StableName { Name = "cold", Models = ["a"] }]);
        var chat = new FakeChatClient();
        chat.ChunksToYield.Add(new ChatChunk(Content: "ok"));
        _ctx.Services.AddSingleton<IChatClient>(chat);
        var http = new DefaultHttpContext();
        http.Request.QueryString = new QueryString("?model=home");

        var cut = _ctx.Render<Chat>(p => p.AddCascadingValue(http));

        // Option C's Playground: the names are cards in the model list; the link's name is the chosen one.
        var stable = Assert.Single(cut.Find("[data-testid=chat-stable-names]").QuerySelectorAll("button"));
        Assert.Equal("chat-pick-stable-home", stable.GetAttribute("data-testid"));
        Assert.Equal("true", stable.GetAttribute("aria-pressed"));
        Assert.Contains("stable name", stable.TextContent, StringComparison.Ordinal);
        Assert.Contains("now qwen-b · ", stable.TextContent, StringComparison.Ordinal); // and the place of qwen-b after it
        cut.Find("[data-testid=chat-input]").Input("hi");
        cut.Find("[data-testid=chat-send]").Click();
        cut.WaitForAssertion(() => Assert.Equal("home", chat.LastRequest?.ServedName));
    }

    [Fact]
    public void Connect_ListsTheStableNames_AndOffersThemForTheSnippets()
    {
        _store.Write([new StableName { Name = "home", Models = ["a", "b"] }, new StableName { Name = "cold", Models = ["a"] }]);
        var http = new DefaultHttpContext { Request = { Scheme = "http", Host = new HostString("spark", 8080) } };

        var cut = _ctx.Render<Connect>(p => p.AddCascadingValue(http));

        Assert.Contains("now answered by qwen-b", cut.Find("[data-testid=stable-name-home]").TextContent, StringComparison.Ordinal);
        Assert.Contains("nothing Ready behind it; first in line is qwen-a", cut.Find("[data-testid=stable-name-cold]").TextContent, StringComparison.Ordinal);
        var options = cut.Find("[data-testid=snippet-model-select]").QuerySelectorAll("option").Select(o => o.TextContent.Trim()).ToArray();
        Assert.Contains("home · chat · stable name, now qwen-b", options);
        Assert.DoesNotContain(options, o => o.StartsWith("cold", StringComparison.Ordinal)); // nothing behind it can answer
        using var vscode = System.Text.Json.JsonDocument.Parse(cut.Find("[data-testid=vscode-snippet]").TextContent);
        Assert.Contains("home", vscode.RootElement[0].GetProperty("models").EnumerateArray().Select(m => m.GetProperty("id").GetString()));
    }

    private sealed class ListAudit(List<AuditRecord> records) : IAuditLog
    {
        public Task WriteAsync(AuditRecord record, CancellationToken ct = default)
        {
            records.Add(record);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<AuditRecord>> ReadAsync(AuditQuery query, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<AuditRecord>>(records);
    }
}
