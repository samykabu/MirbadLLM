using System.Runtime.CompilerServices;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names

/// <summary>
/// Ui/LeaveGuard (BUILD-PHASE5 contract 3): while the page says it has unsaved changes, an app navigation and Back or
/// Forward (the history hook of js/shell.js presses the guard's button) ask the page; the page's yes takes the held
/// navigation once, its no drops it; a clean page is never in the way.
/// </summary>
public sealed class LeaveGuardTests
{
    private sealed class Page
    {
        public List<string?> Asked { get; } = [];
    }

    private static (BunitContext Ctx, IRenderedComponent<LeaveGuard> Guard, Page Page, NavigationManager Nav) Render(bool dirty)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Strict;
        var page = new Page();
        var guard = ctx.Render<LeaveGuard>(p => p
            .Add(g => g.Dirty, dirty)
            .Add(g => g.OnAsk, (string? target) => page.Asked.Add(target)));
        return (ctx, guard, page, ctx.Services.GetRequiredService<NavigationManager>());
    }

    private static string Mark(IRenderedComponent<LeaveGuard> guard) => guard.Find("[data-leave-guard]").GetAttribute("data-leave-guard")!;

    [Fact]
    public async Task AClean_Page_IsNeverInTheWay()
    {
        var (ctx, guard, page, nav) = Render(dirty: false);
        using var _ = ctx;
        var go = ctx.JSInterop.SetupVoid("mirbadllmLeave.go");
        go.SetVoidResult();

        Assert.Equal("clean", Mark(guard));
        Assert.True(guard.Find("[data-leave-guard]").HasAttribute("hidden"));
        await guard.InvokeAsync(() => nav.NavigateTo("models"));
        Assert.EndsWith("/models", nav.Uri, StringComparison.Ordinal);

        // A history step that reaches a page clean by then is taken at once.
        await guard.Find("[data-leave-ask]").ClickAsync(new MouseEventArgs());
        Assert.Single(go.Invocations);
        Assert.Empty(page.Asked);
    }

    [Fact]
    public async Task AnAppNavigation_IsHeldAndAsked_TheYesTakesItOnce()
    {
        var (ctx, guard, page, nav) = Render(dirty: true);
        using var _ = ctx;
        string here = nav.Uri;

        Assert.Equal("dirty", Mark(guard));
        await guard.InvokeAsync(() => nav.NavigateTo("reviews"));
        Assert.Equal(here, nav.Uri);
        Assert.Equal(["reviews"], page.Asked); // the address as the app asked for it

        await guard.InvokeAsync(guard.Instance.LeaveAsync);
        Assert.EndsWith("/reviews", nav.Uri, StringComparison.Ordinal);
        Assert.Single(page.Asked); // the page's own navigation is not asked again
        Assert.Equal("clean", Mark(guard));
    }

    [Fact]
    public async Task TheNo_DropsTheHeldNavigation_AndThePageStaysHeld()
    {
        var (ctx, guard, page, nav) = Render(dirty: true);
        using var _ = ctx;
        string here = nav.Uri;

        await guard.InvokeAsync(() => nav.NavigateTo("reviews"));
        await guard.InvokeAsync(guard.Instance.Stay);
        await guard.InvokeAsync(guard.Instance.LeaveAsync); // nothing is held any more: nothing happens
        Assert.Equal(here, nav.Uri);

        await guard.InvokeAsync(() => nav.NavigateTo("models"));
        Assert.Equal(here, nav.Uri);
        Assert.Equal(2, page.Asked.Count);
    }

    [Fact]
    public async Task BackOrForward_AsksWithNoAddress_TheNoTakesNoStep_TheYesTakesTheStepOnce()
    {
        var (ctx, guard, page, nav) = Render(dirty: true);
        using var _ = ctx;
        string here = nav.Uri;
        var go = ctx.JSInterop.SetupVoid("mirbadllmLeave.go");
        go.SetVoidResult();

        await guard.Find("[data-leave-ask]").ClickAsync(new MouseEventArgs());
        Assert.Equal([null], page.Asked);
        guard.Instance.Stay();
        Assert.Empty(go.Invocations);
        Assert.Equal("dirty", Mark(guard));

        await guard.Find("[data-leave-ask]").ClickAsync(new MouseEventArgs());
        await guard.InvokeAsync(guard.Instance.LeaveAsync);
        Assert.Single(go.Invocations);
        Assert.Equal(here, nav.Uri); // the step is the browser's (shell.js), not an app navigation
        Assert.Equal("clean", Mark(guard));
    }

    [Fact]
    public async Task WhenTheStepCannotBeTaken_ThePageStaysHeld()
    {
        var (ctx, guard, _, _) = Render(dirty: true);
        using var __ = ctx;
        ctx.JSInterop.SetupVoid("mirbadllmLeave.go").SetException(new JSException("mirbadllmLeave is not defined"));

        await guard.Find("[data-leave-ask]").ClickAsync(new MouseEventArgs());
        await guard.InvokeAsync(guard.Instance.LeaveAsync);
        Assert.Equal("dirty", Mark(guard));
    }

    // The part and the history hook meet only through these names; a rename on one side fails here.
    [Fact]
    public void TheShellsHistoryHook_ReadsWhatThePartDraws()
    {
        string shell = RepoFile("src/MirbadLLM.Web/wwwroot/js/shell.js");
        Assert.Contains("document.querySelector('[data-leave-guard=\"dirty\"]')", shell, StringComparison.Ordinal);
        Assert.Contains("guard.querySelector('[data-leave-ask]')", shell, StringComparison.Ordinal);
        Assert.Contains("window.mirbadllmLeave = {", shell, StringComparison.Ordinal);
        Assert.Contains("navigation.addEventListener('navigate', function (event) {", shell, StringComparison.Ordinal); // holds the step before the address moves
        Assert.Contains("window.addEventListener('popstate', function () {", shell, StringComparison.Ordinal); // or puts the address back after it
    }

    private static string RepoFile(string relative, [CallerFilePath] string here = "")
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(here)!);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MirbadLLM.slnx")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return File.ReadAllText(Path.Combine(dir!.FullName, relative));
    }
}
