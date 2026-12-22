using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Mcp;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>Access > MCP: every tool documented, per-client setup filled with this address, and a copyable setup prompt.</summary>
public sealed class McpSetupTests
{
    private static IRenderedComponent<McpSetup> Render(BunitContext ctx, string scheme = "http", string host = "spark")
    {
        var httpContext = new DefaultHttpContext { Request = { Scheme = scheme, Host = new HostString(host, 8080) } };
        return ctx.Render<McpSetup>(p => p.AddCascadingValue(httpContext));
    }

    [Fact]
    public void Catalog_SplitsReadAndOperatorTools_AndMarksDestructiveOnes()
    {
        Assert.Equal(16, McpToolCatalog.All.Count(t => !t.NeedsOperator));
        Assert.Equal(14, McpToolCatalog.All.Count(t => t.NeedsOperator));
        Assert.True(McpToolCatalog.All.Single(t => t.Name == "mirbad_install_recipe").NeedsOperator);
        McpToolInfo refresh = McpToolCatalog.All.Single(t => t.Name == "mirbad_refresh_recipe_image");
        Assert.True(refresh.NeedsOperator);
        Assert.False(refresh.Destructive);
        Assert.Equal(["modelId"], refresh.Arguments);
        Assert.Equal(["modelId", "operationId?"], McpToolCatalog.All.Single(t => t.Name == "mirbad_get_recipe_install").Arguments);
        Assert.True(McpToolCatalog.All.Single(t => t.Name == "mirbad_preview_recipe").ReadOnly);
        Assert.True(McpToolCatalog.All.Single(t => t.Name == "mirbad_get_model_logs").ReadOnly);
        Assert.Equal(
            ["mirbad_cancel_job", "mirbad_delete_model", "mirbad_delete_stable_name", "mirbad_stop_model"],
            McpToolCatalog.All.Where(t => t.Destructive).Select(t => t.Name).Order(StringComparer.Ordinal));

        McpToolInfo start = McpToolCatalog.All.Single(t => t.Name == "mirbad_start_model");
        Assert.Equal(["modelId", "force?"], start.Arguments);
    }

    [Fact]
    public void ListsEveryTool_WithItsDescriptionScopeAndRisk_OnTheToolsPart()
    {
        using var ctx = new BunitContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("access/mcp?tab=tools&tools-size=all");
        var cut = Render(ctx);

        Assert.Equal(McpToolCatalog.All.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), cut.Find("[data-testid=mcp-tool-count]").TextContent);
        Assert.Equal(McpToolCatalog.All.Count, cut.FindAll("[data-testid=mcp-tools] tbody tr").Count);
        foreach (McpToolInfo tool in McpToolCatalog.All)
        {
            var row = cut.Find($"[data-testid=mcp-tool-{tool.Name}]");
            Assert.Contains(tool.Description, row.TextContent, StringComparison.Ordinal);
            Assert.Equal(tool.NeedsOperator ? "MCP Operator" : "MCP Read", row.QuerySelector($"[data-testid=mcp-scope-{tool.Name}]")!.TextContent);
            string risk = tool.Destructive ? "Destructive" : tool.ReadOnly ? "Read only" : "Changes state";
            Assert.Equal(risk, row.QuerySelector($"[data-testid=mcp-risk-{tool.Name}]")!.TextContent.Trim());
            Assert.Equal(tool.Destructive, row.ClassList.Contains("c-bad"));
        }

