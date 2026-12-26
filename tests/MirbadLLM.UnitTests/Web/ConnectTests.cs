using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Pages;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>bUnit tests for the Connect page: base URL derived from the request, and the Ready-models list.</summary>
public sealed class ConnectTests
{
    [Fact]
    public void ShowsBaseUrlFromRequestAndReadyModelNames()
    {
        using var ctx = new Bunit.BunitContext();
        var endpoints = new List<ModelEndpoint>
        {
            new("ready-model", "Ready-Model", new Uri("http://ss-ready-model:8000/"), ModelState.Ready),
            new("starting-model", "Starting-Model", new Uri("http://ss-starting-model:8000/"), ModelState.Starting),
        };
        ctx.Services.AddSingleton<IModelEndpointResolver>(new FakeModelEndpointResolver(endpoints));
        ctx.Services.AddSingleton(Options.Create(new MirbadLLMOptions()));

        var httpContext = new DefaultHttpContext
        {
            Request = { Scheme = "http", Host = new HostString("spark", 8080) },
        };

        var cut = ctx.Render<Connect>(parameters => parameters.AddCascadingValue(httpContext));

        Assert.Equal("http://spark:8080/v1", cut.Find("[data-testid=base-url]").TextContent);
        var readyList = cut.Find("[data-testid=ready-models]");
        Assert.Contains("Ready-Model", readyList.TextContent);
        Assert.DoesNotContain("Starting-Model", readyList.TextContent);
    }

    [Fact]
    public void VsCodeSnippetListsReadyModelsWithTokenLimitsFromContext()
    {
        using var ctx = new Bunit.BunitContext();
        var endpoints = new List<ModelEndpoint>
        {
            new("big", "Big-Model", new Uri("http://ss-big:8000/"), ModelState.Ready),
            new("small", "Small-Model", new Uri("http://ss-small:8000/"), ModelState.Ready),
        };
        ctx.Services.AddSingleton<IModelEndpointResolver>(new FakeModelEndpointResolver(endpoints));
        ctx.Services.AddSingleton<IModelRegistry>(new FakeModelRegistry(
        [
            new ModelDefinition { Id = "big", ServedName = "Big-Model", ModelPath = "b", MaxModelLen = 262_144, Tags = [ModelTags.Reasoning, ModelTags.Vision] },
            new ModelDefinition { Id = "small", ServedName = "Small-Model", ModelPath = "s", MaxModelLen = 32_768 },
        ]));
        ctx.Services.AddSingleton(Options.Create(new MirbadLLMOptions()));
        var httpContext = new DefaultHttpContext { Request = { Scheme = "http", Host = new HostString("spark", 8080) } };

        var cut = ctx.Render<Connect>(parameters => parameters.AddCascadingValue(httpContext));

        string snippet = cut.Find("[data-testid=vscode-snippet]").TextContent;
        Assert.Contains("\"vendor\": \"customendpoint\"", snippet);
        Assert.Contains("\"apiType\": \"chat-completions\"", snippet);
        using var parsed = System.Text.Json.JsonDocument.Parse(snippet);
        var models = parsed.RootElement[0].GetProperty("models");
        Assert.Equal(["Big-Model", "Big-Model-nothink", "Small-Model"], models.EnumerateArray().Select(m => m.GetProperty("id").GetString()));
        Assert.True(models[0].GetProperty("vision").GetBoolean());
        Assert.True(models[0].GetProperty("thinking").GetBoolean());
        Assert.False(models[1].GetProperty("thinking").GetBoolean());
        Assert.False(models[2].GetProperty("vision").GetBoolean());
        Assert.Contains("Big-Model-nothink", cut.Find("[data-testid=nothink-hint]").TextContent, StringComparison.Ordinal);
        Assert.Contains("\"url\": \"http://spark:8080/v1/chat/completions\"", snippet);
        Assert.Contains("\"maxInputTokens\": 245760", snippet);   // 262,144 - 16,384
        Assert.Contains("\"maxInputTokens\": 24576", snippet);    // 32,768 - 8,192 (a quarter)
        Assert.Contains("\"maxOutputTokens\": 8192", snippet);
        Assert.Contains("\"toolCalling\": true", snippet);
    }

