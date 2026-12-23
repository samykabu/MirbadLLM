using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Core;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Layout;
using MirbadLLM.Web.Components.Pages;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The Overview's controls in the second bar (phase 9 common changes 6 and 7): Scope, Updated, Try a model, Connect a
/// client, Run a model and Add model on the Overview only; Scope changes the address and the page follows it.
/// </summary>
public sealed partial class DashboardGroupingTests
{
    [Fact]
    public async Task TheSecondBar_HoldsTheOverviewsControls_OnTheOverviewOnly()
    {
        var (ctx, _, _) = TwoNodes();
        await using (ctx)
        {
            ctx.Services.AddScoped<LiveDataService>();

            var sub = ctx.Render<SubNav>(p => p.Add(x => x.Address, ""));

            var controls = sub.Find("nav.c-subnav [data-testid=subnav-controls]");
            Assert.Equal("Overview controls", controls.GetAttribute("aria-label"));
            Assert.Contains("c-subnav--ov", sub.Find("nav.c-subnav").ClassList);
            Assert.Empty(sub.FindAll(".c-here"));
            // The links, in the spec's order; Add model is the one primary button and keeps the tour's anchor.
            Assert.Equal(["chat", "access", "models", "models/new"], controls.QuerySelectorAll("a").Select(a => a.GetAttribute("href")));
            Assert.Equal(["Try a model", "Connect a client", "Run a model", "Add model"], controls.QuerySelectorAll("a").Select(a => a.TextContent.Trim()));
            var add = sub.Find("[data-testid=subnav-add-model]");
            Assert.Contains("c-btn--primary", add.ClassList);
            Assert.Equal("add-model", add.GetAttribute("data-tour"));
            Assert.Single(controls.QuerySelectorAll(".c-btn--primary"));
            Assert.NotNull(sub.Find("[data-testid=subnav-updated]"));

            // Three nodes (the revoked one is no choice; the one that waits for approval is): the segmented control.
            sub.WaitForAssertion(() => Assert.NotEmpty(sub.FindAll("[data-testid=subnav-scope]")), TimeSpan.FromSeconds(10));
            Assert.Equal(["All nodes · 3", "DGX Spark", "New box · Pending approval", "Office PC"],
                sub.FindAll("[data-testid=subnav-scope] button").Select(b => Words(b.TextContent)));
            Assert.Equal("true", sub.Find("[data-testid=subnav-scope-all]").GetAttribute("aria-pressed"));
            Assert.Empty(sub.FindAll("[data-testid=subnav-scope-select]"));

            // Every other page keeps its trail and has no controls.
            var models = ctx.Render<SubNav>(p => p.Add(x => x.Address, "models"));
            Assert.Empty(models.FindAll("[data-testid=subnav-controls]"));
            Assert.NotNull(models.Find(".c-here"));
            Assert.DoesNotContain("c-subnav--ov", models.Find("nav.c-subnav").ClassList);
        }
    }

    [Fact]
    public async Task Scope_ChangesTheAddress_AndPressingTheScopedNodeAgainGoesBackToEveryNode()
    {
        var (ctx, _, _) = TwoNodes();
        await using (ctx)
        {
            ctx.Services.AddScoped<LiveDataService>();
            var nav = ctx.Services.GetRequiredService<NavigationManager>();
            nav.NavigateTo("?model=qwen");

            var sub = ctx.Render<SubNav>(p => p.Add(x => x.Address, "?model=qwen"));
            sub.WaitForAssertion(() => Assert.NotEmpty(sub.FindAll("[data-testid=subnav-scope-pc]")), TimeSpan.FromSeconds(10));

            sub.Find("[data-testid=subnav-scope-pc]").Click();
            Assert.Equal("?model=qwen&node=pc", nav.ToBaseRelativePath(nav.Uri));

            // The layout hands the bar the new address; the scoped node is pressed, and pressing it again clears the scope.
            sub.Render(p => p.Add(x => x.Address, "?model=qwen&node=pc"));
            Assert.Equal("true", sub.Find("[data-testid=subnav-scope-pc]").GetAttribute("aria-pressed"));
            Assert.Equal("false", sub.Find("[data-testid=subnav-scope-all]").GetAttribute("aria-pressed"));
            sub.Find("[data-testid=subnav-scope-pc]").Click();
            Assert.Equal("?model=qwen", nav.ToBaseRelativePath(nav.Uri));
        }
    }

    [Fact]
    public async Task Scope_IsASelectAboveFourNodes_WithAllNodesToGoBack()
    {
        var cache = new FakeNodeStatusCache(Dgx(), Pc(), Simple("lab", "Lab"), Simple("mac", "Mac"), Simple("old", "Old box", NodeState.Offline));
        var registry = new ListOnlyNodeRegistry(Record("dgx", "DGX Spark"), Record("pc", "Office PC"), Record("lab", "Lab"), Record("mac", "Mac"), Record("old", "Old box"));
        await using var ctx = Context([Model("qwen", "dgx")], cache: cache, registry: registry);
        ctx.Services.AddScoped<LiveDataService>();
        var nav = ctx.Services.GetRequiredService<NavigationManager>();

        var sub = ctx.Render<SubNav>(p => p.Add(x => x.Address, ""));
        sub.WaitForAssertion(() => Assert.NotEmpty(sub.FindAll("[data-testid=subnav-scope-select]")), TimeSpan.FromSeconds(10));

        var select = sub.Find("[data-testid=subnav-scope-select]");
        Assert.Equal(["All nodes · 5", "DGX Spark · Online", "Lab · Online", "Mac · Online", "Office PC · Online", "Old box · Offline"],
            select.QuerySelectorAll("option").Select(o => Words(o.TextContent)));
        Assert.Empty(sub.FindAll("[data-testid=subnav-scope-reset]"));

        select.Change("old");
        Assert.Equal("?node=old", nav.ToBaseRelativePath(nav.Uri));

        sub.Render(p => p.Add(x => x.Address, "?node=old"));
        Assert.True(sub.Find("[data-testid=subnav-scope-select] option[value=old]").HasAttribute("selected"));
        sub.Find("[data-testid=subnav-scope-reset]").Click();
        Assert.Equal("", nav.ToBaseRelativePath(nav.Uri));
    }

    [Fact]
    public void ThePage_FollowsTheAddress_WhenTheSecondBarScopesIt()
    {
        var (ctx, _, _) = TwoNodes(history: new NodeMetricsHistory());
        using (ctx)
        {
            var nav = ctx.Services.GetRequiredService<NavigationManager>();
            var cut = ctx.Render<Dashboard>();
            Assert.Equal("true", cut.Find("[data-testid=node-option-all]").GetAttribute("aria-pressed"));

            // What SubNav's Scope does: it changes ?node= and nothing else.
            nav.NavigateTo("?node=pc", replace: true);
            cut.WaitForAssertion(() => Assert.Equal("true", cut.Find("[data-testid=node-option-pc]").GetAttribute("aria-pressed")));
            Assert.Equal("Showing Office PC All nodes", Words(cut.Find("[data-testid=overview-verdict-scope]").TextContent));
            Assert.Empty(cut.FindAll("[data-testid=model-row-qwen]"));

            nav.NavigateTo("?node=all", replace: true);
            cut.WaitForAssertion(() => Assert.Equal("true", cut.Find("[data-testid=node-option-all]").GetAttribute("aria-pressed")));
            Assert.Empty(cut.FindAll("[data-testid=overview-verdict-scope]"));
        }
    }
}
