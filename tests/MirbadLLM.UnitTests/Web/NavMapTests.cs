using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using MirbadLLM.Web.Components.Layout;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The menu mapping (redesign changes.md 0.1; review XC-01, SH-02): every routable page has one place in
/// <see cref="NavMap"/>, the map names no route that does not exist, and every link of the menu leads to the place
/// that marks it as current.
/// </summary>
public sealed partial class NavMapTests
{
    private static readonly Assembly Web = typeof(NavMap).Assembly;

    private static IEnumerable<(Type Page, string Template)> RoutablePages() =>
        Web.GetTypes().SelectMany(t => t.GetCustomAttributes<RouteAttribute>().Select(r => (t, r.Template)));

    private static string Sample(string template) => Parameter().Replace(template, "x1");

    [Fact]
    public void EveryRoutablePage_HasOnePlaceInTheMenu()
    {
        var pages = RoutablePages().ToList();
        Assert.NotEmpty(pages);
        foreach (var (page, template) in pages)
        {
            Assert.True(NavMap.Templates.Count(t => t == template) == 1, $"{page.Name} ({template}) needs exactly one row in NavMap.");
            var place = NavMap.Find(Sample(template));
            Assert.True(place.Found, $"{template} was not found by its own address.");
            Assert.Equal(template, place.Template);
            if (place.Frame == NavFrame.App)
            {
                Assert.True(place.Goal is not null && place.Item is not null, $"{template} is drawn in the shell and needs a goal and a page of that goal.");
                Assert.Contains(place.Item, place.Goal!.Items);
            }
            else
            {
                Assert.True(place.Goal is null && place.Item is null, $"{template} belongs to no goal.");
            }
        }
    }

    [Fact]
    public void TheMap_NamesOnlyRoutesThatExist()
    {
        var real = RoutablePages().Select(p => p.Template).ToHashSet(StringComparer.Ordinal);
        var unknown = NavMap.Templates.Where(t => !real.Contains(t)).ToList();
        Assert.True(unknown.Count == 0, "NavMap rows without a page: " + string.Join(", ", unknown));
    }

    [Fact]
    public void TheTopBar_HoldsTheFiveGoals_InOrder()
    {
        Assert.Equal(["Overview", "Serve", "Evaluate", "Operate", "Access"], NavMap.TopBar.Select(g => g.Label));
        Assert.DoesNotContain(NavMap.Account, NavMap.TopBar);
    }

    [Fact]
    public void EveryMenuLink_LeadsToThePlaceThatMarksIt()
    {
        foreach (var goal in NavMap.Goals)
        {
            Assert.Equal(goal, NavMap.Find(goal.Href).Goal);
            Assert.Equal(goal.Items.Select(i => i.Key).Distinct().Count(), goal.Items.Count);
            foreach (var item in goal.Items)
            {
                var place = NavMap.Find(item.Href);
                Assert.True(place.Goal == goal && place.Item == item, $"{goal.Label} › {item.Label} ({item.Href}) does not mark itself.");
            }
        }
    }

    [Fact]
    public void TheSubMenus_FollowTheDesign()
    {
        Assert.Equal(["Fleet now"], NavMap.Overview.Items.Select(i => i.Label));
        Assert.Equal(["Models", "Add model", "Install from recipe", "Playground"], NavMap.Serve.Items.Select(i => i.Label));
        Assert.Equal(["Summary", "Run a suite", "Evidence Board", "Results library", "Scenarios", "Reviews", "Saved runs", "Publishing"], NavMap.Evaluate.Items.Select(i => i.Label));
        Assert.Equal(["Nodes", "Add node", "Services", "Backups", "Restore", "Releases"], NavMap.Operate.Items.Select(i => i.Label));
        Assert.Equal(["Connect", "API keys", "Tokens", "MCP"], NavMap.Access.Items.Select(i => i.Label));
        Assert.Equal(["Admin profile"], NavMap.Account.Items.Select(i => i.Label));
    }