        // Scope and Risk are two columns, so the logs tool reads "MCP Operator · Read only" (missed.md 7.22).
        var logs = cut.Find("[data-testid=mcp-tool-mirbad_get_model_logs]");
        Assert.Equal("MCP Operator", logs.QuerySelector("[data-testid=mcp-scope-mirbad_get_model_logs]")!.TextContent);
        Assert.Equal("Read only", logs.QuerySelector("[data-testid=mcp-risk-mirbad_get_model_logs]")!.TextContent.Trim());
        Assert.Contains("logs can hold prompts", logs.TextContent, StringComparison.Ordinal);
        Assert.Contains("? = optional", cut.Find("[data-testid=mcp-tools] thead").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void TheTwoParts_AreNamedInThePageHead_WithTheToolCount_AndKeptInTheAddress()
    {
        using var ctx = new BunitContext();
        var nav = ctx.Services.GetRequiredService<NavigationManager>();
        var cut = Render(ctx);

        Assert.Equal("MCP", cut.Find("[data-testid=page-title]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=access-tabs]"));
        Assert.Equal("true", cut.Find("[data-testid=mcp-parts-tab-setup]").GetAttribute("aria-selected"));
        int destructive = McpToolCatalog.All.Count(t => t.Destructive);
        Assert.Equal(McpToolCatalog.All.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), cut.Find("[data-testid=mcp-parts-tab-tools-count]").TextContent);
        Assert.Equal($"{destructive} destructive", cut.Find("[data-testid=mcp-parts-tab-tools-badge]").TextContent.Trim());
        Assert.NotNull(cut.Find("#tabpanel-setup[role=tabpanel]"));
        Assert.Empty(cut.FindAll("[data-testid=mcp-tools]"));

        cut.Find("[data-testid=mcp-parts-tab-tools]").Click();

        Assert.EndsWith("?tab=tools", nav.Uri, StringComparison.Ordinal);
        Assert.NotNull(cut.Find("#tabpanel-tools[role=tabpanel] [data-testid=mcp-tools]"));
        Assert.Empty(cut.FindAll("[data-testid=mcp-clients]"));

        // A reload or a shared link opens the same part.
        using var again = new BunitContext();
        again.Services.GetRequiredService<NavigationManager>().NavigateTo("access/mcp?tab=tools");
        Assert.NotNull(Render(again).Find("[data-testid=mcp-tools]"));
    }

    [Fact]
    public void TheToolsTable_HasSixFilters_ASearch_AndAPager()
    {
        using var ctx = new BunitContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo("access/mcp?tab=tools");
        var cut = Render(ctx);
        var all = McpToolCatalog.All;

        Assert.Equal(
            [$"All {all.Count}", $"MCP Read {all.Count(t => !t.NeedsOperator)}", $"MCP Operator {all.Count(t => t.NeedsOperator)}",
             $"Read only {all.Count(t => t.ReadOnly)}", $"Changes state {all.Count(t => !t.ReadOnly && !t.Destructive)}", $"Destructive {all.Count(t => t.Destructive)}"],
            cut.FindAll("[data-testid=mcp-tools-filter] button").Select(b => b.TextContent.Trim()));
        Assert.Equal(10, cut.FindAll("[data-testid=mcp-tools] tbody tr").Count);
        Assert.Equal($"1–10 of {all.Count} tools", cut.Find("[data-testid=mcp-tools-pager-range]").TextContent);

        cut.Find("[data-testid=mcp-filter-destructive]").Click();
        Assert.Equal("true", cut.Find("[data-testid=mcp-filter-destructive]").GetAttribute("aria-pressed"));
        Assert.Equal(
            all.Where(t => t.Destructive).Select(t => t.Name),
            cut.FindAll("[data-testid=mcp-tools] tbody tr").Select(r => r.QuerySelector(".c-name")!.TextContent));

        cut.Find("[data-testid=mcp-filter-all]").Click();
        cut.Find("[data-testid=mcp-tools-search]").Input("TAIL?");
        Assert.Equal(["mirbad_get_model_logs"], cut.FindAll("[data-testid=mcp-tools] tbody tr").Select(r => r.QuerySelector(".c-name")!.TextContent));

        cut.Find("[data-testid=mcp-tools-search]").Input("no-such-tool");
        Assert.NotNull(cut.Find("[data-testid=mcp-tools-none]"));
        cut.Find("[data-testid=mcp-tools-clear]").Click();
        Assert.Equal(10, cut.FindAll("[data-testid=mcp-tools] tbody tr").Count);
    }

    [Fact]
    public async Task KeyPanel_ListsActiveKeysWithAnMcpScope_AndSaysHowManyInItsHead()
    {
        using var ctx = new BunitContext();
        var store = new MirbadLLM.UnitTests.Router.Fakes.FakeApiKeyStore();
        store.AddActiveKey("ssk_inference1", ApiKeyScope.Inference, "chat-app");
        var both = store.AddActiveKey("ssk_laptop1234", ApiKeyScope.McpRead, "laptop");
        await store.UpdateScopesAsync(both.Id, [ApiKeyScope.Inference, ApiKeyScope.McpRead, ApiKeyScope.McpOperator], Xunit.TestContext.Current.CancellationToken);
        store.AddRevokedKey("ssk_oldreader1", ApiKeyScope.McpRead, "old-reader");
        ctx.Services.AddSingleton<IApiKeyStore>(store);

        var cut = Render(ctx);

        string keys = cut.Find("[data-testid=mcp-keys]").TextContent;
        Assert.Contains("laptop", keys, StringComparison.Ordinal);
        Assert.Contains("MCP Operator", keys, StringComparison.Ordinal);
        Assert.DoesNotContain("chat-app", keys, StringComparison.Ordinal);
        Assert.DoesNotContain("old-reader", keys, StringComparison.Ordinal);
        Assert.DoesNotContain("ssk_laptop1234", cut.Markup, StringComparison.Ordinal);
        Assert.Equal("1 key with MCP access", cut.Find("[data-testid=mcp-keys-state]").TextContent.Trim());
    }