    [Fact]
    public void AModelThatAlwaysThinks_IsOfferedAsReasoning_WithoutANoThinkName()
    {
        using var ctx = new Bunit.BunitContext();
        ctx.Services.AddSingleton<IModelEndpointResolver>(new FakeModelEndpointResolver(
            [new ModelEndpoint("glimmer", "Muse-Glimmer-1.5", new Uri("http://ss-glimmer:8000/"), ModelState.Ready)]));
        ctx.Services.AddSingleton<IModelRegistry>(new FakeModelRegistry(
        [
            new ModelDefinition
            {
                Id = "glimmer", ServedName = "Muse-Glimmer-1.5", ModelPath = "g", Runtime = RuntimeKind.Basalt, Tags = [ModelTags.Reasoning],
                Basalt = new BasaltSettings { ModelFile = "g.basalt" },
            },
        ]));
        ctx.Services.AddSingleton(Options.Create(new MirbadLLMOptions()));
        var httpContext = new DefaultHttpContext { Request = { Scheme = "http", Host = new HostString("spark", 8080) } };

        var cut = ctx.Render<Connect>(parameters => parameters.AddCascadingValue(httpContext));

        Assert.DoesNotContain("-nothink", cut.Markup, StringComparison.Ordinal);
        Assert.Contains("\"thinking\": true", cut.Find("[data-testid=vscode-snippet]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void ShowsEmptyStateWhenNoModelsAreReady()
    {
        using var ctx = new Bunit.BunitContext();
        ctx.Services.AddSingleton<IModelEndpointResolver>(new FakeModelEndpointResolver([]));
        ctx.Services.AddSingleton(Options.Create(new MirbadLLMOptions()));

        var cut = ctx.Render<Connect>();

        Assert.NotNull(cut.Find("[data-testid=ready-models-empty]"));
    }

    // ---- WordBreakParts (pure split, no rendering) ----

    [Theory]
    [InlineData("http://spark:8080/v1")]
    [InlineData("a,b-c.d/e")]
    [InlineData("no-separators-at-all-well-this-has-dashes")]
    [InlineData("")]
    [InlineData("plain text with spaces")]
    public void WordBreakParts_AlwaysConcatenatesBackToTheExactOriginalText(string text) =>
        Assert.Equal(text, string.Concat(Connect.WordBreakParts(text).Select(p => p.Text)));

    [Fact]
    public void WordBreakParts_MarksBreakAfterEverySeparator_AndOnlyThoseParts()
    {
        var parts = Connect.WordBreakParts("a/b.c-d,e");

        Assert.Equal(
            [("a/", true), ("b.", true), ("c-", true), ("d,", true), ("e", false)],
            parts.Select(p => (p.Text, p.BreakAfter)));
    }

    [Fact]
    public void WordBreakParts_TrailingSeparator_StillGetsABreakAfter_WithNoEmptyTrailingPart()
    {
        var parts = Connect.WordBreakParts("end/");

        Assert.Equal([("end/", true)], parts.Select(p => (p.Text, p.BreakAfter)));
    }

    /// <summary>Sets up a Connect page with one Ready model and a mocked "copyText" JS call that records
    /// its arguments, for the <c>&lt;wbr&gt;</c>-vs-exact-copy tests below.</summary>
    private static (Bunit.BunitContext Ctx, Bunit.BunitJSModuleInterop Module) MakeReadyContext()
    {
        var ctx = new Bunit.BunitContext();
        var endpoints = new List<ModelEndpoint> { new("big", "Big-Model", new Uri("http://ss-big:8000/"), ModelState.Ready) };
        ctx.Services.AddSingleton<IModelEndpointResolver>(new FakeModelEndpointResolver(endpoints));
        ctx.Services.AddSingleton<IModelRegistry>(new FakeModelRegistry(
        [
            new ModelDefinition { Id = "big", ServedName = "Big-Model", ModelPath = "b", MaxModelLen = 131_072 },
        ]));
        ctx.Services.AddSingleton(Options.Create(new MirbadLLMOptions()));
        var module = ctx.JSInterop.SetupModule("./interop.js");
        module.Setup<bool>("copyText", _ => true).SetResult(true);
        return (ctx, module);
    }

    private static Bunit.IRenderedComponent<Connect> RenderConnect(Bunit.BunitContext ctx)
    {
        var httpContext = new DefaultHttpContext { Request = { Scheme = "http", Host = new HostString("spark", 8080) } };
        return ctx.Render<Connect>(parameters => parameters.AddCascadingValue(httpContext));
    }

    [Fact]
    public void ServedNameCopy_UsesTheExactRouterName_InTheEndpointColumn()
    {
        var (ctx, module) = MakeReadyContext();
        using var owned = ctx;
        var cut = RenderConnect(ctx);
        Assert.NotNull(cut.Find("[data-testid=connect-models] [data-testid=ready-models]"));
        cut.Find("[data-testid=copy-served-big]").Click();
        Assert.Equal("Big-Model", Assert.Single(module.Invocations["copyText"]).Arguments[0]);
    }

    [Theory]
    [InlineData("vscode", "vscode-snippet", "Copy VS Code models configuration")]
    [InlineData("cline", "cline-snippet", "Copy Cline and Roo Code settings")]
    [InlineData("ollama", "ollama-snippet", "Copy Ollama settings")]
    [InlineData("curl", "curl-snippet", "Copy curl command")]
    public void Snippet_RendersWbrAfterSeparators_ButCopySendsTheExactUnbrokenText(string tab, string snippetTestId, string copyButtonLabel)
    {
        var (ctx, module) = MakeReadyContext();
        using var _ = ctx;
        var cut = RenderConnect(ctx);
        cut.Find($"[data-testid=client-tabs-tab-{tab}]").Click();

        var pre = cut.Find($"[data-testid={snippetTestId}]");
        int separators = pre.TextContent.Count(c => c is '/' or '.' or '-' or ',');
        var wbrs = pre.QuerySelectorAll("wbr");
        Assert.Equal(separators, wbrs.Length);
        Assert.True(separators > 0, "The snippet should contain at least one break-opportunity separator to make this test meaningful.");

        // The rendered text (tags stripped) is exactly the same string the snippet started as: <wbr>
        // contributes no characters, so reconstructing it from the DOM must round-trip perfectly.
        string renderedText = pre.TextContent;

        cut.Find($"button[aria-label='{copyButtonLabel}']").Click();

        var invocation = Assert.Single(module.Invocations["copyText"]);
        string copied = Assert.IsType<string>(invocation.Arguments[0]);
        Assert.Equal(renderedText, copied);
        Assert.DoesNotContain("wbr", copied, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ContinueSnippet_AlsoRendersWbr_WithoutABreakingTheCopyButtonWiring()
    {
        var (ctx, module) = MakeReadyContext();
        using var _ = ctx;
        var cut = RenderConnect(ctx);
        cut.Find("[data-testid=client-tabs-tab-continue]").Click();

        var pre = cut.Find("[data-testid=continue-snippet]");
        Assert.Contains("provider: openai", pre.TextContent, StringComparison.Ordinal);
        Assert.NotEmpty(pre.QuerySelectorAll("wbr"));
        string renderedText = pre.TextContent;

        cut.Find("button[aria-label='Copy Continue configuration']").Click();

        var invocation = Assert.Single(module.Invocations["copyText"]);
        Assert.Equal(renderedText, Assert.IsType<string>(invocation.Arguments[0]));
    }

    [Fact]
    public void ClientSettings_AreTabs_VsCodeFirst_WithTheEssentialsAboveThem()
    {
        var (ctx, _) = MakeReadyContext();
        using var __ = ctx;
        var cut = RenderConnect(ctx);

        var tabs = cut.FindAll("[data-testid=client-tabs-list] [role=tab]");
        Assert.Equal(["VS Code", "Cline / Roo Code", "Continue", "Ollama", "curl"], tabs.Select(t => t.TextContent.Trim()));
        Assert.Equal("true", cut.Find("[data-testid=client-tabs-tab-vscode]").GetAttribute("aria-selected"));
        Assert.Equal("Client settings", cut.Find("[data-testid=client-tabs-list]").GetAttribute("aria-label"));
        Assert.Equal("tablist", cut.Find("[data-testid=client-tabs-list]").GetAttribute("role"));
        Assert.Equal("tabpanel", cut.Find("[data-testid=client-tabs-panel]").GetAttribute("role"));

        // Only the selected client's snippet is in the panel.
        Assert.Single(cut.FindAll("[data-testid=client-tabs-panel] .c-cn-snippet"));
        Assert.NotNull(cut.Find("[data-testid=client-tabs-panel] [data-testid=vscode-snippet]"));

        // Base URL, metrics URL and the API-key line stay above the tabs, outside any tab panel.
        string html = cut.Markup;
        int tabsAt = html.IndexOf("data-testid=\"client-tabs-list\"", StringComparison.Ordinal);
        Assert.InRange(html.IndexOf("data-testid=\"base-url\"", StringComparison.Ordinal), 0, tabsAt);
        Assert.InRange(html.IndexOf("data-testid=\"metrics-url\"", StringComparison.Ordinal), 0, tabsAt);
        Assert.NotNull(cut.Find("button[aria-label='Copy base URL']"));
    }

    [Theory]
    [InlineData("vscode", "vscode-snippet", "Copy VS Code models configuration")]
    [InlineData("cline", "cline-snippet", "Copy Cline and Roo Code settings")]
    [InlineData("continue", "continue-snippet", "Copy Continue configuration")]
    [InlineData("curl", "curl-snippet", "Copy curl command")]
    public void EverySnippet_IsInItsOwnTab_WithItsCopyButton_AndTheTabIsKeptInTheUrl(string tab, string snippetTestId, string copyButtonLabel)
    {
        var (ctx, module) = MakeReadyContext();
        using var _ = ctx;
        var nav = ctx.Services.GetRequiredService<NavigationManager>();
        var cut = RenderConnect(ctx);

        cut.Find($"[data-testid=client-tabs-tab-{tab}]").Click();

        Assert.Equal("true", cut.Find($"[data-testid=client-tabs-tab-{tab}]").GetAttribute("aria-selected"));
        var panel = cut.Find("[data-testid=client-tabs-panel]");
        Assert.NotNull(panel.QuerySelector($"[data-testid={snippetTestId}]"));
        Assert.Contains("http://spark:8080/v1", panel.QuerySelector($"[data-testid={snippetTestId}]")!.TextContent, StringComparison.Ordinal);
        Assert.Single(cut.FindAll(".c-cn-snippet pre"));
        if (tab != "vscode")
        {
            Assert.EndsWith($"?client={tab}", nav.Uri, StringComparison.Ordinal);
        }

        panel.QuerySelector($"button[aria-label='{copyButtonLabel}']")!.Click();
        Assert.Single(module.Invocations["copyText"]);
    }

    [Fact]
    public void OllamaTab_GivesTheAddressWithoutV1_TheModel_AndTheOllamaHostVariable()
    {
        var (ctx, _) = MakeReadyContext();
        using var __ = ctx;
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("connect?client=ollama");

        var cut = RenderConnect(ctx);

        Assert.Equal(
            "Base URL: http://spark:8080\nAPI key: (not required)\nModel: Big-Model\nEnvironment: OLLAMA_HOST=http://spark:8080",
            cut.Find("[data-testid=client-tabs-panel] [data-testid=ollama-snippet]").TextContent);
        Assert.Contains("Choose the Ollama provider in your client.", cut.Find(".c-cn-steps").TextContent, StringComparison.Ordinal);
        string hint = cut.Find("[data-testid=ollama-hint]").TextContent;
        Assert.Contains("Big-Model:latest", hint, StringComparison.Ordinal);
        // Open now, and the page says what changes once a key is required.
        Assert.NotNull(cut.Find("[data-testid=ollama-key-open]"));
        Assert.Empty(cut.FindAll("[data-testid=ollama-key-required]"));
    }

    [Fact]
    public void OllamaTab_WithAKeyRequired_ShowsTheHeader_AndSaysWhichClientsAreRefused()
    {
        var (ctx, _) = MakeReadyContext();
        using var __ = ctx;
        ctx.Services.AddSingleton(Options.Create(new AuthOptions { RequireApiKey = true }));
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("connect?client=ollama");

        var cut = RenderConnect(ctx);

        Assert.Contains("API key: Authorization: Bearer <your key>", cut.Find("[data-testid=ollama-snippet]").TextContent, StringComparison.Ordinal);
        Assert.Contains("ollama command line", cut.Find("[data-testid=ollama-key-required]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=ollama-key-open]"));
    }

    [Fact]
    public void ClientTab_IsReadFromTheUrl_SoALinkOrReloadKeepsIt()
    {
        var (ctx, _) = MakeReadyContext();
        using var __ = ctx;
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("connect?client=curl");

        var cut = RenderConnect(ctx);

        Assert.Equal("true", cut.Find("[data-testid=client-tabs-tab-curl]").GetAttribute("aria-selected"));
        Assert.Equal("false", cut.Find("[data-testid=client-tabs-tab-vscode]").GetAttribute("aria-selected"));
        Assert.NotNull(cut.Find("[data-testid=client-tabs-panel] [data-testid=curl-snippet]"));
    }

    private static Bunit.BunitContext TwoNodeContext(bool offStartsOnRequest = false)
    {
        var ctx = new Bunit.BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelEndpointResolver>(new FakeModelEndpointResolver(
        [
            new("big", "Big-Model", new Uri("http://ss-big:8000/"), ModelState.Ready),
            new("small", "Small-Model", new Uri("http://ss-small:8000/"), ModelState.Ready),
            new("off", "Off-Model", new Uri("http://ss-off:8000/"), ModelState.Stopped),
        ]));
        ctx.Services.AddSingleton<IModelRegistry>(new FakeModelRegistry(
        [
            new ModelDefinition { Id = "big", ServedName = "Big-Model", ModelPath = "b", MaxModelLen = 131_072, Placement = new ModelPlacement("dgx") },
            new ModelDefinition
            {
                Id = "small", ServedName = "Small-Model", ModelPath = "s", Runtime = RuntimeKind.LlamaCpp,
                LlamaCpp = new LlamaCppSettings { ModelFile = "s.gguf", ContextSize = 16_384 }, Placement = new ModelPlacement("pc"),
            },
            new ModelDefinition { Id = "off", ServedName = "Off-Model", ModelPath = "o", Placement = new ModelPlacement("pc"), StartOnRequest = offStartsOnRequest },
        ]));
        ctx.Services.AddSingleton<INodeRegistry>(new ListOnlyNodeRegistry(
            new NodeRecord { Id = "dgx", Uid = "dgx-uid", Address = "https://127.0.0.1:1", Approved = true },
            new NodeRecord { Id = "pc", Uid = "pc-uid", DisplayName = "Office PC", Address = "https://127.0.0.1:2", Approved = true }));
        ctx.Services.AddSingleton(Options.Create(new MirbadLLMOptions()));
        return ctx;
    }

    [Fact]
    public void ServedModels_ShowTheirRealNodeAndRuntime_AndTheVsCodeNamesSayWhereTheyRun()
    {
        using var ctx = TwoNodeContext();
        var cut = RenderConnect(ctx);

        Assert.Contains("dgx", cut.Find("[data-testid=ready-model-where-big]").TextContent, StringComparison.Ordinal);
        Assert.Contains("vLLM", cut.Find("[data-testid=ready-model-where-big]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Office PC", cut.Find("[data-testid=ready-model-where-small]").TextContent, StringComparison.Ordinal);
        Assert.Contains("llama.cpp", cut.Find("[data-testid=ready-model-where-small]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Off-Model", cut.Find("[data-testid=not-ready-models]").TextContent, StringComparison.Ordinal);
        var unavailable = cut.Find("tr[data-testid=not-ready-model-off]");
        Assert.Equal("models/off/overview", unavailable.QuerySelector("a")!.GetAttribute("href"));
        Assert.Contains("Office PC · vLLM", unavailable.TextContent, StringComparison.Ordinal);
        Assert.Equal("stopped", unavailable.QuerySelector("[data-testid=not-ready-state-off]")!.GetAttribute("data-state"));
        Assert.DoesNotContain("Off-Model", cut.Find("[data-testid=ready-models]").TextContent, StringComparison.Ordinal);

        string snippet = cut.Find("[data-testid=vscode-snippet]").TextContent;
        Assert.DoesNotContain("DGX", snippet, StringComparison.Ordinal);
        Assert.Contains("\"name\": \"Big-Model (dgx · vLLM)\"", snippet, StringComparison.Ordinal);
        Assert.Contains("\"name\": \"Small-Model (Office PC · llama.cpp)\"", snippet, StringComparison.Ordinal);
        Assert.Contains("\"maxInputTokens\": 12288", snippet, StringComparison.Ordinal); // llama.cpp context 16,384 minus a quarter
    }

    [Fact]
    public void ClientSettings_OfferAStoppedModelThatStartsOnRequest_AfterTheReadyOnes()
    {
        using var ctx = TwoNodeContext(offStartsOnRequest: true);
        var cut = RenderConnect(ctx);

        Assert.Contains("Off-Model", cut.Find("[data-testid=on-request-models]").TextContent, StringComparison.Ordinal);
        var options = cut.Find("[data-testid=snippet-model-select]").QuerySelectorAll("option");
        Assert.Equal(["Big-Model", "Small-Model", "Off-Model"], options.Select(o => o.GetAttribute("value")));
        Assert.EndsWith("starts on request", options[2].TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("starts on request", options[0].TextContent, StringComparison.Ordinal);

        // The first Ready model stays the default, and the VS Code entry lists all three.
        Assert.Contains("Big-Model", cut.Find("#snippet-model-hint").TextContent, StringComparison.Ordinal);
        string snippet = cut.Find("[data-testid=vscode-snippet]").TextContent;
        Assert.Contains("\"id\": \"Big-Model\"", snippet, StringComparison.Ordinal);
        Assert.Contains("\"id\": \"Off-Model\"", snippet, StringComparison.Ordinal);
        Assert.Contains("\"name\": \"Off-Model (Office PC · vLLM)\"", snippet, StringComparison.Ordinal);

        cut.Find("[data-testid=snippet-model-select]").Change("Off-Model");
        cut.Find("[data-testid=client-tabs-tab-curl]").Click();
        Assert.Contains("\"model\":\"Off-Model\"", cut.Find("[data-testid=curl-snippet]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void ClientSettings_WithOnlyAModelThatStartsOnRequest_UseItInsteadOfThePlaceholder()
    {
        var ctx = new Bunit.BunitContext();
        using var _ = ctx;
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelEndpointResolver>(new FakeModelEndpointResolver(
            [new("off", "Off-Model", new Uri("http://ss-off:8000/"), ModelState.Stopped)]));
        ctx.Services.AddSingleton<IModelRegistry>(new FakeModelRegistry(
            [new ModelDefinition { Id = "off", ServedName = "Off-Model", ModelPath = "o", StartOnRequest = true }]));
        ctx.Services.AddSingleton(Options.Create(new MirbadLLMOptions()));

        var cut = RenderConnect(ctx);

        Assert.Empty(cut.FindAll("[data-testid=snippet-model-placeholder]"));
        Assert.Contains("\"id\": \"Off-Model\"", cut.Find("[data-testid=vscode-snippet]").TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("<served-name>", cut.Find("[data-testid=vscode-snippet]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void SnippetModel_IsChosenByTheUser_AndFillsTheSingleModelSnippets()
    {
        using var ctx = TwoNodeContext();
        var nav = ctx.Services.GetRequiredService<NavigationManager>();
        var cut = RenderConnect(ctx);

        var select = cut.Find("[data-testid=snippet-model-select]");
        Assert.Equal(["Big-Model", "Small-Model"], select.QuerySelectorAll("option").Select(o => o.GetAttribute("value")));
        Assert.Contains("Big-Model", cut.Find("#snippet-model-hint").TextContent, StringComparison.Ordinal);

        select.Change("Small-Model");
        cut.Find("[data-testid=client-tabs-tab-curl]").Click();

        Assert.Contains("\"model\":\"Small-Model\"", cut.Find("[data-testid=curl-snippet]").TextContent, StringComparison.Ordinal);
        Assert.Contains("served on Office PC · llama.cpp", cut.Find("#snippet-model-hint").TextContent, StringComparison.Ordinal);
        Assert.Contains("model=Small-Model", new Uri(nav.Uri).Query, StringComparison.Ordinal);
    }


    [Fact]
    public void ThePageIsRebuilt_WithItsOwnTitle_AndTheBaseUrlKeepsItsTourAnchor()
    {
        using var ctx = TwoNodeContext();
        var cut = RenderConnect(ctx);

        // changes.md 7.25: the sub-menu of the shell names the four Access pages; the page has its own title.
        Assert.Equal("Connect", cut.Find("[data-testid=page-title]").TextContent);
        Assert.Contains("c-ui", cut.Find("[data-testid=connect-page]").ClassList);
        Assert.Empty(cut.FindAll("[data-testid=access-tabs]"));
        Assert.NotNull(cut.Find("[data-tour=access-base-url] [data-testid=base-url]"));
        Assert.Equal("access/keys", cut.Find("[data-testid=endpoint-keys]").GetAttribute("href"));
        Assert.Equal("Open: no key required", cut.Find("[data-testid=endpoint-key-state]").TextContent.Trim());
    }

    [Fact]
    public void ServedModels_AreOneTable_WithThreeGroups_AndEveryNameIsALinkWithCopy()
    {
        using var ctx = TwoNodeContext();
        var cut = RenderConnect(ctx);

        var table = cut.Find("[data-testid=served-models]");
        Assert.Equal(
            ["Ready · 2", "Start when a request names them · 0", "Not callable right now · 1"],
            table.QuerySelectorAll("tr.c-group").Select(r => r.TextContent.Trim()));
        foreach (var (row, id) in new[] { ("ready-model-big", "big"), ("ready-model-small", "small"), ("not-ready-model-off", "off") })
        {
            var tr = cut.Find($"tr[data-testid={row}]");
            Assert.Equal($"models/{id}/overview", tr.QuerySelector("a.c-name")!.GetAttribute("href"));
            Assert.NotNull(tr.QuerySelector($"[data-testid=copy-served-{id}]"));
        }

        Assert.Equal("nodes/pc", cut.Find("[data-testid=ready-model-where-small] a").GetAttribute("href"));
        Assert.Empty(cut.FindAll(".served-swatch"));
        Assert.Equal("2 ready · 0 start on request · 1 not callable", cut.Find("[data-testid=connect-models] .c-note").TextContent);
    }

    [Fact]
    public void AFailedModelThatStartsOnRequest_IsCallable_AsTheRouterStartsIt()
    {
        using var ctx = new Bunit.BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelEndpointResolver>(new FakeModelEndpointResolver(
            [new("broken", "Broken-Model", new Uri("http://ss-broken:8000/"), ModelState.Failed)]));
        ctx.Services.AddSingleton<IModelRegistry>(new FakeModelRegistry(
            [new ModelDefinition { Id = "broken", ServedName = "Broken-Model", ModelPath = "b", StartOnRequest = true }]));
        ctx.Services.AddSingleton(Options.Create(new MirbadLLMOptions()));

        var cut = RenderConnect(ctx);

        // ProxyHandler.StartAndWaitAsync starts a Stopped or a Failed model that a request names.
        var row = cut.Find("tr[data-testid=on-request-model-broken]");
        Assert.Equal("failed", row.QuerySelector("[data-testid=on-request-state-broken]")!.GetAttribute("data-state"));
        Assert.Contains("starts on request", row.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Availability_WithAReadyModel_SaysNothingMore()
    {
        using var ctx = TwoNodeContext(offStartsOnRequest: true);
        var cut = RenderConnect(ctx);

        Assert.Empty(cut.FindAll("[data-testid=ready-models-empty]"));
        Assert.Empty(cut.FindAll("[data-testid=ready-models-none-ready]"));
    }

    [Fact]
    public void Availability_WithNoReadyModel_ButOneThatStartsOnRequest_SaysThatAndNotNothingToCall()
    {
        var ctx = new Bunit.BunitContext();
        using var _ = ctx;
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelEndpointResolver>(new FakeModelEndpointResolver(
        [
            new("off", "Off-Model", new Uri("http://ss-off:8000/"), ModelState.Stopped),
            new("idle", "Idle-Model", new Uri("http://ss-idle:8000/"), ModelState.Stopped),
        ]));
        ctx.Services.AddSingleton<IModelRegistry>(new FakeModelRegistry(
        [
            new ModelDefinition { Id = "off", ServedName = "Off-Model", ModelPath = "o", StartOnRequest = true },
            new ModelDefinition { Id = "idle", ServedName = "Idle-Model", ModelPath = "i" },
        ]));
        ctx.Services.AddSingleton(Options.Create(new MirbadLLMOptions()));

        var cut = RenderConnect(ctx);

        Assert.Empty(cut.FindAll("[data-testid=ready-models-empty]"));
        string notice = cut.Find("[data-testid=ready-models-none-ready]").TextContent;
        Assert.Contains("No model is Ready. 1 model starts when a request names it", notice, StringComparison.Ordinal);
        Assert.Contains("A client can call Off-Model now", notice, StringComparison.Ordinal);
        Assert.Contains("The others cannot be called until they are started.", notice, StringComparison.Ordinal);
        Assert.DoesNotContain("nothing to call", cut.Markup, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Availability_WithNothingCallable_SaysNothingToCall_AndUsesThePlaceholder()
    {
        using var ctx = new Bunit.BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelEndpointResolver>(new FakeModelEndpointResolver(
            [new("idle", "Idle-Model", new Uri("http://ss-idle:8000/"), ModelState.Stopped)]));
        ctx.Services.AddSingleton(Options.Create(new MirbadLLMOptions()));

        var cut = RenderConnect(ctx);

        Assert.Contains("Clients have nothing to call: no model is Ready and none starts on request", cut.Find("[data-testid=ready-models-empty]").TextContent, StringComparison.Ordinal);
        Assert.Equal("models", cut.Find("[data-testid=ready-models-start]").GetAttribute("href"));
        Assert.Empty(cut.FindAll("[data-testid=ready-models-none-ready]"));
        Assert.Contains("Model in the snippets", cut.Find("[data-testid=snippet-model]").TextContent, StringComparison.Ordinal);
        Assert.NotNull(cut.Find("[data-testid=snippet-model-placeholder]"));
        Assert.Contains("\"id\": \"<served-name>\"", cut.Find("[data-testid=vscode-snippet]").TextContent, StringComparison.Ordinal);
    }

    private static Bunit.BunitContext EmbeddingContext()
    {
        var ctx = new Bunit.BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelEndpointResolver>(new FakeModelEndpointResolver(
        [
            new("chat", "Chat-Model", new Uri("http://ss-chat:8000/"), ModelState.Ready),
            new("embed", "Embed-Model", new Uri("http://ss-embed:8000/"), ModelState.Ready),
            new("rank", "Rank-Model", new Uri("http://ss-rank:8000/"), ModelState.Ready),
        ]));
        ctx.Services.AddSingleton<IModelRegistry>(new FakeModelRegistry(
        [
            new ModelDefinition { Id = "chat", ServedName = "Chat-Model", ModelPath = "c" },
            new ModelDefinition
            {
                Id = "embed", ServedName = "Embed-Model", ModelPath = "e", Runtime = RuntimeKind.LlamaCpp,
                LlamaCpp = new LlamaCppSettings { ModelFile = "e.gguf", Embedding = true },
            },
            new ModelDefinition { Id = "rank", ServedName = "Rank-Model", ModelPath = "r", Tags = [ModelTags.Reranker] },
        ]));
        ctx.Services.AddSingleton(Options.Create(new MirbadLLMOptions()));
        return ctx;
    }

    [Fact]
    public void AnEmbeddingModel_IsNamedWithItsPath_AndTheSelectSaysChatOrEmbeddings()
    {
        using var ctx = EmbeddingContext();
        var cut = RenderConnect(ctx);

        Assert.Equal("chat · /v1/chat/completions", cut.Find("[data-testid=ready-model-kind-chat]").TextContent);
        Assert.Equal("embeddings · /v1/embeddings", cut.Find("[data-testid=ready-model-kind-embed]").TextContent);
        Assert.Equal("reranker · /v1/rerank", cut.Find("[data-testid=ready-model-kind-rank]").TextContent);
        var options = cut.FindAll("[data-testid=snippet-model-select] option").Select(o => o.TextContent).ToList();
        Assert.StartsWith("Chat-Model · chat · ", options[0], StringComparison.Ordinal);
        Assert.Contains(options, o => o.StartsWith("Embed-Model · embeddings · ", StringComparison.Ordinal));
    }

    [Fact]
    public void AnEmbeddingModel_IsLeftOutOfTheVsCodeEntry_WithALineThatSaysSo()
    {
        using var ctx = EmbeddingContext();
        var cut = RenderConnect(ctx);

        using var parsed = System.Text.Json.JsonDocument.Parse(cut.Find("[data-testid=vscode-snippet]").TextContent);
        Assert.Equal(["Chat-Model"], parsed.RootElement[0].GetProperty("models").EnumerateArray().Select(m => m.GetProperty("id").GetString()));
        Assert.Equal("Embed-Model, Rank-Model are left out: this file lists chat models.", cut.Find("[data-testid=vscode-left-out]").TextContent);
    }

    [Fact]
    public void AnEmbeddingModel_InTheSnippets_IsSentInputAtV1Embeddings_AndTheChatClientsSayTheyNeedAChatModel()
    {
        using var ctx = EmbeddingContext();
        var nav = ctx.Services.GetRequiredService<NavigationManager>();
        nav.NavigateTo("connect?model=Embed-Model&client=curl");
        var cut = RenderConnect(ctx);

        Assert.Equal(
            "curl http://spark:8080/v1/embeddings \\\n  -H \"Content-Type: application/json\" \\\n  -d '{\"model\":\"Embed-Model\",\"input\":\"hello\"}'",
            cut.Find("[data-testid=curl-snippet]").TextContent);
        Assert.Contains("Embedding model: POST /v1/embeddings", cut.Find("[data-testid=client-tabs-panel]").TextContent, StringComparison.Ordinal);

        foreach (var (tab, client) in new[] { ("cline", "Cline"), ("continue", "Continue") })
        {
            cut.Find($"[data-testid=client-tabs-tab-{tab}]").Click();
            Assert.Equal($"Embed-Model is an embedding model: {client} needs a chat model", cut.Find("[data-testid=chat-only] .c-ct").TextContent);
            Assert.Empty(cut.FindAll("[data-testid=client-tabs-panel] pre"));
        }

        // An Ollama client can still send it to /api/embed (OllamaApi), so the settings stay, with the notice.
        cut.Find("[data-testid=client-tabs-tab-ollama]").Click();
        Assert.Contains("an Ollama chat client needs a chat model", cut.Find("[data-testid=ollama-embedding]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Model: Embed-Model", cut.Find("[data-testid=ollama-snippet]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void AReranker_InTheSnippets_IsSentAQueryAndDocumentsAtV1Rerank()
    {
        using var ctx = EmbeddingContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("connect?model=Rank-Model&client=curl");
        var cut = RenderConnect(ctx);

        Assert.Contains("curl http://spark:8080/v1/rerank", cut.Find("[data-testid=curl-snippet]").TextContent, StringComparison.Ordinal);
        Assert.Contains("\"query\":\"hello\",\"documents\":[\"hello\",\"world\"]", cut.Find("[data-testid=curl-snippet]").TextContent, StringComparison.Ordinal);
        cut.Find("[data-testid=client-tabs-tab-ollama]").Click();
        Assert.Equal("Rank-Model is a reranker: an Ollama client needs a chat model", cut.Find("[data-testid=chat-only] .c-ct").TextContent);
    }

    [Fact]
    public void TheDefaultSnippetModel_IsAChatModel_WhenOneIsCallable()
    {
        var ctx = new Bunit.BunitContext();
        using var _ = ctx;
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelEndpointResolver>(new FakeModelEndpointResolver(
        [
            new("a-embed", "A-Embed", new Uri("http://ss-a:8000/"), ModelState.Ready),
            new("z-chat", "Z-Chat", new Uri("http://ss-z:8000/"), ModelState.Ready),
        ]));
        ctx.Services.AddSingleton<IModelRegistry>(new FakeModelRegistry(
        [
            new ModelDefinition { Id = "a-embed", ServedName = "A-Embed", ModelPath = "a", Tags = [ModelTags.Embedding] },
            new ModelDefinition { Id = "z-chat", ServedName = "Z-Chat", ModelPath = "z" },
        ]));
        ctx.Services.AddSingleton(Options.Create(new MirbadLLMOptions()));

        var cut = RenderConnect(ctx);

        Assert.Contains("Z-Chat", cut.Find("#snippet-model-hint code").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void ARefusedCopy_IsSaidBesideASnippet_AndInTheFooterForAnAddress()
    {
        using var ctx = new Bunit.BunitContext();
        ctx.Services.AddSingleton<IModelEndpointResolver>(new FakeModelEndpointResolver(
            [new("big", "Big-Model", new Uri("http://ss-big:8000/"), ModelState.Ready)]));
        ctx.Services.AddSingleton(Options.Create(new MirbadLLMOptions()));
        var module = ctx.JSInterop.SetupModule("./interop.js");
        module.Setup<bool>("copyText", _ => true).SetResult(false);
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("connect?client=curl");
        var cut = RenderConnect(ctx);

        cut.Find("[data-testid=copy-curl-snippet]").Click();
        Assert.Equal("Not copied: the browser refused. Select the text and press Ctrl+C.", cut.Find("[data-testid=copy-curl-snippet-result]").TextContent);
        Assert.Equal("alert", cut.Find("[data-testid=copy-curl-snippet-result]").GetAttribute("role"));
        Assert.Contains("Copy", cut.Find("[data-testid=copy-curl-snippet]").TextContent, StringComparison.Ordinal);

        Assert.Empty(cut.FindAll("[data-testid=endpoint-copy-result]"));
        cut.Find("[data-testid=copy-base-url]").Click();
        Assert.Equal("Not copied: the browser refused. Select the address and press Ctrl+C.", cut.Find("[data-testid=connect-endpoint] .c-cf [data-testid=endpoint-copy-result]").TextContent);

        cut.Find("[data-testid=copy-served-big]").Click();
        Assert.Equal("Not copied: the browser refused. Select the name and press Ctrl+C.", cut.Find("[data-testid=connect-models] .c-cf [data-testid=models-copy-result]").TextContent);
    }

    [Fact]
    public void AWorkingCopy_SaysCopied_AndClearsAnEarlierRefusal()
    {
        var (ctx, module) = MakeReadyContext();
        using var _ = ctx;
        var cut = RenderConnect(ctx);

        cut.Find("[data-testid=copy-base-url]").Click();

        Assert.Equal("http://spark:8080/v1", Assert.Single(module.Invocations["copyText"]).Arguments[0]);
        Assert.Contains("Copied", cut.Find("[data-testid=copy-base-url]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=endpoint-copy-result]"));
    }

    [Fact]
    public async Task ModelPlaces_ReadTheKindOfEachModel_FromItsDefinition()
    {
        using var ctx = EmbeddingContext();
        var places = await ModelPlaces.LoadAsync(ctx.Services, ctx.Services.GetRequiredService<IModelEndpointResolver>(), Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(
            [("Chat-Model", PoolingMode.None), ("Embed-Model", PoolingMode.Embedding), ("Rank-Model", PoolingMode.Reranker)],
            places.Select(p => (p.ServedName, p.Pooling)));
    }
}