    [Theory]
    [InlineData("/", "overview", "fleet")]
    [InlineData("", "overview", "fleet")]
    [InlineData("/?node=demo-dgx&window=15m", "overview", "fleet")]
    [InlineData("/monitoring?node=a", "overview", "fleet")]
    [InlineData("/models", "serve", "models")]
    [InlineData("/models/new", "serve", "new")]
    [InlineData("/models/install", "serve", "install")]
    [InlineData("/models/fake-coder", "serve", "models")]
    [InlineData("/models/fake-coder/settings", "serve", "models")]
    [InlineData("/models/fake-coder/overview", "serve", "models")]
    [InlineData("/models/fake-coder/logs", "serve", "models")]
    [InlineData("/models/fake-coder/benchmark", "serve", "models")]
    [InlineData("/models/fake-coder/tune", "serve", "models")]
    [InlineData("/chat", "serve", "chat")]
    [InlineData("/evaluate", "evaluate", "summary")]
    [InlineData("/benchmark-jobs", "evaluate", "run")]
    [InlineData("/jobs?job=7c9e66797425", "evaluate", "evidence")]
    [InlineData("/benchmarks", "evaluate", "library")]
    [InlineData("/scenarios", "evaluate", "scenarios")]
    [InlineData("/scenario-reviews", "evaluate", "reviews")]
    [InlineData("/benchmark-history", "evaluate", "saved")]
    [InlineData("/benchmark-history/fake-coder", "evaluate", "saved")]
    [InlineData("/almanac-publisher", "evaluate", "publish")]
    [InlineData("/nodes", "operate", "nodes")]
    [InlineData("/nodes/demo-dgx", "operate", "nodes")]
    [InlineData("/add-node", "operate", "add")]
    [InlineData("/services", "operate", "services")]
    [InlineData("/backup", "operate", "backup")]
    [InlineData("/backup?tab=settings", "operate", "backup")]
    [InlineData("/backup?tab=restore", "operate", "restore")]
    [InlineData("/restore", "operate", "restore")]
    [InlineData("/restore?file=mirbadllm-backup-dgx-20261210-030000.json", "operate", "restore")]
    [InlineData("/releases", "operate", "releases")]
    [InlineData("/access", "access", "connect")]
    [InlineData("/connect", "access", "connect")]
    [InlineData("/access/keys", "access", "keys")]
    [InlineData("/keys", "access", "keys")]
    [InlineData("/access/tokens", "access", "tokens")]
    [InlineData("/access/mcp", "access", "mcp")]
    [InlineData("/profile", "account", "profile")]
    [InlineData("/dev/kit", "development", "kit")]
    [InlineData("http://127.0.0.1:8090/access/keys?created=1#k", "access", "keys")]
    [InlineData("MODELS/Fake-Coder/LOGS", "serve", "models")]
    public void AnAddress_HasItsGoalAndPage(string address, string goal, string item)
    {
        var place = NavMap.Find(address);
        Assert.True(place.Found);
        Assert.Equal(NavFrame.App, place.Frame);
        Assert.Equal(goal, place.Goal?.Key);
        Assert.Equal(item, place.Item?.Key);
    }

    [Theory]
    [InlineData("/login", NavFrame.Bare)]
    [InlineData("/login?returnUrl=%2Fmodels", NavFrame.Bare)]
    [InlineData("/Error", NavFrame.Plain)]
    [InlineData("/not-found", NavFrame.Plain)]
    public void PagesOutsideTheGoals_HaveNoGoal(string address, NavFrame frame)
    {
        var place = NavMap.Find(address);
        Assert.True(place.Found);
        Assert.Equal(frame, place.Frame);
        Assert.Null(place.Goal);
        Assert.Null(place.Item);
    }

    [Theory]
    [InlineData("/nothing-here")]
    [InlineData("/models/a/b/c")]
    [InlineData("/access/keys/extra")]
    public void AnUnknownAddress_GetsThePlainFrame_AndIsNotFound(string address)
    {
        var place = NavMap.Find(address);
        Assert.False(place.Found);
        Assert.Equal(NavFrame.Plain, place.Frame);
        Assert.Null(place.Goal);
    }

