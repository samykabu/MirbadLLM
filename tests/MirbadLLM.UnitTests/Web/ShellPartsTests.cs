using System.Reflection;
using System.Text.RegularExpressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Layout;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The parts of option C's shell (redesign changes.md 0.1 and shell items 1, 4 to 7 and 11): the five goals of the top
/// bar, the second bar with the page's place, the counts, the status chips, and the Help and account menus. The tests
/// that need a fleet of nodes are in <c>DashboardGroupingTests.Shell.cs</c>, next to the fakes they use.
/// </summary>
public sealed partial class ShellPartsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 14, 0, 0, TimeSpan.Zero);

    private static BunitContext Context(IReadOnlyList<ModelDefinition>? models = null, FakeModelRuntime? runtime = null, AuthOptions? auth = null)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton<IModelRegistry>(new FakeModelRegistry(models ?? []));
        ctx.Services.AddSingleton<IModelRuntime>(runtime ?? new FakeModelRuntime());
        ctx.Services.AddSingleton(Options.Create(auth ?? new AuthOptions { AdminPassword = "a-long-enough-password" }));
        ctx.Services.AddSingleton(Options.Create(new MirbadLLMOptions()));
        return ctx;
    }

    private static ModelDefinition Model(string id, string served) => new() { Id = id, ServedName = served, ModelPath = "checkpoint", MemoryBudgetGiB = 8 };

    private static string Words(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    // ---------- the top bar: five goals, the current one marked ----------

    [Fact]
    public void TheTopBar_HoldsTheFiveGoalsInOrder_EachWithItsIconAndName_AndMarksTheCurrentOne()
    {
        using var ctx = Context();

        var cut = ctx.Render<TopBarLive>(p => p.Add(x => x.Goal, "operate"));

        var nav = cut.Find("nav.c-goals");
        Assert.Equal("Goals", nav.GetAttribute("aria-label"));
        Assert.Equal("goals", nav.GetAttribute("data-tour"));
        var links = nav.QuerySelectorAll("a");
        Assert.Equal(["Overview", "Serve", "Evaluate", "Operate", "Access"], links.Select(a => a.QuerySelector(".c-lbl")!.TextContent));
        Assert.Equal(["", "models", "evaluate", "nodes", "access"], links.Select(a => a.GetAttribute("href")));
        Assert.All(links, a => Assert.NotNull(a.QuerySelector("svg.icon")));
        // Nothing is counted in an empty fleet, so each link is named by its goal alone.
        Assert.Equal(["Overview", "Serve", "Evaluate", "Operate", "Access"], links.Select(a => a.GetAttribute("aria-label")));
        Assert.Equal(["Operate"], nav.QuerySelectorAll("a[aria-current=page]").Select(a => a.QuerySelector(".c-lbl")!.TextContent));
        Assert.Empty(nav.QuerySelectorAll(".c-count"));
    }

    [Fact]
    public void APageOutsideTheFiveGoals_MarksNoGoal()
    {
        using var ctx = Context();

        var cut = ctx.Render<TopBarLive>(p => p.Add(x => x.Goal, null));

        Assert.Equal(5, cut.FindAll("nav.c-goals a").Count);
        Assert.Empty(cut.FindAll("nav.c-goals a[aria-current]"));
    }

    [Fact]
    public void TheStaticPartOfTheTopBar_HasTheBrandFindAndTheThemeToggle_WithTheirHooks()
    {
        using var ctx = Context();

        var cut = ctx.Render<TopBar>(p => p.Add(x => x.Goal, "serve"));

        var bar = cut.Find("header.c-topbar");
        Assert.Contains("c-ui", bar.ClassList);
        Assert.Equal("MirbadLLM, Overview", bar.QuerySelector("a.c-brand")!.GetAttribute("aria-label"));
        Assert.Equal("/", bar.QuerySelector("a.c-brand")!.GetAttribute("href"));

        var find = bar.QuerySelector("button.c-searchbtn")!;
        Assert.True(find.HasAttribute("data-find-open"));
        Assert.Equal("button", find.GetAttribute("type"));
        Assert.Equal("Search or run a command", find.GetAttribute("aria-label"));
        Assert.Equal("Find a model, node or action", find.QuerySelector(".c-lbl")!.TextContent);
        Assert.Equal("Ctrl K", find.QuerySelector("kbd")!.TextContent);

        // js/shell.js drives the theme: the hook, the pressed state and the two icons stay.
        var theme = bar.QuerySelector("[data-testid=theme-toggle]")!;
        Assert.True(theme.HasAttribute("data-theme-toggle"));
        Assert.Equal("false", theme.GetAttribute("aria-pressed"));
        Assert.NotNull(theme.QuerySelector(".theme-icon-dark svg"));
        Assert.NotNull(theme.QuerySelector(".theme-icon-light svg"));

        // In the order of the design: brand, goals, readouts, Find, Help, theme, account.
        string html = bar.InnerHtml;
        int[] order =
        [
            html.IndexOf("c-brand", StringComparison.Ordinal), html.IndexOf("c-goals", StringComparison.Ordinal),
            html.IndexOf("c-readouts", StringComparison.Ordinal), html.IndexOf("c-searchbtn", StringComparison.Ordinal),
            html.IndexOf("help-toggle", StringComparison.Ordinal), html.IndexOf("data-theme-toggle", StringComparison.Ordinal),
            html.IndexOf("account-toggle", StringComparison.Ordinal),
        ];
        Assert.All(order, i => Assert.True(i >= 0));
        Assert.Equal(order.Order(), order);
    }

    // ---------- the second bar: every route has its place ----------

    private static readonly Assembly WebAssembly = typeof(NavMap).Assembly;

    public static TheoryData<string> AppTemplates()
    {
        var data = new TheoryData<string>();
        foreach (string template in NavMap.Templates.Where(t => NavMap.Find(Parameter().Replace(t, "x1")).Frame == NavFrame.App))
        {
            data.Add(template);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(AppTemplates))]
    public void EveryRouteTemplate_MarksItsGoalAndItsPage_AndPrintsItsTrail(string template)
    {
        string address = Parameter().Replace(template, "x1").TrimStart('/');
        var place = NavMap.Find(address);
        using var ctx = Context();

        var top = ctx.Render<TopBarLive>(p => p.Add(x => x.Goal, place.Goal is { InTopBar: true } g ? g.Key : null));
        var sub = ctx.Render<SubNav>(p => p.Add(x => x.Address, address));

        // The goal is marked in the top bar (Admin profile and the development sample belong to none of the five).
        string[] expectedGoal = place.Goal!.InTopBar ? [place.Goal.Label] : [];
        Assert.Equal(expectedGoal, top.FindAll("nav.c-goals a[aria-current=page] .c-lbl").Select(l => l.TextContent));

        // The page is marked in the second bar, which lists the goal's pages in menu order.
        var nav = sub.Find("nav.c-subnav");
        Assert.Contains("c-ui", nav.ClassList);
        Assert.Equal($"{place.Goal.Label} pages", nav.GetAttribute("aria-label"));
        Assert.Equal(place.Goal.Items.Select(i => i.Label), nav.QuerySelectorAll(":scope > a").Select(a => a.TextContent.Trim()));
        Assert.Equal(place.Goal.Items.Select(i => i.Href), nav.QuerySelectorAll(":scope > a").Select(a => a.GetAttribute("href")));
        Assert.Equal([place.Item!.Label], nav.QuerySelectorAll("a[aria-current=page]").Select(a => a.TextContent.Trim()));

        // The Overview's right end holds its controls (phase 9 common change 6); every other page's says where you are.
        if (place.Goal == NavMap.Overview)
        {
            Assert.Null(nav.QuerySelector(".c-here"));
            Assert.NotNull(nav.QuerySelector("[data-testid=subnav-controls]"));
            return;
        }

        Assert.Null(nav.QuerySelector("[data-testid=subnav-controls]"));

        // The right end says where you are; an object's page ends with the object (its id when the fleet does not know it).
        var here = nav.QuerySelector(".c-here")!;
        Assert.Equal("You are here", here.GetAttribute("aria-label"));
        var trail = NavMap.Trail(place, place.Subject is NavSubject.Model or NavSubject.Node ? "x1" : null);
        Assert.Equal(string.Join(" / ", trail), Words(here.TextContent));
        Assert.Equal(trail[^1], here.QuerySelector("b")!.TextContent);
        Assert.Single(here.QuerySelectorAll("b"));
    }

    [Fact]
    public void EveryRoutablePage_IsCoveredByTheTemplatesAbove()
    {
        // The theory reads NavMap; this ties it to the pages themselves, so a new page cannot go unmarked.
        var pages = WebAssembly.GetTypes().SelectMany(t => t.GetCustomAttributes<RouteAttribute>().Select(r => r.Template)).ToHashSet(StringComparer.Ordinal);
        Assert.Equal(pages.Order(StringComparer.Ordinal), NavMap.Templates.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("models", "Models", "Serve / Models")]
    [InlineData("models/coder/logs", "Models", "Serve / Models / example-coder-30b")]
    [InlineData("models/unknown-model/tune", "Models", "Serve / Models / unknown-model")]
    [InlineData("benchmark-history/coder", "Saved runs", "Evaluate / Saved runs / example-coder-30b")]
    [InlineData("evaluate", "Summary", "Evaluate / Summary")]
    [InlineData("jobs", "Evidence Board", "Evaluate / Evidence Board")]
    [InlineData("jobs?job=standalone", "Evidence Board", "Evaluate / Evidence Board / Standalone records")]
    [InlineData("backup", "Backups", "Operate / Backups")]
    [InlineData("backup?tab=restore", "Restore", "Operate / Restore")]
    [InlineData("keys", "API keys", "Access / API keys")]
    [InlineData("profile", "Admin profile", "Account / Admin profile")]
    public void TheSecondBar_SaysWhereYouAre_WithTheServedNameOfTheModel(string address, string current, string trail)
    {
        using var ctx = Context([Model("coder", "example-coder-30b")]);

        var cut = ctx.Render<SubNav>(p => p.Add(x => x.Address, address));

        Assert.Equal(current, cut.Find("nav.c-subnav a[aria-current=page]").TextContent.Trim());
        var here = cut.Find(".c-here");
        Assert.Equal(trail, Words(here.TextContent));
        Assert.Equal(trail, here.GetAttribute("title")); // the whole trail, for when the bar is too narrow to print it
        Assert.Equal(trail.Split(" / ")[^1], here.QuerySelector("b")!.TextContent);
    }

    [Fact]
    public void TheSecondBar_FollowsTheAddress_WhenThePageChanges()
    {
        using var ctx = Context([Model("coder", "example-coder-30b")]);
        var cut = ctx.Render<SubNav>(p => p.Add(x => x.Address, "models"));
        Assert.Equal("Serve pages", cut.Find("nav").GetAttribute("aria-label"));

        cut.Render(p => p.Add(x => x.Address, "nodes"));

        Assert.Equal("Operate pages", cut.Find("nav").GetAttribute("aria-label"));
        Assert.Equal("Nodes", cut.Find("a[aria-current=page]").TextContent.Trim());
    }

    // ---------- counts ----------

    [Fact]
    public void ACount_HasItsToneAndItsMeaning_AndZeroIsNoCount()
    {
        Assert.Null(NavCount.Of(0, Tone.Failed, "model failed", "models failed"));
        Assert.Null(NavCount.Of(null, Tone.Failed, "model failed", "models failed"));
        Assert.Equal(new NavCount(1, Tone.Failed, "1 model failed"), NavCount.Of(1, Tone.Failed, "model failed", "models failed"));
        Assert.Equal("2 models failed", NavCount.Of(2, Tone.Failed, "model failed", "models failed")!.Meaning);
        Assert.Equal("c-count c-bad", new NavCount(1, Tone.Failed, "x").Class);
        Assert.Equal("c-count c-warn", new NavCount(1, Tone.Busy, "x").Class);
        Assert.Equal("c-count", new NavCount(1, Tone.Idle, "x").Class);
        Assert.Equal("Serve, 1 model failed", ShellStatus.LinkName("Serve", new NavCount(1, Tone.Failed, "1 model failed")));
        Assert.Equal("Access", ShellStatus.LinkName("Access", null));
    }

    [Fact]
    public void RunningJobsAndActiveKeys_AreCountedOnTheirGoalAndPage()
    {
        var status = new ShellStatus { RunningJobs = 1, ActiveKeys = 4 };

        Assert.Equal(new NavCount(1, Tone.Busy, "1 job running"), status.CountOf(NavMap.Evaluate));
        Assert.Equal(status.CountOf(NavMap.Evaluate), status.CountOf(NavMap.Evaluate, NavMap.Evaluate.Items.Single(i => i.Key == "evidence")));
        Assert.Null(status.CountOf(NavMap.Evaluate, NavMap.Evaluate.Items.Single(i => i.Key == "run")));
        Assert.Equal("2 jobs running", (status with { RunningJobs = 2 }).CountOf(NavMap.Evaluate)!.Meaning);

        // Owner's decision, 12 Dec 2026: a job that needs recovery counts on Evaluate, so the goals add up to Activity.
        var job = new AttentionItem(AttentionKind.Job, "j1", "Benchmark job", "needs recovery", "jobs?job=j1");
        var waiting = new ShellStatus { RunningJobs = 0, Fleet = FleetStatus.Empty with { Attention = [job] } };
        Assert.Equal(new NavCount(1, Tone.Busy, "1 job needs recovery"), waiting.CountOf(NavMap.Evaluate));
        Assert.Equal("2 jobs need recovery", (waiting with { Fleet = FleetStatus.Empty with { Attention = [job, job with { Id = "j2" }] } }).CountOf(NavMap.Evaluate)!.Meaning);
        Assert.Equal(new NavCount(3, Tone.Busy, "2 jobs running, 1 needs recovery"), (waiting with { RunningJobs = 2 }).CountOf(NavMap.Evaluate));
        Assert.Equal(waiting.CountOf(NavMap.Evaluate), waiting.CountOf(NavMap.Evaluate, NavMap.Evaluate.Items.Single(i => i.Key == "evidence")));

        // The Access goal has no count; its API keys page has a plain one.
        Assert.Null(status.CountOf(NavMap.Access));
        Assert.Equal(new NavCount(4, Tone.Idle, "4 active API keys"), status.CountOf(NavMap.Access, NavMap.Access.Items.Single(i => i.Key == "keys")));
        Assert.Equal("1 active API key", (status with { ActiveKeys = 1 }).CountOf(NavMap.Access, NavMap.Access.Items.Single(i => i.Key == "keys"))!.Meaning);

        // Nothing running, nothing read, no model states: no count.
        var empty = ShellStatus.Empty;
        Assert.All(NavMap.Goals, goal => Assert.Null(empty.CountOf(goal)));
        Assert.All(NavMap.Goals.SelectMany(goal => goal.Items.Select(item => (goal, item))), x => Assert.Null(empty.CountOf(x.goal, x.item)));
    }

    [Fact]
    public async Task AFailedModel_IsCountedOnServeAndOnModels_InRed_AndNamedInTheLinksLabel()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("vision", ModelState.Failed));
        runtime.SetStatus(new("coder", ModelState.Ready));
        runtime.SetStatus(new("planner", ModelState.Starting));
        await using var ctx = Context([Model("vision", "example-vision-12b"), Model("coder", "example-coder-30b"), Model("planner", "example-planner-3b")], runtime);
        ctx.Services.AddScoped<LiveDataService>();

        var top = ctx.Render<TopBarLive>(p => p.Add(x => x.Goal, "serve"));
        var sub = ctx.Render<SubNav>(p => p.Add(x => x.Address, "models"));

        var serve = top.Find("[data-testid=goal-serve]");
        var count = serve.QuerySelector(".c-count")!;
        Assert.Equal("1", count.TextContent);
        Assert.Equal("c-count c-bad", count.ClassName);
        Assert.Equal("1 model failed", count.GetAttribute("title"));
        Assert.Equal("Serve, 1 model failed", serve.GetAttribute("aria-label"));
        // The other goals count nothing, and a count of zero is not drawn.
        Assert.Single(top.FindAll("nav.c-goals .c-count"));
        Assert.Equal("Operate", top.Find("[data-testid=goal-operate]").GetAttribute("aria-label"));

        var models = sub.Find("[data-testid=subnav-models]");
        Assert.Equal("1", models.QuerySelector(".c-count.c-bad")!.TextContent);
        Assert.Equal("Models, 1 model failed", models.GetAttribute("aria-label"));
        Assert.Single(sub.FindAll("nav .c-count"));

        // The model is started again: the counts go with the next reading, without a reload.
        runtime.SetStatus(new("vision", ModelState.Ready));
        await ctx.Services.GetRequiredService<LiveDataService>().RefreshAsync(Xunit.TestContext.Current.CancellationToken);

        top.WaitForAssertion(() => Assert.Empty(top.FindAll("nav.c-goals .c-count")));
        sub.WaitForAssertion(() => Assert.Empty(sub.FindAll("nav .c-count")));
        Assert.Equal("Serve", top.Find("[data-testid=goal-serve]").GetAttribute("aria-label"));
        Assert.Equal("2 / 3", top.Find("[data-testid=status-ready] b").TextContent); // planner is still Starting
    }

    [Fact]
    public async Task TheParts_ShareOneRefreshAndOneReading()
    {
        await using var ctx = Context();
        ctx.Services.AddScoped<LiveDataService>();

        var top = ctx.Render<TopBarLive>();
        var sub = ctx.Render<SubNav>(p => p.Add(x => x.Address, "models"));

        var live = ctx.Services.GetRequiredService<LiveDataService>();
        Assert.Equal(1, live.TimerStarts);
        Assert.Equal(1, live.Fetches);
        Assert.Equal(2, live.SubscriberCount);
        var snapshot = await live.GetAsync(LiveNeeds.Models | LiveNeeds.Statuses, Xunit.TestContext.Current.CancellationToken);
        Assert.Same(await ShellStatus.ReadAsync(ctx.Services, snapshot), await ShellStatus.ReadAsync(ctx.Services, snapshot));

        await top.Instance.DisposeAsync();
        await sub.Instance.DisposeAsync();
        Assert.Equal(0, live.SubscriberCount);
    }

    [Fact]
    public void WithoutSources_TheReadoutsPrintADash_AndNothingIsCounted()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<TopBarLive>();

        Assert.Equal(UiFormat.Missing, cut.Find("[data-testid=status-ready] b").TextContent);
        Assert.Equal(UiFormat.Missing, cut.Find("[data-testid=status-nodes] b").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=status-generation]"));
        Assert.Empty(cut.FindAll(".c-count"));
        // No key store and no window: nothing is claimed about /v1 or a pause. With no admin password configured the
        // console asks for no sign-in, which is the one chip.
        Assert.Equal(["auth-disabled-banner"], cut.FindAll(".c-chips a").Select(a => a.GetAttribute("data-testid")));
    }

    // ---------- readouts ----------

    [Fact]
    public void TheReadouts_AreLinksToModelsAndNodes()
    {
        var runtime = new FakeModelRuntime();
        runtime.SetStatus(new("a", ModelState.Ready));
        runtime.SetStatus(new("b", ModelState.Stopped));
        using var ctx = Context([Model("a", "a"), Model("b", "b")], runtime);

        var cut = ctx.Render<TopBarLive>();

        var group = cut.Find(".c-readouts");
        Assert.Equal("Fleet status", group.GetAttribute("aria-label"));
        var ready = cut.Find("a[data-testid=status-ready]");
        Assert.Equal("models", ready.GetAttribute("href"));
        Assert.Equal(("Ready", "1 / 2"), (ready.QuerySelector("span")!.TextContent, ready.QuerySelector("b")!.TextContent));
        Assert.Equal("1 of 2 models Ready", ready.GetAttribute("title"));
        Assert.Equal("nodes", cut.Find("a[data-testid=status-nodes]").GetAttribute("href"));
    }

    // ---------- chips ----------

    [Fact]
    public void AdminLoginOff_IsALinkToAdminProfile_AndThereIsNoChipWithAPassword()
    {
        using var off = Context(auth: new AuthOptions { AdminPassword = null });
        var chip = off.Render<TopBarLive>().Find("[data-testid=auth-disabled-banner]");
        Assert.Equal("a", chip.LocalName);
        Assert.Equal("profile", chip.GetAttribute("href"));
        Assert.Equal("Admin login is off", chip.TextContent.Trim());
        Assert.Equal("Admin login is off", chip.GetAttribute("aria-label"));
        Assert.Contains("c-badge--failed", chip.ClassList);
        Assert.NotNull(chip.QuerySelector("svg"));
        Assert.Contains("Admin profile", chip.GetAttribute("title"), StringComparison.Ordinal);

        using var on = Context();
        Assert.Empty(on.Render<TopBarLive>().FindAll("[data-testid=auth-disabled-banner]"));
        Assert.Empty(on.Render<TopBarLive>().FindAll(".c-chips"));
    }

    [Fact]
    public async Task V1Open_IsALinkToApiKeys_AndGoesWhenTheFirstKeyIsCreated_WithoutAReload()
    {
        string dir = Path.Combine(Path.GetTempPath(), "mirbadllm-shell-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            using var keys = new JsonApiKeyStore(Options.Create(new MirbadLLMOptions { DataPath = dir }), TimeProvider.System, NullLogger<JsonApiKeyStore>.Instance);
            await using var ctx = Context();
            ctx.Services.AddSingleton<IApiKeyStore>(keys);
            ctx.Services.AddScoped<LiveDataService>();

            var top = ctx.Render<TopBarLive>();
            var sub = ctx.Render<SubNav>(p => p.Add(x => x.Address, "access/keys"));

            var chip = top.Find("[data-testid=v1-open-banner]");
            Assert.Equal("a", chip.LocalName);
            Assert.Equal("access/keys", chip.GetAttribute("href"));
            Assert.Equal("/v1 open: no API key", chip.TextContent.Trim());
            Assert.Contains("c-badge--busy", chip.ClassList);
            Assert.Empty(sub.FindAll("[data-testid=subnav-count-keys]")); // no key yet: zero is not drawn

            // A Metrics key does not close /v1; the first Inference key does (review SH-10, D-15: the old chip was
            // computed once when the page was rendered).
            var ct = Xunit.TestContext.Current.CancellationToken;
            var live = ctx.Services.GetRequiredService<LiveDataService>();
            await keys.CreateAsync("grafana", ApiKeyScope.Metrics, ct);
            await live.RefreshAsync(ct);
            top.WaitForAssertion(() => Assert.Single(top.FindAll("[data-testid=v1-open-banner]")));
            sub.WaitForAssertion(() => Assert.Equal("1", sub.Find("[data-testid=subnav-count-keys]").TextContent));

            var laptop = await keys.CreateAsync("laptop", ApiKeyScope.Inference, ct);
            await live.RefreshAsync(ct);
            top.WaitForAssertion(() => Assert.Empty(top.FindAll("[data-testid=v1-open-banner]")));
            sub.WaitForAssertion(() => Assert.Equal("2", sub.Find("[data-testid=subnav-count-keys]").TextContent));
            var count = sub.Find("[data-testid=subnav-count-keys]");
            Assert.Equal("c-count", count.ClassName);
            Assert.Equal("2 active API keys", count.GetAttribute("title"));
            Assert.Equal("API keys, 2 active API keys", sub.Find("[data-testid=subnav-keys]").GetAttribute("aria-label"));

            // Revoking the only inference key does not open /v1 again (the gate is one-way), and the count follows.
            await keys.RevokeAsync(laptop.Record.Id, ct);
            await live.RefreshAsync(ct);
            sub.WaitForAssertion(() => Assert.Equal("1", sub.Find("[data-testid=subnav-count-keys]").TextContent));
            Assert.Empty(top.FindAll("[data-testid=v1-open-banner]"));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void V1IsNotCalledOpen_WhenAKeyIsRequiredOrConfigured()
    {
        string dir = Path.Combine(Path.GetTempPath(), "mirbadllm-shell-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            using var keys = new JsonApiKeyStore(Options.Create(new MirbadLLMOptions { DataPath = dir }), TimeProvider.System, NullLogger<JsonApiKeyStore>.Instance);

            using var required = Context(auth: new AuthOptions { AdminPassword = "a-long-enough-password", RequireApiKey = true });
            required.Services.AddSingleton<IApiKeyStore>(keys);
            Assert.Empty(required.Render<TopBarLive>().FindAll("[data-testid=v1-open-banner]"));

            using var legacy = new BunitContext();
            legacy.Services.AddSingleton(Options.Create(new AuthOptions { AdminPassword = "a-long-enough-password" }));
            legacy.Services.AddSingleton(Options.Create(new MirbadLLMOptions { ApiKey = "configured-key" }));
            legacy.Services.AddSingleton<IApiKeyStore>(keys);
            Assert.Empty(legacy.Render<TopBarLive>().FindAll("[data-testid=v1-open-banner]"));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void ThePausedChip_NamesWhatIsPausedAndTheTimeLeft_AndLeadsToTheJobOrToRestore()
    {
        var job = Guid.Parse("7c9e6679-7425-40de-944b-e07fc1f90ae7");
        var global = new MaintenanceState("job-1", MaintenanceJobKinds.Benchmark, "qwen", Now.AddMinutes(-2), Now.AddMinutes(18));
        var tuning = new MaintenanceState("job-2", MaintenanceJobKinds.Tuning, "qwen", Now.AddMinutes(-2), Now.AddMinutes(75));
        var restore = new MaintenanceState("recovery", MaintenanceJobKinds.Restore, "", Now, Now.AddSeconds(20));
        var nodeA = new MaintenanceState("job-3", MaintenanceJobKinds.Benchmark, "coder", Now.AddMinutes(-9), Now.AddMinutes(18), "node-a");
        var nodeB = new MaintenanceState("job-4", MaintenanceJobKinds.Tuning, "embed", Now.AddMinutes(-1), Now.AddMinutes(40), "node-b");
        var recovery = new MaintenanceState($"{ModelJobService.ScenarioRecoveryWindowPrefix}{job:N}", MaintenanceJobKinds.Benchmark, "serving restoration",
            Now, Now.AddMinutes(4), "node-a", ["coder"]);

        Assert.Null(ShellStatus.Paused([], Now));

        // A window with no node pauses every model: "API paused", with the time left, and the job's page.
        var chip = ShellStatus.Paused([global], Now)!;
        Assert.Equal(("API paused · 18 min", "models/qwen/benchmark", Tone.Busy, "pause"), (chip.Text, chip.Href, chip.Tone, chip.Icon));
        Assert.Equal(("API paused · 1 h 15 min", "models/qwen/tune"), (ShellStatus.Paused([tuning], Now)!.Text, ShellStatus.Paused([tuning], Now)!.Href));

        // A restore has no model: it opens Restore (the old chip built "models//benchmark": review SH-11, D-14).
        chip = ShellStatus.Paused([restore], Now)!;
        Assert.Equal(("API paused", "restore"), (chip.Text, chip.Href)); // no time: its end is a rolling estimate

        // One node: the node is named; its models are paused, the others serve.
        chip = ShellStatus.Paused([nodeA], Now)!;
        Assert.Equal(("node-a paused · 18 min", "models/coder/benchmark"), (chip.Text, chip.Href));
        chip = ShellStatus.Paused([recovery], Now)!;
        Assert.Equal(("node-a paused", $"jobs?job={job:N}"), (chip.Text, chip.Href)); // no time: it ends when the models are back

        // Two nodes: the count, the oldest window's page, and every window in the title.
        chip = ShellStatus.Paused([nodeA, nodeB], Now)!;
        Assert.Equal(("2 nodes paused", "models/coder/benchmark"), (chip.Text, chip.Href));
        Assert.Contains("coder on node node-a", chip.Title, StringComparison.Ordinal);
        Assert.Contains("embed on node node-b", chip.Title, StringComparison.Ordinal);

        // A window that pauses everything outranks a node's.
        chip = ShellStatus.Paused([nodeA, global], Now)!;
        Assert.Equal(("API paused · 18 min", "models/qwen/benchmark"), (chip.Text, chip.Href));
    }

    [Fact]
    public void TheChips_AreDrawnInOneOrder_LoginThenV1ThenPaused()
    {
        var status = new ShellStatus
        {
            LoginOff = true,
            V1Open = true,
            Windows = [new MaintenanceState("job-1", MaintenanceJobKinds.Benchmark, "qwen", Now, Now.AddMinutes(18))],
        };

        var chips = status.Chips(Now);

        Assert.Equal(["login", "v1", "paused"], chips.Select(c => c.Key));
        Assert.Equal(["Admin login is off", "/v1 open: no API key", "API paused · 18 min"], chips.Select(c => c.Text));
        Assert.Equal(["profile", "access/keys", "models/qwen/benchmark"], chips.Select(c => c.Href));
        Assert.Empty(ShellStatus.Empty.Chips(Now));
    }

    // ---------- Help and account menus ----------

    [Fact]
    public void TheHelpMenu_IsTheOneEntryPointOfTheTourTheShortcutsAndWhatsNew()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<HelpMenu>();

        var button = cut.Find("[data-testid=help-toggle]");
        Assert.Equal("Help", button.GetAttribute("aria-label"));
        Assert.Equal("help", button.GetAttribute("data-tour"));
        Assert.Equal("menu", button.GetAttribute("aria-haspopup"));
        Assert.Equal("false", button.GetAttribute("aria-expanded"));
        Assert.Equal("help-menu", button.GetAttribute("popovertarget"));
        Assert.True(button.HasAttribute("data-row-menu-trigger")); // js/shell.js: arrows move, Esc closes and returns focus

        var menu = cut.Find("#help-menu");
        Assert.Equal("menu", menu.GetAttribute("role"));
        Assert.True(menu.HasAttribute("popover"));
        Assert.True(menu.HasAttribute("data-row-menu"));
        var items = menu.QuerySelectorAll("[role=menuitem]");
        Assert.Equal(5, items.Length);
        Assert.Equal(5, menu.Children.Length); // nothing else: the mock-up's "Show design notes" is a review aid
        Assert.All(items, i => Assert.Equal("-1", i.GetAttribute("tabindex")));

        var tour = items[0];
        Assert.Equal(("button", "button", "Take the tour"), (tour.LocalName, tour.GetAttribute("type"), tour.TextContent.Trim()));
        Assert.True(tour.HasAttribute("data-tour-start"));

        var shortcuts = items[1];
        Assert.True(shortcuts.HasAttribute("data-shortcuts-open"));
        Assert.StartsWith("Keyboard shortcuts", shortcuts.TextContent.Trim(), StringComparison.Ordinal);
        Assert.Equal("?", shortcuts.QuerySelector("kbd")!.TextContent);

        var whatsNew = items[2];
        Assert.Equal("button", whatsNew.LocalName);
        Assert.True(whatsNew.HasAttribute("data-whatsnew-open"));
        Assert.Matches(@"^What's new in v\d+\.\d+\.\d+", Words(whatsNew.TextContent));
        string version = ProductVersion.Controller;
        Assert.Equal(version.Split('+')[0], whatsNew.QuerySelector("[data-testid=controller-version]")!.TextContent);

        var releases = items[3];
        Assert.Equal(("a", "releases", "Releases"), (releases.LocalName, releases.GetAttribute("href"), releases.TextContent.Trim()));
        Assert.Equal("controller-version-link", releases.GetAttribute("data-testid"));

        var docs = items[4];
        Assert.Equal("https://mirbadllm.vektragrid.com/docs/", docs.GetAttribute("href"));
        Assert.Equal("_blank", docs.GetAttribute("target"));
        Assert.Equal("noopener noreferrer", docs.GetAttribute("rel"));
        Assert.Equal("Docs and website (opens a new tab)", docs.TextContent.Trim());
    }

    [Fact]
    public void TheAccountMenu_IsNamed_AndHoldsAdminProfileAndSignOut()
    {
        using var ctx = new BunitContext();
        ctx.Services.AddSingleton(Options.Create(new AuthOptions { AdminPassword = "a-long-enough-password" }));

        var cut = ctx.Render<AccountMenu>();

        var button = cut.Find("[data-testid=account-toggle]");
        Assert.Equal("Account: admin", button.GetAttribute("aria-label"));
        Assert.Equal("admin", button.QuerySelector(".c-lbl")!.TextContent);
        Assert.Contains("c-acctbtn", button.ClassList);
        Assert.Equal("account-menu", button.GetAttribute("popovertarget"));
        Assert.True(button.HasAttribute("data-row-menu-trigger"));

        var menu = cut.Find("#account-menu");
        Assert.True(menu.HasAttribute("data-row-menu"));
        var profile = menu.QuerySelector("a[role=menuitem]")!;
        Assert.Equal(("profile", "Admin profile and password"), (profile.GetAttribute("href"), profile.TextContent.Trim()));

        // Sign out is today's POST to /logout.
        var form = menu.QuerySelector("form")!;
        Assert.Equal(("post", "logout"), (form.GetAttribute("method"), form.GetAttribute("action")));
        var signOut = form.QuerySelector("button[data-testid=logout]")!;
        Assert.Equal(("submit", "menuitem", "Sign out"), (signOut.GetAttribute("type"), signOut.GetAttribute("role"), signOut.TextContent.Trim()));
        Assert.Empty(menu.QuerySelectorAll("[data-testid=account-no-session]"));
    }

    [Fact]
    public void WithAdminLoginOff_TheAccountMenuHasNoSignOut_AndSaysWhy()
    {
        using var ctx = new BunitContext();
        ctx.Services.AddSingleton(Options.Create(new AuthOptions { AdminPassword = "" }));

        var cut = ctx.Render<AccountMenu>();

        Assert.Equal("Account: admin", cut.Find("[data-testid=account-toggle]").GetAttribute("aria-label"));
        Assert.Empty(cut.FindAll("form"));
        Assert.Empty(cut.FindAll("[data-testid=logout]"));
        Assert.Equal("No sign-out: admin login is off", cut.Find("[data-testid=account-no-session]").TextContent.Trim());
        Assert.Equal("profile", cut.Find("a[role=menuitem]").GetAttribute("href")); // Admin profile says what to set
    }

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex Parameter();
}
