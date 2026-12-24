using System.Net;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Core;
using MirbadLLM.UnitTests.Auth;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Layout;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The pages outside the menu (redesign changes.md 1.34, 1.36, 1.38, 1.39): the reset steps on Sign in, the question
/// before a password change, the ways out of the Error page, and what Not found offers for an address. Addresses are
/// text written by whoever made the request, so each page is also given one that tries to be markup.
/// </summary>
public sealed class AuthPagesTests
{
    private static CancellationToken Ct => Xunit.TestContext.Current.CancellationToken;

    private static BunitContext NewContext()
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        return ctx;
    }

    // ---------- Sign in: the reset steps ----------

    [Fact]
    public async Task SignIn_HasTheResetSteps_InADialogItsButtonOpens()
    {
        using var factory = new AuthWebFactory();
        using var client = factory.CreateClient();

        string html = await client.GetStringAsync("/login", Ct);

        // The button opens the dialog through the browser's own invoker command, so it works with no circuit.
        var cut = new BunitContext().Render(builder => builder.AddMarkupContent(0, html));
        var opener = cut.Find("[data-testid=login-forgot]");
        Assert.Equal("login-reset", opener.GetAttribute("commandfor"));
        Assert.Equal("show-modal", opener.GetAttribute("command"));
        Assert.Equal("dialog", opener.GetAttribute("aria-haspopup"));
        var dialog = cut.Find("dialog#login-reset");
        Assert.Equal("login-reset-title", dialog.GetAttribute("aria-labelledby"));
        Assert.Equal("Reset a forgotten admin password", cut.Find("#login-reset-title").TextContent);
        Assert.Equal(4, dialog.QuerySelectorAll("[data-testid=reset-steps] li").Length);
        Assert.Contains("admin-password.hash", dialog.TextContent, StringComparison.Ordinal);
        Assert.All(dialog.QuerySelectorAll("button"), b => Assert.Equal("close", b.GetAttribute("command")));
        // No shell around Sign in: no top bar, no menu.
        Assert.Empty(cut.FindAll("[data-testid=activity-button]"));
        Assert.Single(cut.FindAll("main.c-bare"));
    }

    // ---------- Admin profile: the change asks first ----------

    [Fact]
    public void ThePasswordChange_AsksFirst_AndOnlyWhenTheBrowserFoundNoFault()
    {
        using var ctx = NewContext();
        var check = ctx.JSInterop.Setup<bool>("mirbadAuth.check");
        var cut = ctx.Render<ProfilePasswordChange>();
        var button = cut.Find("[data-testid=profile-change]");
        Assert.Equal("dialog", button.GetAttribute("aria-haspopup"));
        Assert.True(button.HasAttribute("data-password-ask"));
        Assert.Equal("false", cut.Find("[data-testid=profile-confirm]").GetAttribute("data-open"));

        // A field at fault: the browser says so on the field, and no question is asked.
        check.SetResult(false);
        button.Click();
        Assert.Equal("false", cut.Find("[data-testid=profile-confirm]").GetAttribute("data-open"));
        ctx.JSInterop.VerifyNotInvoke("mirbadAuth.send");
    }

    [Fact]
    public void ThePasswordChange_IsSentOnlyAfterTheConfirmation_AndTheServerNeverSeesThePasswords()
    {
        using var ctx = NewContext();
        ctx.JSInterop.Setup<bool>("mirbadAuth.check").SetResult(true);
        var cut = ctx.Render<ProfilePasswordChange>();

        cut.Find("[data-testid=profile-change]").Click();

        var dialog = cut.Find("[data-testid=profile-confirm]");
        Assert.Equal("true", dialog.GetAttribute("data-open"));
        Assert.Equal("c-ui c-dlg", dialog.ClassName);
        Assert.Equal("Change the admin password?", dialog.QuerySelector("h2")!.TextContent);
        Assert.Contains("Every signed-in session ends, this one too.", dialog.TextContent, StringComparison.Ordinal);
        ctx.JSInterop.VerifyNotInvoke("mirbadAuth.send");

        // Cancel sends nothing.
        cut.Find("[data-testid=profile-confirm-cancel]").Click();
        ctx.JSInterop.VerifyNotInvoke("mirbadAuth.send");

        cut.Find("[data-testid=profile-change]").Click();
        var confirm = cut.Find("[data-testid=profile-confirm-confirm]");
        Assert.Equal("Change password and sign out", confirm.TextContent.Trim());
        confirm.Click();

        // The browser sends its own form; the calls to it carry no argument, so no password crosses the circuit.
        var sent = ctx.JSInterop.VerifyInvoke("mirbadAuth.send");
        Assert.Empty(sent.Arguments);
        Assert.All(ctx.JSInterop.Invocations["mirbadAuth.check"], call => Assert.Empty(call.Arguments));
    }

    // ---------- Something went wrong ----------

    private static IRenderedComponent<Error> RenderError(BunitContext ctx, string? failedPath = null, string? query = null, string? referer = null,
        string requestId = "0HN4TEST:00000001")
    {
        var http = new DefaultHttpContext { TraceIdentifier = requestId };
        http.Request.Host = new HostString("console.lan", 8080);
        http.Request.Path = "/Error";
        if (failedPath is not null)
        {
            http.Features.Set<IExceptionHandlerPathFeature>(new ExceptionHandlerFeature { Path = failedPath, Error = new InvalidOperationException("x") });
            http.Request.QueryString = new QueryString(query ?? "");
        }

        if (referer is not null)
        {
            http.Request.Headers.Referer = referer;
        }

        return ctx.Render<Error>(p => p.AddCascadingValue(http));
    }

    [Fact]
    public void Error_SaysWhatFailed_AndOffersEveryWayOut()
    {
        using var ctx = NewContext();

        var cut = RenderError(ctx, "/models/vision-12b/logs", "?tab=runtime", "http://console.lan:8080/models?state=failed");

        Assert.Equal("Something went wrong", cut.Find("h1").TextContent);
        Assert.Equal("/models/vision-12b/logs?tab=runtime", cut.Find("[data-testid=error-address]").TextContent);
        // The request ID, and Copy carrying it for js/auth.js, with the place its outcome is announced right after.
        string id = cut.Find("[data-testid=error-request-id]").TextContent;
        Assert.False(string.IsNullOrWhiteSpace(id));
        var copy = cut.Find("[data-testid=error-copy]");
        Assert.Equal(id, copy.GetAttribute("data-copy"));
        Assert.Equal("status", copy.NextElementSibling!.GetAttribute("role"));

        // Reload tries the failed address again; Overview is the fleet page and is called Overview.
        Assert.Equal("/models/vision-12b/logs?tab=runtime", cut.Find("[data-testid=error-reload]").GetAttribute("href"));
        Assert.Equal("/models/vision-12b/logs?tab=runtime", cut.Find("[data-testid=error-way-reload]").GetAttribute("href"));
        var overview = cut.Find("[data-testid=error-overview]");
        Assert.Equal("./", overview.GetAttribute("href"));
        Assert.Equal("Overview", overview.TextContent.Trim());
        // Back goes where the request came from, named as the menu names it.
        var back = cut.Find("[data-testid=error-way-back]");
        Assert.Equal("/models?state=failed", back.GetAttribute("href"));
        Assert.Equal("Back to Serve › Models", back.GetAttribute("aria-label"));
        // The object of the failed address, through the one place that knows an object's address.
        var model = cut.Find("[data-testid=error-way-object]");
        Assert.Equal(ObjectLinks.Model("vision-12b"), model.GetAttribute("href"));
        Assert.Contains("vision-12b", model.ParentElement!.TextContent, StringComparison.Ordinal);
        // Activity and Find are the shell's: the buttons carry its hooks (contract 3).
        Assert.True(cut.Find("[data-testid=error-activity]").HasAttribute("data-activity-open"));
        Assert.True(cut.Find("[data-testid=error-way-activity]").HasAttribute("data-activity-open"));
        Assert.True(cut.Find("[data-testid=error-way-find]").HasAttribute("data-find-open"));
        Assert.DoesNotContain("Dashboard", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void Error_WithoutARequestId_SaysSo_AndPointsAtTheLogByTime()
    {
        using var ctx = NewContext();
        System.Diagnostics.Activity.Current = null;

        var cut = RenderError(ctx, "/jobs", requestId: "");

        Assert.Equal("not reported for this request", cut.Find("[data-testid=error-no-request-id]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=error-copy]"));
        Assert.Contains("The master's log around", cut.Find("[data-testid=error-what]").TextContent, StringComparison.Ordinal);
        Assert.Contains("UTC", cut.Find("[data-testid=page-stamp]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Error_WhenTheObjectsOwnPageFailed_OffersTheListInstead()
    {
        using var ctx = NewContext();

        var cut = RenderError(ctx, "/" + ObjectLinks.Node("node-b"));

        var way = cut.Find("[data-testid=error-way-object]");
        Assert.Equal(NavMap.Operate.Items.First(i => i.Key == "nodes").Href, way.GetAttribute("href"));
        Assert.Contains("node-b", way.ParentElement!.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Error_OpenedByItsOwnAddress_ClaimsNoObject_AndNoPlaceToGoBackTo()
    {
        using var ctx = NewContext();

        var cut = RenderError(ctx);

        Assert.Equal("/Error", cut.Find("[data-testid=error-address]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=error-way-object]"));
        Assert.Empty(cut.FindAll("[data-testid=error-way-back]"));
        Assert.Contains("use the browser's Back button", cut.Find("[data-testid=error-no-back]").TextContent, StringComparison.Ordinal);
        Assert.True(cut.Find("[data-testid=error-way-find]").HasAttribute("data-find-open"));
    }

    // A request that fails after the app's own pipeline found no endpoint for it: what a page that throws looks like to
    // the exception handler, without adding a failing page to the product.
    private sealed class FailingAddress : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            app.Use((http, following) => http.Request.Path.StartsWithSegments("/fails", StringComparison.Ordinal)
                ? throw new InvalidOperationException("The page failed.")
                : following(http));
        };
    }

    [Fact]
    public async Task Error_InTheRealApp_AnswersAFailedRequest_WithItsAddress_AndTheWaysOut()
    {
        // Outside Development, where Program.cs hands a failed request to this page.
        using var factory = new AuthWebFactory { SignedInAs = UserRole.Admin };
        using var client = factory.WithWebHostBuilder(b => b.UseEnvironment("Production")
            .ConfigureTestServices(services => services.AddSingleton<IStartupFilter>(new FailingAddress()))).CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/fails/%3Cb%3Ehere?lines=200");
        request.Headers.Referrer = new Uri(client.BaseAddress!, "/models");

        using var response = await client.SendAsync(request, Ct);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        string html = await response.Content.ReadAsStringAsync(Ct);
        Assert.Contains("Something went wrong", html, StringComparison.Ordinal);
        Assert.DoesNotContain("The page failed.", html, StringComparison.Ordinal); // the cause stays in the log
        var cut = new BunitContext().Render(builder => builder.AddMarkupContent(0, html));
        Assert.Equal("/fails/<b>here?lines=200", cut.Find("[data-testid=error-address]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=error-address] b"));
        Assert.Equal(cut.Find("[data-testid=error-request-id]").TextContent, cut.Find("[data-testid=error-copy]").GetAttribute("data-copy"));
        Assert.Equal("/fails/<b>here?lines=200", cut.Find("[data-testid=error-reload]").GetAttribute("href"));
        Assert.Equal("/models", cut.Find("[data-testid=error-way-back]").GetAttribute("href"));
        Assert.True(cut.Find("[data-testid=error-way-activity]").HasAttribute("data-activity-open"));
        Assert.True(cut.Find("[data-testid=error-way-find]").HasAttribute("data-find-open"));
        // The top bar only: the menu works, and there is no second bar for a page outside the menu.
        Assert.NotEmpty(cut.FindAll("[data-testid=activity-button]"));
    }

    [Theory]
    [InlineData("https://evil.example/models")]
    [InlineData("http://console.lan:9999/models")]
    [InlineData("not an address")]
    public void Error_GoesBackOnlyToAPageOfThisConsole(string referer)
    {
        using var ctx = NewContext();

        var cut = RenderError(ctx, "/jobs", referer: referer);

        Assert.Empty(cut.FindAll("[data-testid=error-way-back]"));
        Assert.DoesNotContain("evil.example", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void Error_PrintsTheFailedAddressAsText_AndNeverLinksToAnotherSite()
    {
        using var ctx = NewContext();

        var cut = RenderError(ctx, "//evil.example/<img src=x onerror=alert(1)>" + new string('a', 400));

        Assert.Empty(cut.FindAll("img"));
        Assert.StartsWith("//evil.example/<img src=x", cut.Find("[data-testid=error-address]").TextContent, StringComparison.Ordinal);
        Assert.Equal(LocalAddress.ShownLength + 1, cut.Find("[data-testid=error-address]").TextContent.Length);
        // An address a browser would read as another site is not made a link: Reload opens the Overview.
        Assert.Equal("./", cut.Find("[data-testid=error-reload]").GetAttribute("href"));
        Assert.All(cut.FindAll("a"), a => Assert.DoesNotContain("evil.example", a.GetAttribute("href"), StringComparison.Ordinal));
    }

    // ---------- Page not found ----------

    private static ModelDefinition Model(string id, string node, string servedName) => new()
    {
        Id = id,
        ServedName = servedName,
        ModelPath = "checkpoint",
        MemoryBudgetGiB = 8,
        Placement = new ModelPlacement(node, null),
    };

    private static IRenderedComponent<NotFound> RenderNotFound(BunitContext ctx, string address, bool fleet = true)
    {
        if (fleet)
        {
            var runtime = new FakeModelRuntime();
            runtime.SetStatus(new("coder-30b", ModelState.Ready));
            runtime.SetStatus(new("vision-12b", ModelState.Failed, Error: "CUDA out of memory"));
            ctx.Services.AddSingleton<IModelRegistry>(new FakeModelRegistry(
                [Model("coder-30b", "node-a", "example-coder-30b"), Model("vision-12b", "node-b", "example-vision-12b"), Model("embed-small", "node-b", "example-embed-small")]));
            ctx.Services.AddSingleton<IModelRuntime>(runtime);
            ctx.Services.AddSingleton<INodeRegistry>(new ListOnlyNodeRegistry(
                ListOnlyNodeRegistry.Node("node-a") with { DisplayName = "node-a", Approved = true },
                ListOnlyNodeRegistry.Node("node-b") with { DisplayName = "node-b", Approved = true }));
        }

        ctx.Services.AddScoped<LiveDataService>();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo(address);
        return ctx.Render<NotFound>();
    }

    [Fact]
    public async Task NotFound_ForAModelThatDoesNotExist_NamesIt_AndListsTheClosestNamesOfTheFleet()
    {
        await using var ctx = NewContext();

        var cut = RenderNotFound(ctx, "/models/coder-31b/nothing-here");

        Assert.Equal("Page not found", cut.Find("h1").TextContent);
        Assert.Equal("/models/coder-31b/nothing-here", cut.Find("[data-testid=not-found-address]").TextContent);
        cut.WaitForAssertion(() => Assert.Contains("No model is called coder-31b.", cut.Find("[data-testid=not-found-text]").TextContent, StringComparison.Ordinal));
        var closest = cut.FindAll("[data-testid=not-found-closest] li");
        var first = closest[0];
        Assert.Equal("example-coder-30b", first.QuerySelector(".c-t a")!.TextContent);
        Assert.Equal(ObjectLinks.Model("coder-30b"), first.QuerySelector(".c-t a")!.GetAttribute("href"));
        Assert.StartsWith("coder-30b · Ready · node-a", first.QuerySelector("small")!.TextContent, StringComparison.Ordinal);
        Assert.Equal("Open example-coder-30b", first.QuerySelector("a.c-btn")!.GetAttribute("aria-label"));
        Assert.DoesNotContain(closest, li => li.TextContent.Contains("embed-small", StringComparison.Ordinal));
    }

    [Fact]
    public async Task NotFound_ForANodeThatDoesNotExist_ListsTheClosestNodes()
    {
        await using var ctx = NewContext();

        var cut = RenderNotFound(ctx, "/nodes/node-bb/gpus");

        cut.WaitForAssertion(() => Assert.Contains("No node is called node-bb.", cut.Find("[data-testid=not-found-text]").TextContent, StringComparison.Ordinal));
        var links = cut.FindAll("[data-testid=not-found-closest] .c-t a").Select(a => a.GetAttribute("href")).ToArray();
        Assert.Contains(ObjectLinks.Node("node-b"), links);
        Assert.Contains(ObjectLinks.Node("node-a"), links);
    }

    [Fact]
    public async Task NotFound_DoesNotSayAnObjectIsMissing_WhenItExists_OrWhenTheFleetCannotBeRead()
    {
        await using var known = NewContext();
        var exists = RenderNotFound(known, "/models/coder-30b/nothing-here");
        exists.WaitForAssertion(() => Assert.Contains("exists, but it has no page at this address", exists.Find("[data-testid=not-found-text]").TextContent, StringComparison.Ordinal));

        await using var unread = NewContext();
        var blind = RenderNotFound(unread, "/nodes/node-bb/gpus", fleet: false);
        blind.WaitForAssertion(() => Assert.StartsWith("Nothing lives at this address.", blind.Find("[data-testid=not-found-text]").TextContent, StringComparison.Ordinal));
        Assert.Empty(blind.FindAll("[data-testid=not-found-closest]"));
    }

    [Fact]
    public async Task NotFound_ForAnyOtherAddress_ListsTheClosestPagesOfTheMenu_AndTheOldAddressesFromTheMap()
    {
        await using var ctx = NewContext();
        var saved = NavMap.Evaluate.Items.First(i => i.Key == "saved");

        // The address of Saved runs with a letter missing.
        var cut = RenderNotFound(ctx, "/" + saved.Href.Replace("history", "histry", StringComparison.Ordinal));

        Assert.StartsWith("Nothing lives at this address.", cut.Find("[data-testid=not-found-text]").TextContent, StringComparison.Ordinal);
        Assert.Equal(saved.Href, cut.Find("[data-testid=not-found-closest] .c-t a").GetAttribute("href"));
        // The ways out: Find is the shell's hook; the lists and the Overview come from the map.
        Assert.True(cut.Find("[data-testid=not-found-find]").HasAttribute("data-find-open"));
        Assert.Equal(NavMap.Operate.Items.First(i => i.Key == "nodes").Href, cut.Find("[data-testid=not-found-nodes]").GetAttribute("href"));
        Assert.Equal(NavMap.Serve.Items.First(i => i.Key == "models").Href, cut.Find("[data-testid=not-found-models]").GetAttribute("href"));
        var overview = cut.Find("[data-testid=not-found-overview]");
        Assert.Equal(("./", "Overview"), (overview.GetAttribute("href"), overview.TextContent.Trim()));
        Assert.DoesNotContain("Dashboard", cut.Markup, StringComparison.Ordinal);

        // One row per old address of the map, each opening where the map says.
        var rows = cut.FindAll("[data-testid=not-found-moved] tbody tr");
        Assert.Equal(NavMap.Aliases.Count, rows.Count);
        Assert.All(NavMap.Aliases.Zip(rows), pair =>
        {
            Assert.Equal(pair.First.Old, pair.Second.Children[0].TextContent);
            Assert.Equal(pair.First.Name, pair.Second.Children[1].TextContent);
            Assert.Equal(pair.First.Now == "/" ? "./" : pair.First.Now.TrimStart('/'), pair.Second.QuerySelector("a")!.GetAttribute("href"));
            Assert.Equal(pair.First.Keeps, pair.Second.Children[2].TextContent);
        });
    }

    [Fact]
    public async Task NotFound_InTheRealApp_Answers404_AndPrintsTheAddressAsText()
    {
        using var factory = new AuthWebFactory { SignedInAs = UserRole.Admin };
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/nodes/dgxx/%3Cimg%20src=x%20onerror=alert(1)%3E?x=%22%3E%3Cscript%3Ealert(2)%3C/script%3E", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        string html = await response.Content.ReadAsStringAsync(Ct);
        Assert.DoesNotContain("<img src=x", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>alert(2)", html, StringComparison.Ordinal);
        Assert.Contains("/nodes/dgxx/&lt;img src=x onerror=alert(1)&gt;", html, StringComparison.Ordinal);
        // The address names a node that does not exist; the node the test fleet has is the closest name. A page run in
        // place of a 404 is sent as first rendered, so this also proves the fleet is read before that render.
        Assert.Contains("No node is called", html, StringComparison.Ordinal);
        Assert.Contains($"href=\"{ObjectLinks.Node("dgx")}\"", html, StringComparison.Ordinal);
        Assert.Contains("data-testid=\"not-found-moved\"", html, StringComparison.Ordinal);

        // A node that exists, at an address that has no page: the page does not say the node is missing.
        using var exists = await client.GetAsync("/nodes/dgx/nothing/here", Ct);
        Assert.Equal(HttpStatusCode.NotFound, exists.StatusCode);
        Assert.Contains("exists, but it has no page at this address", await exists.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    // ---------- The closest names ----------

    [Theory]
    [InlineData("coder-31b", "coder-30b")]
    [InlineData("example-coder", "coder-30b")]
    [InlineData("vison-12b", "vision-12b")]
    public void Closest_FindsATypingMistake_ByIdOrByName(string wanted, string expected)
    {
        (string Id, string Name)[] models = [("coder-30b", "example-coder-30b"), ("vision-12b", "example-vision-12b"), ("planner-3b", "example-planner-3b")];

        Assert.Equal(expected, Closest.To(wanted, models, m => $"{m.Id} {m.Name}")[0].Id);
    }

    [Fact]
    public void Closest_OffersNothing_WhenNothingIsClose_AndNeverMoreThanAsked()
    {
        string[] names = ["coder-30b", "coder-31b", "coder-32b", "coder-33b", "vision-12b"];

        Assert.Empty(Closest.To("zzzz-qqqq", names, n => n));
        // Half of the letter pairs in common is a shared prefix, not a close name.
        Assert.Empty(Closest.To("fake-codr", ["fake-chat-large"], n => n));
        Assert.Empty(Closest.To("", names, n => n));
        Assert.Equal(3, Closest.To("coder-3b", names, n => n).Count);
    }
}
