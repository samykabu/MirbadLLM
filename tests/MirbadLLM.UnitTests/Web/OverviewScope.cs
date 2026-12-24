using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Web.Components.Pages;

namespace MirbadLLM.UnitTests.Web;

/// <summary>
/// The Overview has no Scope control of its own since phase 9 (V3): the second bar's Scope changes <c>?node=</c> and
/// the page follows the address. Tests scope the page the same way.
/// </summary>
internal static class OverviewScope
{
    /// <summary>What the second bar's Scope does: set <c>?node=</c> (All nodes drops it); the page follows.</summary>
    public static void To(IRenderedComponent<Dashboard> cut, string node)
    {
        var nav = cut.Services.GetRequiredService<NavigationManager>();
        var all = string.Equals(node, Dashboard.AllScope, StringComparison.OrdinalIgnoreCase);
        nav.NavigateTo(nav.GetUriWithQueryParameter("node", all ? null : node), replace: true);
    }

    /// <summary>The node the page shows, as its verdict says it ("Showing Office PC"); null for the whole fleet.</summary>
    public static string? Showing(IRenderedComponent<Dashboard> cut)
    {
        var scope = cut.FindAll("[data-testid=overview-verdict-scope] > span");
        return scope.Count == 0 ? null : scope[0].TextContent.Trim()["Showing ".Length..];
    }
}
