namespace MirbadLLM.Web.Components.Ui;

/// <summary>
/// Marks a routable page that draws option C itself: its root is <c>&lt;CPage&gt;</c>. Write
/// <c>@attribute [RebuiltPage]</c> under the page's <c>@page</c> lines in the same change that rebuilds it. The
/// layout reads it through <c>NavMap</c>: a rebuilt page gets the bare frame of the new shell, and a page without the
/// mark is wrapped in the old page frame (the padding and the classes of app.css it was written for) until its phase
/// rebuilds it. <c>NavMapTests</c> fails the build when the mark and the page's markup disagree.
/// A page with several routes of which only some are rebuilt names them, e.g.
/// <c>[RebuiltPage("/models/{Id}/settings", "/models/{Id}")]</c>; without names every route of the page is rebuilt.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class RebuiltPageAttribute(params string[] templates) : Attribute
{
    /// <summary>The route templates that draw option C; empty means every route of the page.</summary>
    public IReadOnlyList<string> Templates { get; } = templates;
}