    [Theory]
    [InlineData("/models/fake-coder/logs", NavSubject.Model, "fake-coder")]
    [InlineData("/models/owner%2Fname%20x", NavSubject.Model, "owner/name x")]
    [InlineData("/benchmark-history/fake-coder", NavSubject.Model, "fake-coder")]
    [InlineData("/nodes/demo-dgx", NavSubject.Node, "demo-dgx")]
    [InlineData("/jobs?scenario=s&job=7c9e66797425", NavSubject.Job, "7c9e66797425")]
    [InlineData("/jobs", NavSubject.Job, null)]
    [InlineData("/models", NavSubject.None, null)]
    [InlineData("/models/new", NavSubject.None, null)]
    public void AnObjectPage_NamesItsObject(string address, NavSubject kind, string? id)
    {
        var place = NavMap.Find(address);
        Assert.Equal(kind, place.Subject);
        Assert.Equal(id, place.SubjectId);
    }

    [Fact]
    public void OldAddresses_LeadWhereTheNewOnesDo()
    {
        Assert.NotEmpty(NavMap.Aliases);
        foreach (var alias in NavMap.Aliases)
        {
            var old = NavMap.Find(alias.Old);
            var now = NavMap.Find(alias.Now);
            Assert.True(old.Found && now.Found, $"{alias.Old} or {alias.Now} is not a route.");
            Assert.Equal(now.Item, old.Item);
        }
    }

    [Fact]
    public void TheTrail_NamesGoalPageAndObject()
    {
        Assert.Equal(["Serve", "Models"], NavMap.Trail(NavMap.Find("/models")));
        Assert.Equal(["Serve", "Models", "example-8b-instruct"], NavMap.Trail(NavMap.Find("/models/example-8b/overview"), "example-8b-instruct"));
        Assert.Equal(["Overview", "Fleet now"], NavMap.Trail(NavMap.Find("/")));
        Assert.Equal(["Account", "Admin profile"], NavMap.Trail(NavMap.Find("/profile")));
        Assert.Empty(NavMap.Trail(NavMap.Find("/not-found")));
    }

    [Fact]
    public void TheRebuiltMark_AgreesWithThePagesMarkup()
    {
        // A page whose root is <CPage> draws option C itself and must say so with @attribute [RebuiltPage]; a page
        // without <CPage> must not, or the layout would take the old page frame away from it.
        string pages = Path.Combine(RepoRoot(), "src", "MirbadLLM.Web", "Components", "Pages");
        var wrong = new List<string>();
        foreach (string file in Directory.EnumerateFiles(pages, "*.razor"))
        {
            string source = File.ReadAllText(file);
            if (!source.Contains("@page ", StringComparison.Ordinal))
            {
                continue;
            }

            bool usesCPage = source.Contains("<CPage", StringComparison.Ordinal);
            bool marked = source.Contains("@attribute [RebuiltPage", StringComparison.Ordinal);
            if (usesCPage != marked)
            {
                wrong.Add($"{Path.GetFileName(file)}: <CPage> {(usesCPage ? "used" : "not used")}, [RebuiltPage] {(marked ? "set" : "not set")}");
            }
        }

        Assert.True(wrong.Count == 0, "Pages whose mark and markup disagree:\n" + string.Join("\n", wrong));
        Assert.True(NavMap.IsRebuilt("/dev/kit"));
        Assert.True(NavMap.Find("/dev/kit").Rebuilt);
        foreach (var (page, template) in RoutablePages())
        {
            var mark = page.GetCustomAttribute<RebuiltPageAttribute>();
            bool rebuilt = mark is not null && (mark.Templates.Count == 0 || mark.Templates.Contains(template, StringComparer.OrdinalIgnoreCase));
            Assert.Equal(rebuilt, NavMap.Find(Sample(template)).Rebuilt);
        }
    }

    [Fact]
    public void TheRebuiltMark_CanNameSomeRoutesOfAPage()
    {
        // Model settings and Add model share a page class; the mark names each of its routes (Add model since phase 5 wave 3).
        Assert.True(NavMap.Find("/models/example-8b/settings").Rebuilt);
        Assert.True(NavMap.Find("/models/example-8b").Rebuilt);
        Assert.True(NavMap.Find("/models/new").Rebuilt);
        Assert.Equal(["/models/{Id}/settings", "/models/{Id}"], new RebuiltPageAttribute("/models/{Id}/settings", "/models/{Id}").Templates);
        Assert.Empty(new RebuiltPageAttribute().Templates);
    }

    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "MirbadLLM.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new DirectoryNotFoundException("MirbadLLM.slnx not found above the test binaries.");
    }

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex Parameter();
}
