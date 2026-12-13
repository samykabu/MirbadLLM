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
/// The "Stable names" card on Models (each name, its mode, its ordered list, which model answers now and why; add, edit
/// and delete through the product's dialogs), and the stable names offered by the Playground and Connect pages.
/// </summary>
public sealed class StableNamesCardTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mirbadllm-stable-card-" + Guid.NewGuid().ToString("N"));
    private readonly BunitContext _ctx = new();
    private readonly StableNameStore _store;
    private readonly List<AuditRecord> _audit = [];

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
        _ctx.Services.AddSingleton<IModelEndpointResolver>(new FakeModelEndpointResolver(
        [
            new("a", "qwen-a", new Uri("http://a/"), ModelState.Stopped),
            new("b", "qwen-b", new Uri("http://b/"), ModelState.Ready),
            new("c", "qwen-c", new Uri("http://c/"), ModelState.Ready),
        ]));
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

    private IRenderedComponent<StableNamesCard> Render() => _ctx.Render<StableNamesCard>(p => p.Add(c => c.Models, Models));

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
    }

    [Fact]
    public void WithNoNames_SaysWhatAStableNameIsFor()
    {
        var cut = Render();

        Assert.Contains("None yet.", Text(cut, "stable-names-empty"), StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=stable-names-table]"));
    }

    [Fact]
    public void Add_TakesAName_ModelsInTheChosenOrder_AndSavesAudited()
    {
        var cut = Render();
        cut.Find("[data-testid=stable-name-add]").Click();
        Assert.Equal("true", cut.Find("[data-testid=stable-name-dialog]").GetAttribute("data-open"));
        Assert.True(cut.Find("[data-testid=stable-name-dialog-confirm]").HasAttribute("disabled")); // no name, no model yet

        cut.Find("[data-testid=stable-name-name]").Input("home");
        cut.Find("[data-testid=stable-name-pick]").Change("b");
        cut.Find("[data-testid=stable-name-pick]").Change("a");
        cut.Find("[data-testid=stable-name-pick]").Change("c");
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
        Assert.Contains("is the served name of model 'a'", Text(cut, "stable-name-error"), StringComparison.Ordinal);

        cut.Find("[data-testid=stable-name-name]").Input("Home");
        cut.Find("[data-testid=stable-name-dialog-confirm]").Click();
        Assert.Equal("There is already a stable name 'Home'.", Text(cut, "stable-name-error"));

        Assert.Equal("true", cut.Find("[data-testid=stable-name-dialog]").GetAttribute("data-open"));
        Assert.Equal(["a"], Assert.Single(_store.List()).Models);
    }

    [Fact]
    public void Edit_KeepsTheName_AndBalanceOffersItsAlgorithmAndKeepingConversations()
    {
        _store.Write([new StableName { Name = "home", Models = ["a", "b"] }]);
        var cut = Render();
        cut.Find("[data-testid=stable-name-edit-home]").Click();

        Assert.True(cut.Find("[data-testid=stable-name-name]").HasAttribute("disabled"));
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
    }

    // ---- The pages ----

    [Fact]
    public void TheModelsPage_ShowsTheCardUnderItsTable()
    {
        _store.Write([new StableName { Name = "home", Models = ["b"] }]);
        _ctx.Services.AddSingleton<IModelRuntime>(new FakeModelRuntime());
        _ctx.Services.AddSingleton<IMemoryProbe>(new FakeMemoryProbe(new MemorySnapshot(128, 90)));
        _ctx.Services.AddSingleton<IModelMetricsReader>(new FakeModelMetricsReader());

        var cut = _ctx.Render<Models>();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=models-table]")));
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
        Assert.Contains("home — stable name, now qwen-b", options);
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