    [Fact]
    public void WithNoMcpKey_TheKeyCardSaysSoInItsHead_AndTheClientsKeepThePlaceholder()
    {
        using var ctx = new BunitContext();
        var store = new MirbadLLM.UnitTests.Router.Fakes.FakeApiKeyStore();
        store.AddActiveKey("ssk_inference1", ApiKeyScope.Inference, "chat-app");
        ctx.Services.AddSingleton<IApiKeyStore>(store);

        var cut = Render(ctx);

        Assert.Equal("No key with MCP access", cut.Find("[data-testid=mcp-keys-state]").TextContent.Trim());
        Assert.Equal("access/keys", cut.Find("[data-testid=mcp-keys-none] a").GetAttribute("href"));
        Assert.Contains("<your MCP key>", cut.Find("[data-testid=mcp-env-bash-snippet]").TextContent, StringComparison.Ordinal);
        cut.Find("[data-testid=mcp-client-tabs-tab-claude-code]").Click();
        Assert.NotNull(cut.Find("[data-testid=mcp-claude-code-snippet]"));
    }

    [Fact]
    public void TheEnvironmentVariable_IsOneSnippetPerShell_ChosenOnceForCodexAndClaudeCode()
    {
        using var ctx = new BunitContext();
        var module = ctx.JSInterop.SetupModule("./interop.js");
        module.Setup<bool>("copyText", _ => true).SetResult(true);
        var cut = Render(ctx);

        Assert.Equal("# macOS and Linux: add to ~/.zshrc or ~/.bashrc\nexport MIRBAD_MCP_KEY=\"<your MCP key>\"", cut.Find("[data-testid=mcp-env-bash-snippet]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=mcp-env-powershell-snippet]"));

        cut.Find("[data-testid=mcp-shell-powershell]").Click();
        Assert.Empty(cut.FindAll("[data-testid=mcp-env-bash-snippet]"));
        cut.Find("[data-testid=copy-mcp-env-powershell]").Click();
        Assert.Equal(
            "# Windows PowerShell\n[Environment]::SetEnvironmentVariable(\"MIRBAD_MCP_KEY\", \"<your MCP key>\", \"User\")",
            ((string)Assert.Single(module.Invocations["copyText"]).Arguments[0]!).ReplaceLineEndings("\n"));

        cut.Find("[data-testid=mcp-client-tabs-tab-claude-code]").Click();
        Assert.NotNull(cut.Find("[data-testid=mcp-env-powershell-snippet]"));
        Assert.Equal("true", cut.Find("[data-testid=mcp-shell-powershell]").GetAttribute("aria-pressed"));
    }

    [Fact]
    public void ClaudeDesktop_AsksWhichNetworkFirst_AndShowsOnePathAtATime()
    {
        using var ctx = new BunitContext();
        var cut = Render(ctx);
        cut.Find("[data-testid=mcp-client-tabs-tab-claude-desktop]").Click();

        Assert.Contains("connect from Anthropic's cloud", cut.Find("[data-testid=mcp-desktop-warning]").TextContent, StringComparison.Ordinal);
        Assert.Equal("true", cut.Find("[data-testid=mcp-network-private]").GetAttribute("aria-pressed"));
        Assert.Contains("mcp-remote@0.1.38", cut.Find("[data-testid=mcp-desktop-private]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=mcp-desktop-public]"));

        cut.Find("[data-testid=mcp-network-public]").Click();
        Assert.Contains("No sign-in", cut.Find("[data-testid=mcp-desktop-public]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=mcp-desktop-private]"));
        Assert.Empty(cut.FindAll("[data-testid=mcp-claude-desktop-snippet]"));
    }

