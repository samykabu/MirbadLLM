using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Agents;
using MirbadLLM.Orchestration.Multinode;
using MirbadLLM.UnitTests.Multinode;
using MirbadLLM.UnitTests.Multinode.Fakes;
using MirbadLLM.UnitTests.Multinode.P1Exit;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.ModelEditor;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

namespace MirbadLLM.UnitTests.Web;

/// <summary>
/// Install from recipe (redesign changes.md 2.32 to 2.37, review MO-07): the page over a real master
/// (<see cref="MoveCluster"/>: the registry, <see cref="MoveService"/> and two FakeAgents), so every check, install,
/// cancel and refusal goes through the code the product runs. The states the demo cannot reach (Installing, Installed,
/// Failed, Exists, Not read, a node that fits) are held here.
/// </summary>
public sealed class InstallModelTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(30);
    private static readonly InstallRecipe Recipe = InstallRecipe.Catalog[0];

    private static CancellationToken Ct => Xunit.TestContext.Current.CancellationToken;

    /// <summary>
    /// Waits until the page has read its nodes and the checks it starts by itself have ended. It reads the markup as text:
    /// the fakes answer within milliseconds, and a <c>Find</c> from the test thread while the page still renders can leave
    /// bUnit with the parsed nodes of the render before the last one, which no later render would then correct.
    /// </summary>
    private static Task SettledAsync(IRenderedComponent<InstallModel> cut) => ExitEnv.UntilAsync(
        () => cut.Markup.Contains("<option value=\"dgx\"", StringComparison.Ordinal) && !cut.Markup.Contains("aria-busy=\"true\"", StringComparison.Ordinal),
        "the page to load its nodes and end its first checks");

    // ---- card 1: what and where ----

    [Fact]
    public async Task ThePage_SaysWhatTheRecipeInstalls_BeforeANodeIsChosen()
    {
        await using var fleet = await Fleet.StartAsync(extra:
        [
            MoveCluster.ExtraNode("waiting", n => n with { Approved = false }),
            MoveCluster.ExtraNode("gone", n => n with { Revoked = true }),
        ]);
        using var ctx = fleet.Context();
        var cut = ctx.Render<InstallModel>(p => p.Add(x => x.PollInterval, TimeSpan.FromMilliseconds(50)));

        await SettledAsync(cut);
        Assert.Equal("Install from recipe", cut.Find("[data-testid=page-title]").TextContent);
        Assert.Contains($"{InstallRecipe.Catalog.Count} bundled recipes", cut.Find("[data-testid=page-stamp]").TextContent, StringComparison.Ordinal);

        string contents = cut.Find("[data-testid=install-contents]").TextContent;
        Assert.Contains(Recipe.Model.Id, contents, StringComparison.Ordinal);
        Assert.Contains("served as " + Recipe.Model.ServedName, contents, StringComparison.Ordinal);
        Assert.Contains("TensorFold", contents, StringComparison.Ordinal);
        Assert.Contains("image tensorfold:source", contents, StringComparison.Ordinal);
        Assert.Contains("Linux arm64 · unified memory · CUDA compute capability 12.1", contents, StringComparison.Ordinal);
        Assert.Contains("103.0 GiB", contents, StringComparison.Ordinal);
        Assert.Contains("dflash2 with the draft model Qwen4-35B-A3B-Dflash2", contents, StringComparison.Ordinal);
        Assert.Contains("none in this recipe", contents, StringComparison.Ordinal);
        string checkpoint = cut.Find("[data-testid=install-source-Qwen4-35B-A3B-FP8]").TextContent;
        Assert.Contains("Qwen/Qwen4-35B-A3B-FP8", checkpoint, StringComparison.Ordinal);
        Assert.Contains("56.07 GiB", checkpoint, StringComparison.Ordinal);
        Assert.Contains("pinned at 4d35041", checkpoint, StringComparison.Ordinal);

        // The source stays an outside link and says so.
        var source = cut.Find("[data-testid=install-source]");
        Assert.Equal(Recipe.Source, source.GetAttribute("href"));
        Assert.Contains("external", source.GetAttribute("rel")!, StringComparison.Ordinal);
        Assert.Contains("(external page)", source.ParentElement!.TextContent, StringComparison.Ordinal);

        // Today's options: approved nodes that are not revoked, "name (id)". The pending node is named with the reason.
        Assert.Equal(["Choose a node", "dgx (dgx)", "pc-office (pc-office)"], [.. cut.FindAll("[data-testid=install-target] option").Select(o => o.TextContent)]);
        string hint = cut.Find("[data-testid=install-target-hint]").TextContent;
        Assert.Contains("waiting waits for approval, so it is not listed", hint, StringComparison.Ordinal);
        Assert.DoesNotContain("gone", hint, StringComparison.Ordinal);

        // Nothing is chosen: the two buttons are off and say why, and the plan is a numbered list.
        Assert.Equal("choose a target node first", cut.Find("[data-testid=install-refresh-why]").TextContent);
        Assert.Equal("Choose a target node first", cut.Find("[data-testid=install-go-why]").TextContent);
        Assert.True(cut.Find("[data-testid=install-go]").HasAttribute("disabled"));
        Assert.Equal("Not started", cut.Find("[data-testid=install-state]").TextContent.Trim());
        Assert.Equal(4, cut.FindAll("[data-testid=install-steps] li").Count);
        Assert.Contains("56.80 GiB", cut.Find("[data-testid=install-step-download]").TextContent, StringComparison.Ordinal);
        Assert.Single(cut.FindAll(".c-btn--primary"));

        // The page asked each approved node; the one that fits is offered.
        Assert.Contains("1 of 2 approved nodes can take this recipe now", cut.Find("[data-testid=install-requirements-foot]").TextContent, StringComparison.Ordinal);
        Assert.Equal("Use dgx", cut.Find("[data-testid=install-use-dgx]").TextContent.Trim());
        Assert.Equal("Not checked", cut.Find("[data-testid=install-verdict]").TextContent.Trim());
    }

    // ---- card 2: the check ----

    [Fact]
    public async Task ATargetThatFits_ShowsTheProductsRowsAndWords_AndBusyMemoryIsANoteThatDoesNotBlock()
    {
        await using var fleet = await Fleet.StartAsync(dgx: o => Fleet.Fits(o) with { AvailableMemoryGiB = 40 });
        using var ctx = fleet.Context();
        var cut = ctx.Render<InstallModel>();

        await SettledAsync(cut);

        // While the node is read the card says what is read and for how long at most. The fake answers at once, so the
        // state is caught as it is rendered.
        bool checking = false;
        cut.OnAfterRender += (_, _) => checking |= cut.Markup.Contains("data-testid=\"install-checking\"", StringComparison.Ordinal) &&
            cut.Markup.Contains("reading its platform, images, model folders and downloads (up to 10 s)", StringComparison.Ordinal);
        cut.ChangeAt("[data-testid=install-target]", "dgx");
        cut.WaitForAssertion(() => Assert.Equal("Can install", cut.Find("[data-testid=install-verdict]").TextContent.Trim()), Wait);
        Assert.True(checking);

        var expected = await fleet.Master.Moves.PreviewInstallAsync(Recipe, "dgx", Ct);
        var rows = cut.FindAll("[data-testid=recipe-target-report] tbody tr");
        Assert.Equal([.. expected.Requirements.Select(r => r.Item)], [.. rows.Select(r => r.Children[0].TextContent)]);
        Assert.Equal([.. expected.Requirements.Select(r => r.State)], [.. rows.Select(r => r.Children[1].TextContent.Trim())]);
        Assert.All(rows, row => Assert.NotNull(row.Children[1].QuerySelector(".c-st svg"))); // a word with an icon, never colour alone
        Assert.Equal("State on dgx", cut.Find("[data-testid=recipe-target-report] th:nth-child(2)").TextContent);

        // A checkpoint row prints the size and a revision a column can hold.
        Assert.Contains("Qwen/Qwen4-35B-A3B-FP8 @ 4d35041 · 56.07 GiB", cut.Find("[data-testid='requirement-Qwen4-35B-A3B-FP8']").TextContent, StringComparison.Ordinal);

        var memory = cut.Find("[data-testid='requirement-Serving memory']");
        Assert.Equal("false", memory.GetAttribute("data-blocks"));
        Assert.Contains("Busy", memory.TextContent, StringComparison.Ordinal);
        Assert.Contains("it does not block the install", memory.TextContent, StringComparison.Ordinal);
        Assert.Contains($"{expected.Requirements.Count} checked · 0 block · 1 note: Serving memory busy", cut.Find("[data-testid=install-requirements-foot]").TextContent, StringComparison.Ordinal);

        // Install is on, and the card says the model will not start yet.
        Assert.False(cut.Find("[data-testid=install-go]").HasAttribute("disabled"));
        Assert.Empty(cut.FindAll("[data-testid=install-go-why]"));
        Assert.Contains("it will not start yet", cut.Find("[data-testid=install-fit]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=install-refresh-why]"));
    }

    [Fact]
    public async Task ATargetThatDoesNotFit_CountsTheBlockingRows_AndOffersTheNodeThatDoes()
    {
        await using var fleet = await Fleet.StartAsync();
        using var ctx = fleet.Context();
        var cut = ctx.Render<InstallModel>();

        await SettledAsync(cut);
        cut.ChangeAt("[data-testid=install-target]", "pc-office");
        cut.WaitForAssertion(() => Assert.Equal("Blocked", cut.Find("[data-testid=install-verdict]").TextContent.Trim()), Wait);

        var expected = await fleet.Master.Moves.PreviewInstallAsync(Recipe, "pc-office", Ct);
        int blocking = expected.Requirements.Count(r => r.Blocks);
        Assert.True(blocking > 0);
        Assert.Equal(blocking, cut.FindAll("[data-testid=recipe-target-report] tr.c-bad").Count);
        Assert.Equal("Incompatible", cut.Find("[data-testid='requirement-Platform'] .c-st--failed").TextContent.Trim());
        cut.WaitForAssertion(() => Assert.Contains($"{blocking} of {expected.Requirements.Count} block. pc-office cannot take this recipe; dgx can.",
            cut.Find("[data-testid=install-requirements-foot]").TextContent, StringComparison.Ordinal), Wait);
        Assert.Equal("Blocked by the requirements", cut.Find("[data-testid=install-go-why]").TextContent);

        cut.ClickAt("[data-testid=install-use-other]");
        cut.WaitForAssertion(() => Assert.Equal("Can install", cut.Find("[data-testid=install-verdict]").TextContent.Trim()), Wait);
        Assert.Equal("dgx", cut.Find("[data-testid=install-target]").GetAttribute("value"));
    }

    /// <summary>
    /// Changing the recipe re-runs the check (phase 2 coverage row 58): the target and its result belonged to the recipe
    /// before, so they are cleared, and every approved node is asked again. The catalog holds one recipe, so the test picks
    /// it again; the page treats every pick in the recipe select as a new recipe.
    /// </summary>
    [Fact]
    public async Task ChangingTheRecipe_ClearsTheTargetAndItsResult_AndAsksEveryNodeAgain()
    {
        await using var fleet = await Fleet.StartAsync();
        using var ctx = fleet.Context();
        var cut = ctx.Render<InstallModel>();

        await SettledAsync(cut);
        Assert.Contains("1 of 2 approved nodes can take this recipe now", cut.Find("[data-testid=install-requirements-foot]").TextContent, StringComparison.Ordinal);
        cut.ChangeAt("[data-testid=install-target]", "dgx");
        cut.WaitForAssertion(() => Assert.Equal("Can install", cut.Find("[data-testid=install-verdict]").TextContent.Trim()), Wait);

        // dgx goes offline; only a new check of every node can know it.
        fleet.Cluster.Dgx.SetPartitioned(true);
        await fleet.Master.WaitForNodeAsync("dgx", n => !n.IsServing, "dgx offline");
        cut.ChangeAt("[data-testid=install-recipe]", Recipe.Id);

        cut.WaitForAssertion(() =>
        {
            Assert.Equal("", cut.Find("[data-testid=install-target]").GetAttribute("value") ?? "");
            Assert.Empty(cut.FindAll("[data-testid=recipe-target-report]")); // dgx's result went with the target
            Assert.Equal("Blocked", cut.Find("[data-testid=install-verdict]").TextContent.Trim()); // the new sweep's word, as when no node fits
            Assert.Equal("Choose a target node first", cut.Find("[data-testid=install-go-why]").TextContent);
            Assert.Contains("No node can take this recipe now.", cut.Find("[data-testid=install-requirements-foot]").TextContent, StringComparison.Ordinal);
        }, Wait);
        fleet.Cluster.Dgx.SetPartitioned(false);
    }

    [Fact]
    public async Task WhenNoNodeFits_EachNodeIsListedWithItsReason()
    {
        await using var fleet = await Fleet.StartAsync(dgx: o => o, extra:
        [
            MoveCluster.ExtraNode("resting", n => n with { Draining = true }),
            MoveCluster.ExtraNode("waiting", n => n with { Approved = false }),
        ]);
        using var ctx = fleet.Context();
        var cut = ctx.Render<InstallModel>();

        await SettledAsync(cut);
        Assert.NotEmpty(cut.FindAll("[data-testid=install-no-fit]"));
        Assert.Equal("Blocked", cut.Find("[data-testid=install-verdict]").TextContent.Trim());
        Assert.Contains("No node can take this recipe now.", cut.Find("[data-testid=install-requirements-foot]").TextContent, StringComparison.Ordinal);

        // A node the product compared: its first blocking row in the product's words, the others by name.
        var expected = await fleet.Master.Moves.PreviewInstallAsync(Recipe, "dgx", Ct);
        var first = expected.Requirements.First(r => r.Blocks);
        string dgx = cut.Find("[data-testid=install-node-dgx]").TextContent;
        Assert.Contains("No", dgx, StringComparison.Ordinal);
        Assert.Contains($"{first.Item} {first.State.ToLowerInvariant()}: {first.Detail}", dgx, StringComparison.Ordinal);
        Assert.Equal("nodes/dgx", cut.Find("[data-testid=install-node-dgx] a").GetAttribute("href"));

        // A node the product would not ask, and one that is not approved.
        Assert.Contains("resting is draining: a draining node takes no new model", cut.Find("[data-testid=install-node-resting]").TextContent, StringComparison.Ordinal);
        string waiting = cut.Find("[data-testid=install-node-waiting]").TextContent;
        Assert.Contains("Pending approval", waiting, StringComparison.Ordinal);
        Assert.Contains("Not approved yet, so it was not checked", waiting, StringComparison.Ordinal);

        Assert.Equal("Choose a target node first", cut.Find("[data-testid=install-go-why]").TextContent);
        Assert.NotEmpty(cut.FindAll("[data-testid=install-sweep]"));
    }

    [Fact]
    public async Task ANodeThatDoesNotAnswer_IsNamed_AndInstallStaysOffUntilACheckSucceeds()
    {
        await using var fleet = await Fleet.StartAsync();
        using var ctx = fleet.Context();
        var cut = ctx.Render<InstallModel>();
        await SettledAsync(cut);
        Assert.NotEmpty(cut.FindAll("[data-testid=install-use-dgx]"));

        // The inventory read fails while the master still counts the node as online: the product's "Unknown".
        fleet.Cluster.Dgx.SetPartitioned(true);
        cut.ChangeAt("[data-testid=install-target]", "dgx");
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-testid=install-not-read]")), Wait);
        var notice = cut.Find("[data-testid=install-not-read]");
        Assert.Contains("dgx's inventory could not be read", notice.TextContent, StringComparison.Ordinal);
        Assert.Contains("did not answer within 10 s", notice.TextContent, StringComparison.Ordinal);
        Assert.Equal("alert", notice.GetAttribute("role"));
        Assert.Equal("nodes/dgx", notice.QuerySelector("a")!.GetAttribute("href"));
        Assert.Equal("Not checked", cut.Find("[data-testid=install-verdict]").TextContent.Trim());
        Assert.Equal("Needs a finished check", cut.Find("[data-testid=install-go-why]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=recipe-target-report]"));

        // Then the master sees it offline: the product's "Unavailable", with the reason.
        await fleet.Master.WaitForNodeAsync("dgx", n => !n.IsServing, "dgx offline");
        cut.ClickAt("[data-testid=install-check-again]");
        cut.WaitForAssertion(() => Assert.Contains("dgx cannot take a model now", cut.Find("[data-testid=install-not-read]").TextContent, StringComparison.Ordinal), Wait);
        Assert.Contains("dgx is offline", cut.Find("[data-testid=install-not-read]").TextContent, StringComparison.Ordinal);

        fleet.Cluster.Dgx.SetPartitioned(false);
        await fleet.Master.WaitForNodeAsync("dgx", n => n.IsServing, "dgx online again");
        cut.ClickAt("[data-testid=install-check-again]");
        cut.WaitForAssertion(() => Assert.Equal("Can install", cut.Find("[data-testid=install-verdict]").TextContent.Trim()), Wait);
        Assert.Empty(cut.FindAll("[data-testid=install-not-read]"));
    }

    // ---- card 3: the install ----

    [Fact]
    public async Task Install_StaysOnThePage_ShowsTheStepsWhileItRuns_ThenTheResult()
    {
        await using var fleet = await Fleet.StartAsync();
        await fleet.Cluster.Dgx.SetDownloadsHeldAsync(true);
        using var ctx = fleet.Context();
        var cut = ctx.Render<InstallModel>(p => p.Add(x => x.PollInterval, TimeSpan.FromMilliseconds(50)));
        await SettledAsync(cut);
        cut.ChangeAt("[data-testid=install-target]", "dgx");
        cut.WaitForAssertion(() => Assert.False(cut.Find("[data-testid=install-go]").HasAttribute("disabled")), Wait);

        cut.ClickAt("[data-testid=install-go]");

        // Installing: the page did not go anywhere, the fields are locked with the reason, the button cannot be sent twice.
        cut.WaitForAssertion(() => Assert.StartsWith("Running ", cut.Find("[data-testid=install-state]").TextContent.Trim(), StringComparison.Ordinal), Wait);
        Assert.Empty(ctx.Services.GetRequiredService<NavigationManager>().ToBaseRelativePath(ctx.Services.GetRequiredService<NavigationManager>().Uri));
        Assert.True(cut.Find("[data-testid=install-target]").HasAttribute("disabled"));
        Assert.True(cut.Find("[data-testid=install-recipe]").HasAttribute("disabled"));
        Assert.Equal("Recipe and target are locked while the install runs.", cut.Find("[data-testid=install-locked]").TextContent);
        Assert.Equal("Installing…", cut.Find("[data-testid=install-go]").TextContent.Trim());
        Assert.Equal("Running: it cannot be sent twice", cut.Find("[data-testid=install-go-why]").TextContent);
        Assert.Equal("locked while it installs", cut.Find("[data-testid=install-refresh-why]").TextContent);
        Assert.Contains("You can leave this page", cut.Find("[data-testid=install-leave]").TextContent, StringComparison.Ordinal);
        Assert.Contains(ctx.JSInterop.Invocations, call => call.Identifier.EndsWith(".focus", StringComparison.Ordinal)); // the steps took the focus the button lost

        // The steps: the model is added, the download is the current one with the node's own bytes and speed.
        Assert.Equal("done", cut.Find("[data-testid=install-step-add]").GetAttribute("data-state"));
        cut.WaitForAssertion(() =>
        {
            var download = cut.Find("[data-testid=install-step-download]");
            Assert.Equal("current", download.GetAttribute("data-state"));
            Assert.Equal("step", download.GetAttribute("aria-current"));
            Assert.Contains("3.00 GiB of 4.00 GiB · 512.0 MiB/s · about 1 min left", download.TextContent, StringComparison.Ordinal);
            Assert.Equal("75", download.QuerySelector("[role=progressbar]")!.GetAttribute("aria-valuenow"));
        }, Wait);
        Assert.Equal("todo", cut.Find("[data-testid=install-step-image]").GetAttribute("data-state"));
        Assert.Equal("todo", cut.Find("[data-testid=install-step-place]").GetAttribute("data-state"));
        Assert.NotNull(await fleet.Master.Models.GetAsync(Recipe.Model.Id, Ct));

        await fleet.Cluster.Dgx.SetDownloadsHeldAsync(false);

        // Installed: every step done, the result in place, the way on to the model and its start.
        cut.WaitForAssertion(() => Assert.Equal("Installed", cut.Find("[data-testid=install-state]").TextContent.Trim()), Wait);
        await SettledAsync(cut); // the requirements are read again when an install ends
        Assert.All(cut.FindAll("[data-testid=install-steps] li"), step => Assert.Equal("done", step.GetAttribute("data-state")));
        var done = cut.Find("[data-testid=install-done]");
        Assert.Contains($"{Recipe.Model.ServedName} is installed on dgx and stopped", done.TextContent, StringComparison.Ordinal);
        Assert.Contains("in all", done.TextContent, StringComparison.Ordinal);
        Assert.Equal($"models/{Recipe.Model.Id}/overview", cut.Find("[data-testid=install-open]").GetAttribute("href"));
        Assert.Contains("c-btn--primary", cut.Find("[data-testid=install-open]").ClassName!, StringComparison.Ordinal);
        Assert.Single(cut.FindAll(".c-card .c-btn--primary"));
        Assert.Equal("dgx", (await fleet.Master.Models.GetAsync(Recipe.Model.Id, Ct))!.Placement?.NodeId);
        Assert.False(cut.Find("[data-testid=install-target]").HasAttribute("disabled"));
        Assert.Null(await fleet.Master.Client("dgx").GetRuntimeAsync(Recipe.Model.Id, Ct)); // left stopped

        // The requirements were read again: they say what the node holds now.
        Assert.DoesNotContain("Download required", cut.Find("[data-testid=recipe-target-report]").TextContent, StringComparison.Ordinal);

        // Start… asks first with the fit check on the node (the lifecycle's dialog), then follows the product's start path.
        cut.ClickAt("[data-testid=install-start]");
        cut.WaitForAssertion(() => Assert.Equal($"Start {Recipe.Model.ServedName} on dgx?", cut.Find("[data-testid=ask-start-dialog] h2").TextContent), Wait);
        cut.ClickAt("[data-testid=ask-start-dialog-confirm]");
        cut.WaitForAssertion(() => Assert.Contains("is starting", cut.Find("[data-testid=install-result]").TextContent, StringComparison.Ordinal), Wait);
        await ExitEnv.UntilAsync(async () => await fleet.Master.Client("dgx").GetRuntimeAsync(Recipe.Model.Id, Ct) is not null, "the installed model started on dgx");
    }

    [Fact]
    public async Task ASecondVisit_ShowsTheInstallThatRunsInTheMaster_AndLaterItsResult()
    {
        await using var fleet = await Fleet.StartAsync();
        await fleet.Cluster.Dgx.SetDownloadsHeldAsync(true);
        await fleet.Master.Moves.InstallRecipeAsync(Recipe.Id, "dgx", new MoveCaller("api:test", "test"), Ct);

        using (var ctx = fleet.Context())
        {
            var cut = ctx.Render<InstallModel>(p => p.Add(x => x.PollInterval, TimeSpan.FromMilliseconds(50)));
            cut.WaitForAssertion(() => Assert.StartsWith("Running ", cut.Find("[data-testid=install-state]").TextContent.Trim(), StringComparison.Ordinal), Wait);
            Assert.Equal("dgx", cut.Find("[data-testid=install-target]").GetAttribute("value"));
            Assert.True(cut.Find("[data-testid=install-target]").HasAttribute("disabled"));
            Assert.NotEmpty(cut.FindAll("[data-testid=install-cancel]"));
            Assert.Contains("on dgx", cut.Find("[data-testid=install-step-download]").TextContent, StringComparison.Ordinal);

            await fleet.Cluster.Dgx.SetDownloadsHeldAsync(false);
            cut.WaitForAssertion(() => Assert.Equal("Installed", cut.Find("[data-testid=install-state]").TextContent.Trim()), Wait);
        }

        // Opened again after it ended: the master still has the finished record, so the result is still on the page.
        using var later = fleet.Context();
        var again = later.Render<InstallModel>();
        await SettledAsync(again);
        Assert.Equal("Installed", again.Find("[data-testid=install-state]").TextContent.Trim());
        Assert.Contains("is installed on dgx and stopped", again.Find("[data-testid=install-done]").TextContent, StringComparison.Ordinal);

        // Another target is another question: the model exists now, and Install is not offered for it.
        again.ChangeAt("[data-testid=install-target]", "pc-office");
        Assert.Equal("Exists", again.Find("[data-testid=install-state]").TextContent.Trim());
        Assert.Empty(again.FindAll("[data-testid=install-go]"));
    }

    [Fact]
    public async Task AStepThatFails_NamesTheCauseAndTheNextStep_AndRetryStartsAgain()
    {
        // The node refuses the recipe's image, so the install fails at the image step, after the downloads.
        await using var fleet = await Fleet.StartAsync(dgx: o => Fleet.Fits(o) with { AllowTagPulls = false });
        using var ctx = fleet.Context();
        var cut = ctx.Render<InstallModel>(p => p.Add(x => x.PollInterval, TimeSpan.FromMilliseconds(20)));
        await SettledAsync(cut);
        cut.ChangeAt("[data-testid=install-target]", "dgx");
        cut.WaitForAssertion(() => Assert.False(cut.Find("[data-testid=install-go]").HasAttribute("disabled")), Wait);
        cut.ClickAt("[data-testid=install-go]");

        cut.WaitForAssertion(() => Assert.Equal("Failed", cut.Find("[data-testid=install-state]").TextContent.Trim()), Wait);
        await SettledAsync(cut);
        var failed = cut.Find("[data-testid=install-failed]");
        Assert.Equal("alert", failed.GetAttribute("role"));
        Assert.Contains($"Install of {Recipe.Model.ServedName} on dgx stopped", failed.TextContent, StringComparison.Ordinal);
        Assert.Contains("refused the image tensorfold:source", failed.TextContent, StringComparison.Ordinal);
        Assert.Contains("an approved digest is required. The model exists", System.Text.RegularExpressions.Regex.Replace(failed.TextContent, @"\s+", " "), StringComparison.Ordinal);
        Assert.Contains("The model exists, stopped and on no node. Retry downloads what is missing on dgx", failed.TextContent, StringComparison.Ordinal);
        Assert.Equal("done", cut.Find("[data-testid=install-step-download]").GetAttribute("data-state"));
        Assert.Equal("Retry", cut.Find("[data-testid=install-go]").TextContent.Trim());
        Assert.Contains("c-btn--primary", cut.Find("[data-testid=install-go]").ClassName!, StringComparison.Ordinal);
        Assert.Equal($"models/{Recipe.Model.Id}/overview", cut.Find("[data-testid=install-open]").GetAttribute("href"));
        var stored = await fleet.Master.Models.GetAsync(Recipe.Model.Id, Ct);
        Assert.NotNull(stored);
        Assert.Null(stored.Placement);

        // Opened again: still Failed with its cause. The record does not say which later step stopped it, so none is marked.
        using (var later = fleet.Context())
        {
            var again = later.Render<InstallModel>();
            await SettledAsync(again);
            Assert.Equal("Failed", again.Find("[data-testid=install-state]").TextContent.Trim());
            Assert.Contains("refused the image", again.Find("[data-testid=install-failed]").TextContent, StringComparison.Ordinal);
            Assert.Equal("done", again.Find("[data-testid=install-step-download]").GetAttribute("data-state"));
            Assert.Equal("notdone", again.Find("[data-testid=install-step-image]").GetAttribute("data-state"));
            Assert.Empty(again.FindAll("[data-testid=install-steps] li[data-state=failed]"));
        }

        // Retry sends the install again (it fails again here: the node still refuses the image).
        string firstRecord = (await fleet.Master.Moves.GetAsync(Recipe.Model.Id, Ct))!.Record.Id;
        cut.WaitForAssertion(() => Assert.False(cut.Find("[data-testid=install-go]").HasAttribute("disabled")), Wait);
        cut.ClickAt("[data-testid=install-go]");
        await ExitEnv.UntilAsync(async () => await fleet.Master.Moves.GetAsync(Recipe.Model.Id, Ct) is { Active: false } view && view.Record.Id != firstRecord,
            "a second install record that ended");
        cut.WaitForAssertion(() => Assert.Equal("Failed", cut.Find("[data-testid=install-state]").TextContent.Trim()), Wait);
    }

    [Fact]
    public async Task Cancel_AsksFirst_ThenTheInstallStopsAndTheModelStaysUnplaced()
    {
        await using var fleet = await Fleet.StartAsync();
        await fleet.Cluster.Dgx.SetDownloadsHeldAsync(true);
        using var ctx = fleet.Context();
        var cut = ctx.Render<InstallModel>(p => p.Add(x => x.PollInterval, TimeSpan.FromMilliseconds(50)));
        await SettledAsync(cut);
        cut.ChangeAt("[data-testid=install-target]", "dgx");
        cut.WaitForAssertion(() => Assert.False(cut.Find("[data-testid=install-go]").HasAttribute("disabled")), Wait);
        cut.ClickAt("[data-testid=install-go]");
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-testid=install-cancel]")), Wait);

        Assert.Equal("dialog", cut.Find("[data-testid=install-cancel]").GetAttribute("aria-haspopup"));
        cut.ClickAt("[data-testid=install-cancel]");
        var dialog = cut.Find("[data-testid=install-cancel-dialog]");
        Assert.Equal("true", dialog.GetAttribute("data-open"));
        Assert.Contains($"Cancel the install of {Recipe.Model.ServedName}?", dialog.TextContent, StringComparison.Ordinal);
        Assert.Contains("on dgx are cancelled and nothing is placed", dialog.TextContent, StringComparison.Ordinal);
        Assert.NotNull(await fleet.Master.Ownership.GetForModelAsync(Recipe.Model.Id, Ct)); // nothing happened yet

        cut.ClickAt("[data-testid=install-cancel-dialog-confirm]");

        cut.WaitForAssertion(() => Assert.Equal("Failed", cut.Find("[data-testid=install-state]").TextContent.Trim()), Wait);
        await SettledAsync(cut);
        Assert.Contains("Cancelled by the operator.", cut.Find("[data-testid=install-failed]").TextContent, StringComparison.Ordinal);
        Assert.Equal("failed", cut.Find("[data-testid=install-step-download]").GetAttribute("data-state"));
        Assert.Empty(cut.FindAll("[data-testid=install-cancel]"));
        await fleet.Master.WaitForMoveEndAsync(Recipe.Model.Id);
        Assert.Null((await fleet.Master.Models.GetAsync(Recipe.Model.Id, Ct))!.Placement);
    }

    [Fact]
    public async Task AModelThatAlreadyExists_IsNamedWithALinkToIt_AndInstallIsNotOffered()
    {
        var existing = MoveCluster.Model(Recipe.Model.Id, "other-weights") with { Placement = new ModelPlacement("dgx") };
        await using var fleet = await Fleet.StartAsync(models: [existing]);
        using var ctx = fleet.Context();
        var cut = ctx.Render<InstallModel>();

        await SettledAsync(cut);
        Assert.Equal("Exists", cut.Find("[data-testid=install-state]").TextContent.Trim());
        var notice = cut.Find("[data-testid=install-exists]");
        Assert.Contains($"A model with the id {Recipe.Model.Id} already exists", notice.TextContent, StringComparison.Ordinal);
        Assert.Contains("It is placed on dgx", notice.TextContent, StringComparison.Ordinal);
        Assert.Contains("Nothing was changed", notice.TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=install-go]"));
        Assert.Empty(cut.FindAll("[data-testid^=install-use-]")); // no node is suggested for a model that is there
        Assert.Equal($"models/{Recipe.Model.Id}/overview", cut.Find("[data-testid=install-open]").GetAttribute("href"));
        Assert.Equal($"models/{Recipe.Model.Id}", cut.Find("[data-testid=install-open-settings]").GetAttribute("href"));
    }

    [Fact]
    public async Task AModelAddedWhileThePageWasOpen_TurnsTheRefusalIntoTheSameNamedState()
    {
        await using var fleet = await Fleet.StartAsync();
        using var ctx = fleet.Context();
        var cut = ctx.Render<InstallModel>();
        await SettledAsync(cut);
        cut.ChangeAt("[data-testid=install-target]", "dgx");
        cut.WaitForAssertion(() => Assert.False(cut.Find("[data-testid=install-go]").HasAttribute("disabled")), Wait);

        // Someone adds a model with the recipe's id (not from the recipe) before Install is pressed.
        using (ModelWriteScope.ExpectNewModel())
        {
            await fleet.Master.Models.UpsertAsync(MoveCluster.Model(Recipe.Model.Id, "other-weights") with { Placement = null }, Ct);
        }

        cut.ClickAt("[data-testid=install-go]");

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-testid=install-exists]")), Wait);
        var notice = cut.Find("[data-testid=install-exists]");
        Assert.Equal("alert", notice.GetAttribute("role"));
        Assert.Contains($"Not installed: a model with the id {Recipe.Model.Id} already exists", notice.TextContent, StringComparison.Ordinal);
        Assert.Contains("It was not added from this recipe and is on no node", notice.TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("Exception", cut.Markup, StringComparison.Ordinal);
        Assert.Null(await fleet.Master.Ownership.GetForModelAsync(Recipe.Model.Id, Ct));
    }

    // ---- the requirements report, on Install and in the move dialog ----

    [Fact]
    public void TheReport_IsOptionCsTable_OneRowPerRequirement_WithOrWithoutAScope()
    {
        var preview = new RecipePreview(Recipe.Id, "dgx",
        [
            new("Platform", "Compatible", "Requires Linux arm64."),
            new("Runtime", "Missing", "TensorFold", true),
            new("Serving memory", "Busy", "103 GiB budget."),
        ]);
        using var ctx = new BunitContext();

        // Alone (a test, the move dialog's body) and inside a scope (Install's page) it is the same table.
        var alone = ctx.Render<RecipeTargetReport>(p => p.Add(x => x.Preview, preview));
        Assert.Equal("State on dgx", alone.FindAll("[data-testid=recipe-target-report] th")[1].TextContent);
        Assert.Equal(["Platform", "Runtime", "Serving memory"], [.. alone.FindAll("tbody tr").Select(tr => tr.Children[0].TextContent)]);
        Assert.Empty(alone.FindAll("li"));

        var c = ctx.Render<CScope>(p => p.AddChildContent<RecipeTargetReport>(r => r.Add(x => x.Preview, preview)));
        Assert.Equal(3, c.FindAll("table.c-tbl tbody tr").Count);
        Assert.Single(c.FindAll("tr.c-bad"));
        Assert.NotNull(c.Find("[data-testid='requirement-Platform'] .c-st--ready"));
        Assert.NotNull(c.Find("[data-testid='requirement-Runtime'] .c-st--failed"));
        Assert.NotNull(c.Find("[data-testid='requirement-Serving memory'] .c-st--busy"));

        Assert.Equal(1, RecipeTargetReport.Blocking(preview));
        Assert.Equal(["Serving memory"], [.. RecipeTargetReport.Notes(preview).Select(r => r.Item)]);
        Assert.False(RecipeTargetReport.NotRead(preview));
        Assert.True(RecipeTargetReport.NotRead(new RecipePreview(Recipe.Id, "dgx", [new("Inventory", "Unknown", "…", true)])));
        Assert.True(RecipeTargetReport.NotRead(new RecipePreview(Recipe.Id, "dgx", [new("Target", "Unavailable", "…", true)])));
    }

    // ---- the steps, from records the cluster cannot hold still ----

    [Fact]
    public void Steps_FollowTheRecordsStage_AndTellTheImageFromTheDownloadsByTheFolders()
    {
        static string[] States(IReadOnlyList<InstallStep> steps) => [.. steps.Select(s => $"{s.Key}:{s.State}")];

        Assert.Equal(["add:Todo", "download:Todo", "image:Todo", "place:Todo"], States(InstallProgress.Steps(Recipe, "", null)));
        Assert.Contains("on the node", InstallProgress.Steps(Recipe, "", null)[1].Label, StringComparison.Ordinal);
        Assert.Equal("56.80 GiB", InstallProgress.Steps(Recipe, "dgx", null)[1].Sub);

        var downloading = View(MoveStages.Downloading, done: false);
        Assert.Equal(["add:Done", "download:Current", "image:Todo", "place:Todo"], States(InstallProgress.Steps(Recipe, "dgx", downloading)));
        Assert.Equal(InstallProgress.Download, InstallProgress.CurrentStep(downloading.Record, Recipe));

        // Still the stage "downloading", every folder complete: the stage is at the image now.
        var building = View(MoveStages.Downloading, done: true);
        var steps = InstallProgress.Steps(Recipe, "dgx", building);
        Assert.Equal(["add:Done", "download:Done", "image:Current", "place:Todo"], States(steps));
        Assert.Equal("Building the engine image tensorfold:source on dgx", steps[2].Label);
        Assert.Equal("Verifying the engine image tensorfold:source on dgx", InstallProgress.Steps(Recipe, "dgx", building, imagePresent: true)[2].Label);

        Assert.Equal(["add:Done", "download:Done", "image:Done", "place:Current"], States(InstallProgress.Steps(Recipe, "dgx", View(MoveStages.SourceStopped, done: true))));
        Assert.Equal(["add:Done", "download:Done", "image:Done", "place:Done"], States(InstallProgress.Steps(Recipe, "dgx", View(MoveStages.Done, done: true, active: false))));

        // Failed: at the downloads when a folder is incomplete; after them, at the step it was last seen at. A last look
        // from while the downloads still ran (a slow poll) does not name the step: the folders say the downloads ended.
        Assert.Equal(["add:Done", "download:Done", "image:NotDone", "place:NotDone"],
            States(InstallProgress.Steps(Recipe, "dgx", View(MoveStages.Failed, done: true, active: false), InstallProgress.Download)));
        Assert.Equal(["add:Done", "download:Failed", "image:NotDone", "place:NotDone"],
            States(InstallProgress.Steps(Recipe, "dgx", View(MoveStages.Failed, done: false, active: false), InstallProgress.Place)));
        Assert.Equal(["add:Done", "download:Done", "image:Failed", "place:NotDone"],
            States(InstallProgress.Steps(Recipe, "dgx", View(MoveStages.Failed, done: true, active: false), InstallProgress.Image)));
        Assert.Equal(["add:Done", "download:Failed", "image:NotDone", "place:NotDone"],
            States(InstallProgress.Steps(Recipe, "dgx", View(MoveStages.Failed, done: false, active: false))));
        Assert.Equal(["add:Done", "download:Done", "image:NotDone", "place:NotDone"],
            States(InstallProgress.Steps(Recipe, "dgx", View(MoveStages.Failed, done: true, active: false))));
    }

    [Fact]
    public void ADownloadLine_PrintsOnlyWhatTheNodeReported()
    {
        const long GiB = 1L << 30;
        var running = new MoveDownloadView("org/a", "a", DownloadState.Downloading, 21 * GiB, 56 * GiB, null) { BytesPerSecond = 140d * (1 << 20) };
        Assert.Equal("a · 21.00 GiB of 56.00 GiB · 140.0 MiB/s · about 5 min left", InstallProgress.DownloadLine(running));
        // No speed yet (the node needs two samples), or no size: nothing is made up.
        Assert.Equal("a · 21.00 GiB of 56.00 GiB", InstallProgress.DownloadLine(running with { BytesPerSecond = null }));
        Assert.Equal("a · 21.00 GiB of unknown size · 140.0 MiB/s", InstallProgress.DownloadLine(running with { TotalBytes = 0 }));
        Assert.Equal("a · 2.00 GiB of 300.00 GiB · 10.0 MiB/s · about 8 h 29 min left",
            InstallProgress.DownloadLine(running with { BytesDownloaded = 2 * GiB, TotalBytes = 300 * GiB, BytesPerSecond = 10d * (1 << 20) }));
        Assert.Equal("a · 56.00 GiB of 56.00 GiB · done", InstallProgress.DownloadLine(running with { State = DownloadState.Completed, BytesDownloaded = 56 * GiB }));
        Assert.Equal("a · 0.0 MiB of 56.00 GiB · queued", InstallProgress.DownloadLine(running with { State = DownloadState.Queued, BytesDownloaded = 0 }));
        Assert.Equal("a · 0.0 MiB of unknown size · waiting for the node", InstallProgress.DownloadLine(new MoveDownloadView("org/a", "a", null, 0, 0, null)));
        Assert.Equal("a · 21.00 GiB of 56.00 GiB · failed: disk full", InstallProgress.DownloadLine(running with { State = DownloadState.Failed, Error = "disk full " }));
    }

    private static MoveStatusView View(string stage, bool done, bool active = true) => new()
    {
        Active = active,
        Record = new OwnershipRecord
        {
            Id = "move-test",
            Kind = OwnershipKind.Move,
            ModelId = Recipe.Model.Id,
            Stage = stage,
            StartedAt = DateTimeOffset.UnixEpoch,
            Move = new MoveDetails
            {
                SourceNodeId = "",
                SourceNodeUid = "",
                TargetNodeId = "dgx",
                TargetNodeUid = "uid",
                Folders = [.. Recipe.Model.Sources.Select((s, i) => new MoveFolderWork(s.Folder, s.RepoId, [])
                {
                    State = done || i == 0 ? DownloadState.Completed : DownloadState.Downloading,
                })],
            },
        },
    };

    /// <summary>
    /// A <see cref="MoveCluster"/> for the bundled recipe: <c>dgx</c> can take it unless the test says otherwise,
    /// <c>pc-office</c> is an x64 node without TensorFold and cannot.
    /// </summary>
    private sealed class Fleet : IAsyncDisposable
    {
        private Fleet(MoveCluster cluster, MoveMaster master)
        {
            Cluster = cluster;
            Master = master;
        }

        public MoveCluster Cluster { get; }

        public MoveMaster Master { get; }

        /// <summary>What a node needs to take the recipe: verified downloads, the recipe's image builder, TensorFold.</summary>
        public static FakeAgentOptions Fits(FakeAgentOptions o) => o with
        {
            Features = [.. o.Features, AgentFeatures.RuntimeTensorFoldContainer, AgentFeatures.DownloadsHfNative, .. AgentFeatures.RecipeBuilds],
            ExtraRuntimes = [new RuntimeCapability { Kind = RuntimeKind.TensorFold, Delivery = LaunchDelivery.Container, Available = true }],
            DownloadDuration = TimeSpan.FromMilliseconds(40),
            AvailableMemoryGiB = 120,
        };

        public static async Task<Fleet> StartAsync(Func<FakeAgentOptions, FakeAgentOptions>? dgx = null, NodeRecord[]? extra = null, ModelDefinition[]? models = null)
        {
            var cluster = await MoveCluster.StartAsync(
                dgxOptions: dgx ?? Fits,
                pcOptions: o => o with { Arch = "amd64" },
                extraNodes: extra ?? [],
                models: models ?? []);
            try
            {
                return new Fleet(cluster, await cluster.StartMasterAsync());
            }
            catch
            {
                await cluster.DisposeAsync();
                throw;
            }
        }

        /// <summary>A bUnit context over the master's own services, with a signed-in admin.</summary>
        public BunitContext Context()
        {
            var ctx = new BunitContext();
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            var auth = ctx.AddAuthorization();
            auth.SetAuthorized("admin");
            auth.SetClaims([.. TestAdmin.User.Claims]);
            var master = Master.Factory.Services;
            void Copy<T>()
                where T : class
            {
                if (master.GetService<T>() is { } instance)
                {
                    ctx.Services.AddSingleton(instance);
                }
            }

            Copy<IModelRegistry>();
            Copy<INodeRegistry>();
            Copy<INodeStatusCache>();
            Copy<IModelRuntime>();
            Copy<MoveService>();
            Copy<IOwnershipStore>();
            Copy<IAgentClientFactory>();
            Copy<TimeProvider>();
            ctx.Services.AddSingleton(master.GetRequiredService<IOptions<MirbadLLMOptions>>());
            ctx.Services.AddScoped<Toasts>();
            return ctx;
        }

        public async ValueTask DisposeAsync()
        {
            await Master.DisposeAsync();
            await Cluster.DisposeAsync();
        }
    }
}