    [Fact]
    public void ThePlainHttpWarning_IsTheFooterOfTheEndpointCard()
    {
        using var ctx = new BunitContext();
        var cut = Render(ctx, "https");

        Assert.StartsWith("Plain HTTP exposes MCP keys", cut.Find("[data-testid=mcp-endpoint] .c-cf [data-testid=mcp-http-warning]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void ARefusedCopy_IsSaidBesideTheButton()
    {
        using var ctx = new BunitContext();
        var module = ctx.JSInterop.SetupModule("./interop.js");
        module.Setup<bool>("copyText", _ => true).SetResult(false);
        var cut = Render(ctx);

        cut.Find("[data-testid=copy-mcp-codex]").Click();

        Assert.Equal("Not copied: the browser refused. Select the text and press Ctrl+C.", cut.Find("[data-testid=copy-mcp-codex-result]").TextContent);
        cut.Find("[data-testid=copy-mcp-url]").Click();
        Assert.Equal("Not copied: the browser refused. Select the address and press Ctrl+C.", cut.Find("[data-testid=copy-mcp-url-result]").TextContent);
    }

    [Fact]
    public void ClientTabs_FillInThisAddress_AndNeverExpandTheKeyInTheShell()
    {
        using var ctx = new BunitContext();
        var cut = Render(ctx);

        string codex = cut.Find("[data-testid=mcp-codex-snippet]").TextContent;
        Assert.Contains("url = \"http://spark:8080/mcp\"", codex, StringComparison.Ordinal);
        Assert.Contains("bearer_token_env_var = \"MIRBAD_MCP_KEY\"", codex, StringComparison.Ordinal);

        cut.Find("[data-testid=mcp-client-tabs-tab-claude-code]").Click();
        Assert.Contains(
            "claude mcp add --transport http --scope user mirbad http://spark:8080/mcp --header 'Authorization: Bearer ${MIRBAD_MCP_KEY}'",
            cut.Find("[data-testid=mcp-claude-code-snippet]").TextContent,
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("http", true)]
    [InlineData("https", false)]
    public void DesktopBridge_AllowsPlainHttp_OnlyForAnHttpAddress(string scheme, bool allowsHttp)
    {
        using var ctx = new BunitContext();
        var cut = Render(ctx, scheme);
        cut.Find("[data-testid=mcp-client-tabs-tab-claude-desktop]").Click();

        string config = cut.Find("[data-testid=mcp-claude-desktop-snippet]").TextContent;
        Assert.Equal(allowsHttp, config.Contains("--allow-http", StringComparison.Ordinal));
        cut.Find("[data-testid=mcp-client-tabs-tab-agent]").Click();
        Assert.Equal(allowsHttp, cut.Find("[data-testid=mcp-prompt-snippet]").TextContent.Contains("--allow-http", StringComparison.Ordinal));
        using var parsed = System.Text.Json.JsonDocument.Parse(config);
        Assert.Equal("npx", parsed.RootElement.GetProperty("mcpServers").GetProperty("mirbad").GetProperty("command").GetString());
    }

    [Fact]
    public void CopyPrompt_SendsTheExactTextWithThisAddress_AndKeepsTheAgentAwayFromTheKey()
    {
        using var ctx = new BunitContext();
        var module = ctx.JSInterop.SetupModule("./interop.js");
        module.Setup<bool>("copyText", _ => true).SetResult(true);
        var cut = Render(ctx);

        // "Ask your agent to set it up" is the fourth client tab (changes.md 7.46); the prompt's text is unchanged.
        Assert.Equal(
            ["Codex", "Claude Code", "Claude Desktop", "Ask your agent"],
            cut.FindAll("[data-testid=mcp-client-tabs-list] [role=tab]").Select(t => t.TextContent.Trim()));
        cut.Find("[data-testid=mcp-client-tabs-tab-agent]").Click();
        cut.Find("[data-testid=copy-mcp-prompt]").Click();

        string prompt = (string)Assert.Single(module.Invocations["copyText"]).Arguments[0]!;
        Assert.Contains("URL: http://spark:8080/mcp", prompt, StringComparison.Ordinal);
        Assert.Contains("MIRBAD_MCP_KEY", prompt, StringComparison.Ordinal);
        Assert.Contains("Never ask me to paste the key", prompt, StringComparison.Ordinal);
        Assert.Contains("Call only mirbad_list_nodes", prompt, StringComparison.Ordinal);
    }

    [Fact]
    public void ConnectPage_NoLongerCarriesTheMcpPanel()
    {
        using var ctx = new BunitContext();
        ctx.Services.AddSingleton<IModelEndpointResolver>(new FakeModelEndpointResolver([]));
        ctx.Services.AddSingleton(Options.Create(new MirbadLLMOptions()));
        var httpContext = new DefaultHttpContext { Request = { Scheme = "http", Host = new HostString("spark", 8080) } };

        var cut = ctx.Render<Connect>(p => p.AddCascadingValue(httpContext));

        Assert.Empty(cut.FindAll("[data-testid=mcp-connect]"));
        Assert.Empty(cut.FindAll("[data-testid=mcp-clients]"));
    }
}
