using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;
using TestContext = Xunit.TestContext;

#pragma warning disable CA1707 // underscore test names

namespace MirbadLLM.UnitTests.Web;

/// <summary>
/// Reviews in option C (changes.md 5.17 to 5.23, RV-01 to RV-04, D-24, missed.md 5 items 9, 10, 20 to 25): a link opens
/// exactly the trial it names, or says which trial and why and shows no rating form; a plain visit opens the newest group;
/// the trial's own prompt is shown; the preview stays closed and sandboxed until asked, one size for both blind outputs;
/// the lowest score is per criterion; Save says its outcome beside the button and names the trial; a blind vote saves on
/// the click, names both models and offers the next comparison; blind counts are not shown; nothing saves on load.
/// </summary>
public sealed class ScenarioReviewsPageTests : IDisposable
{
    private static readonly ModelDefinition Alpha = new() { Id = "alpha", ServedName = "Alpha 8B", ModelPath = "Alpha", MemoryBudgetGiB = 20 };
    private static readonly ModelDefinition Beta = Alpha with { Id = "beta", ServedName = "Beta 4B" };

    private static readonly IReadOnlyList<ReviewCriterion> Rubric =
    [
        new("Layout", "Broken", "Usable", "Polished"),
        new("Copy", "Unclear", "Plain", "Sharp"),
    ];

    private static readonly ScenarioRevision Landing = new(Guid.NewGuid(), Guid.NewGuid(), new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero),
        "Landing page", "Build a landing page for a bakery.", "Write one index.html for a bakery.", Rubric: Rubric);

    private static readonly ScenarioRevision Older = Landing with { Id = Guid.NewGuid(), Revision = Guid.NewGuid(), Title = "Older scenario", Prompt = "Older prompt." };

    private const string Page = """{"files":[{"name":"index.html","content":"<!doctype html><title>Bakery</title><p>Fresh bread</p>"}]}""";

    private readonly string _dataPath = Path.Combine(Path.GetTempPath(), "mirbadllm-reviews-" + Guid.NewGuid().ToString("N"));
    private readonly BenchmarkStore _store;

    public ScenarioReviewsPageTests() => _store = new BenchmarkStore(Options.Create(new MirbadLLMOptions { DataPath = _dataPath }));

    public void Dispose()
    {
        if (Directory.Exists(_dataPath)) Directory.Delete(_dataPath, recursive: true);
    }

    private static ScenarioTrial Ok(int window, int repetition, string output = "Plain answer.") =>
        new(window, repetition, new ScenarioSample(4, 0.41, 3912, 1812, output, "stop"), null);

    private static ScenarioExecution Run(ModelDefinition model, ScenarioRevision scenario, IReadOnlyList<ScenarioTrial> trials, int minutesAgo = 10,
        bool finished = true, Guid? job = null) =>
        new(Guid.NewGuid(), scenario, model, DateTimeOffset.UtcNow.AddMinutes(-minutesAgo), trials, "Completed",
            finished ? DateTimeOffset.UtcNow.AddMinutes(-minutesAgo + 2) : null, JobId: job);

    private async Task<ScenarioExecution> SaveAsync(ScenarioExecution run)
    {
        await _store.SaveExecutionAsync(run);
        return run;
    }

    private BunitContext Context(string address)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(_store);
        ctx.Services.AddSingleton(new Toasts());
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo(address);
        return ctx;
    }

    private static string Text(IRenderedComponent<ScenarioReviews> page, string testId) => page.Find($"[data-testid={testId}]").TextContent;

    private int Ballots() =>
        Directory.Exists(Path.Combine(_dataPath, "scenario-reviews")) ? Directory.GetFiles(Path.Combine(_dataPath, "scenario-reviews"), "*.json", SearchOption.AllDirectories).Length : 0;

    [Fact]
    public async Task APlainVisit_OpensTheNewestGroup_WithItsPromptOpenAndItsOutput()
    {
        await SaveAsync(Run(Alpha, Older, [Ok(4096, 1)], minutesAgo: 60));
        await SaveAsync(Run(Alpha, Landing, [Ok(4096, 1), Ok(4096, 2)], minutesAgo: 5));
        using var ctx = Context("scenario-reviews");
        var page = ctx.Render<ScenarioReviews>();

        page.WaitForAssertion(() => Assert.Contains("Write one index.html for a bakery.", Text(page, "review-prompt-text"), StringComparison.Ordinal));
        // The newest run's first group is open, the groups are a table with outputs and how many await review (RV-04).
        Assert.Equal("3 groups · 3 outputs · 3 awaiting review", Text(page, "reviews-stamp").Trim());
        var rows = page.FindAll("[data-testid=review-group]");
        Assert.Equal(3, rows.Count);
        Assert.Contains("c-sel", rows[0].ClassName, StringComparison.Ordinal);
        Assert.Contains("Landing page", rows[0].TextContent, StringComparison.Ordinal);
        Assert.Contains($"4K·1 · {UiFormat.ShortDate(Landing.SavedAt)} · open", rows[0].TextContent, StringComparison.Ordinal); // the revision's date, as "9 Dec 13:00"
        // The prompt card is open and says which trial and revision; the output is open on arrival (5.19); the rating card names its trial.
        Assert.Contains("4K window · trial 1 · scenario revision " + JobWords.ShortId(Landing.Revision), Text(page, "review-prompt-trial"), StringComparison.Ordinal);
        Assert.Contains("Plain answer.", Text(page, "out-text"), StringComparison.Ordinal);
        Assert.Equal("Saves for 4K·1 of Alpha 8B.", Text(page, "review-for").Trim());
        Assert.Contains("started ", Text(page, "out-facts"), StringComparison.Ordinal);
        Assert.Contains("0.41 s to first token · 3,912 input tokens · finish: stop", Text(page, "out-facts"), StringComparison.Ordinal);

        // Another group opens in place; nothing was saved by opening, choosing or scoring (nothing saves on load).
        page.FindAll("[data-testid=review-group] button")[0].Click();
        page.WaitForAssertion(() => Assert.Equal("Saves for 4K·2 of Alpha 8B.", Text(page, "review-for").Trim()));
        page.Find("[aria-label='Layout: 4']").Click();
        Assert.Equal(0, Ballots());
    }

    [Fact]
    public async Task ALink_OpensExactlyTheTrialItNames_AndTheBuiltInScenarioShowsTheTrialsOwnPrompt()
    {
        // The policy scenario of the catalogue sends a different packet per trial (missed.md 10): the page shows what this trial sent.
        var policy = new ScenarioRevision(new Guid("f9548a1d-407f-4cae-8504-f1931eed4403"), Guid.NewGuid(), DateTimeOffset.UtcNow.AddDays(-1),
            "Find the rule in force", "Compare windows.", "For domestic travel on 15 April 2026, what nightly hotel cap applies?", Rubric: Rubric);
        var run = await SaveAsync(Run(Alpha, policy, [Ok(4096, 1), Ok(4096, 2)]));
        using var ctx = Context(ObjectLinks.Review(run.Id, 4096, 2));
        var page = ctx.Render<ScenarioReviews>();

        page.WaitForAssertion(() => Assert.Equal(policy.TrialPrompt(4096, 2).ReplaceLineEndings("\n"), Text(page, "review-prompt-text").ReplaceLineEndings("\n")));
        Assert.NotEqual(policy.TrialPrompt(4096, 1), policy.TrialPrompt(4096, 2));
        Assert.Contains("trial 2", Text(page, "review-prompt-trial"), StringComparison.Ordinal);
        Assert.Equal("Saves for 4K·2 of Alpha 8B.", Text(page, "review-for").Trim());
        Assert.Contains("Find the rule in force", page.Find("[data-testid=review-group].c-sel").TextContent, StringComparison.Ordinal);
        Assert.Contains("4K·2", page.Find("[data-testid=review-group].c-sel").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ALinkToATrialWithoutOutput_NamesItAndWhy_OpensNothing_AndOffersTheJobAndTheNearestTrial()
    {
        var job = new ScenarioJob(Guid.NewGuid(), new ScenarioPlan([Landing.Revision], ["alpha"], [4096, 8192], 1, PresetProtocol: false), [],
            new DateTimeOffset(2026, 12, 9, 13, 0, 0, TimeSpan.Zero), "Failed", "Restored", SuiteName: "Game build suite");
        await _store.SaveScenarioJobAsync(job);
        var run = await SaveAsync(Run(Alpha, Landing,
            [Ok(4096, 1), new ScenarioTrial(8192, 1, null, """The model returned HTTP 500: {"error":{"message":"Out of memory."}}""")], job: job.Id));
        using var ctx = Context(ObjectLinks.Review(run.Id, 8192, 1));
        var page = ctx.Render<ScenarioReviews>();

        page.WaitForAssertion(() => Assert.Contains("This trial has no output to review: 8K·1 of Landing page on Alpha 8B", Text(page, "review-gone-callout"), StringComparison.Ordinal));
        string why = Text(page, "review-gone-callout");
        Assert.Contains("That trial Failed, so it has no output: The model returned HTTP 500: Out of memory.", why, StringComparison.Ordinal);
        Assert.DoesNotContain("{", why, StringComparison.Ordinal);
        Assert.Contains("The link came from job Game build suite · ", why, StringComparison.Ordinal);
        Assert.Contains("No other output was opened in its place", why, StringComparison.Ordinal);
        // No rating form, no output, no Save: a rating cannot be saved against another trial (D-24).
        Assert.Empty(page.FindAll("[data-testid=review-rating]"));
        Assert.Empty(page.FindAll("[data-testid=review-save]"));
        Assert.Empty(page.FindAll("[data-testid=review-output]"));
        Assert.Empty(page.FindAll("[data-testid=review-group].c-sel"));
        Assert.Equal(ObjectLinks.Job(job.Id) + "#trials", page.Find("[data-testid=review-gone-job]").GetAttribute("href"));
        var instead = page.Find("[data-testid=review-gone-instead]");
        Assert.Equal("Review 4K·1 instead", instead.TextContent.Trim());
        Assert.Equal(ObjectLinks.Review(run.Id, 4096, 1), instead.GetAttribute("href"));
        Assert.Contains("Pick a group on the left: every group listed has an output to review.", Text(page, "review-gone"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("unknown", "No run of this installation has that id")]
    [InlineData("running", "That run has no finish record")]
    [InlineData("no-window", "The link names the run but not its window and trial.")]
    [InlineData("not-reached", "That trial was Not reached: the run has no record of 8K·2.")]
    [InlineData("no-criteria", "Its scenario revision has no review criteria.")]
    [InlineData("skipped", "That trial was Skipped, so it has no output.")]
    public async Task EachReasonALinkStopsWorking_IsSaidInWords(string kind, string reason)
    {
        var run = kind switch
        {
            "running" => await SaveAsync(Run(Alpha, Landing, [Ok(4096, 1)], finished: false)),
            "no-criteria" => await SaveAsync(Run(Alpha, Landing with { Rubric = null }, [Ok(4096, 1)])),
            "skipped" => await SaveAsync(Run(Alpha, Landing, [Ok(4096, 1), new ScenarioTrial(8192, 1, null, "Skipped: the window is larger than the model's context.")])),
            _ => await SaveAsync(Run(Alpha, Landing, [Ok(4096, 1)])),
        };
        string address = kind switch
        {
            "unknown" => ObjectLinks.Review(Guid.NewGuid(), 4096, 1),
            "no-window" => $"scenario-reviews?run={run.Id}",
            "not-reached" => ObjectLinks.Review(run.Id, 8192, 2),
            "skipped" => ObjectLinks.Review(run.Id, 8192, 1),
            _ => ObjectLinks.Review(run.Id, 4096, 1),
        };
        using var ctx = Context(address);
        var page = ctx.Render<ScenarioReviews>();

        page.WaitForAssertion(() => Assert.Contains(reason, Text(page, "review-gone-callout"), StringComparison.Ordinal));
        Assert.Empty(page.FindAll("[data-testid=review-rating]"));
    }

    [Fact]
    public async Task TheLowestScoreIsPerCriterion_ZeroOnlyForFunctionalChecksOfTheBuiltInGame()
    {
        var game = new ScenarioRevision(new Guid("f9548a1d-407f-4cae-8504-f1931eed4404"), new Guid("f9548a1d-407f-4cae-8504-f1931eed4404"),
            DateTimeOffset.UtcNow.AddDays(-1), "Build a playable reaction game", "Reaction timer.", "Create index.html.",
            Rubric: [new("Functional checks", "None pass", "Some pass", "All pass"), new("Clarity", "Unclear", "Plain", "Clear")]);
        await SaveAsync(Run(Alpha, game, [Ok(8192, 1)]));
        using var ctx = Context("scenario-reviews");
        var page = ctx.Render<ScenarioReviews>();

        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("[data-testid=review-criterion]").Count));
        var criteria = page.FindAll("[data-testid=review-criterion]");
        Assert.Equal(["0", "1", "2", "3", "4", "5"], criteria[0].QuerySelectorAll(".c-seg button").Select(b => b.TextContent.Trim()));
        Assert.Equal(["1", "2", "3", "4", "5"], criteria[1].QuerySelectorAll(".c-seg button").Select(b => b.TextContent.Trim()));
        Assert.Equal("Score for Functional checks, 0 to 5", criteria[0].QuerySelector(".c-seg")!.GetAttribute("aria-label"));
    }

    [Fact]
    public async Task Save_IsRefusedBesideTheButton_UntilEveryCriterionHasAScore_ThenSavesForTheNamedTrial()
    {
        var run = await SaveAsync(Run(Alpha, Landing, [Ok(4096, 1)]));
        using var ctx = Context(ObjectLinks.Review(run.Id, 4096, 1));
        var page = ctx.Render<ScenarioReviews>();
        page.WaitForAssertion(() => Assert.Equal("private · awaiting review", page.Find("[data-testid=review-rating] .c-note").TextContent));

        page.Find("[data-testid=review-name]").Input("Mona");
        page.Find("[aria-label='Layout: 4']").Click();
        page.Find("[data-testid=review-save]").Click();
        page.WaitForAssertion(() => Assert.Equal("Not saved: 1 criterion has no score.", Text(page, "review-outcome").Trim()));
        Assert.Equal("alert", page.Find("[data-testid=review-outcome]").GetAttribute("role"));
        Assert.Equal("Choose a score for Copy.", page.Find(".c-err").TextContent.Trim());
        Assert.Equal(0, Ballots());

        page.Find("[aria-label='Copy: 5']").Click();
        page.Find("[data-testid=review-comment]").Input("Good.");
        page.Find("[data-testid=review-save]").Click();
        page.WaitForAssertion(() => Assert.Equal("Saved for 4K·1 of Alpha 8B.", Text(page, "review-outcome").Trim()));
        Assert.Empty(page.FindAll(".c-err"));
        Assert.Equal("private · 1 reviewer so far", page.Find("[data-testid=review-rating] .c-note").TextContent);
        Assert.Contains("mean 4.0 of 5", page.FindAll("[data-testid=review-criterion]")[0].TextContent, StringComparison.Ordinal);
        Assert.Equal("0", page.Find("[data-testid=review-group] td:last-child").TextContent.Trim()); // no longer awaiting review
        var summary = await _store.SummarizeReviewsAsync(run, run.Trials[0], TestContext.Current.CancellationToken);
        Assert.Equal(1, summary.Reviewers);
        Assert.Equal([4.0, 5.0], summary.Criteria.Select(c => c.Mean));
    }

    [Fact]
    public async Task ABlindVote_SavesOnTheClick_NamesBothModels_AndOffersTheNextComparison_WithNoBlindCountsShown()
    {
        var a = await SaveAsync(Run(Alpha, Landing, [Ok(4096, 1, Page)], minutesAgo: 6));
        var b = await SaveAsync(Run(Beta, Landing, [Ok(4096, 1, "Text only.")], minutesAgo: 5));
        using var ctx = Context(ObjectLinks.Review(a.Id, 4096, 1));
        var page = ctx.Render<ScenarioReviews>();
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("[data-testid=review-mode] button").Count));

        page.FindAll("[data-testid=review-mode] button")[1].Click();
        page.WaitForAssertion(() => Assert.Equal("model hidden", page.Find("[data-testid=review-output-a] .c-note").TextContent));
        Assert.Equal("model hidden", page.Find("[data-testid=review-output-b] .c-note").TextContent);
        Assert.Contains("2 outputs from 2 models", Text(page, "review-blind-about"), StringComparison.Ordinal);
        Assert.Empty(page.FindAll("[data-testid=review-rating]"));
        // One control sets the preview of both outputs (5.20); the page holds an HTML output, so it is in the page head.
        Assert.Equal(["Off", "Mobile 390 px", "Desktop 1024 px"], page.FindAll("[data-testid=review-preview-size] button").Select(x => x.TextContent.Trim()));

        // A vote with no name saves nothing.
        page.Find("[data-testid=review-vote-A]").Click();
        page.WaitForAssertion(() => Assert.Equal("Not saved: enter a reviewer name first.", Text(page, "review-outcome").Trim()));
        Assert.Equal(0, Ballots());

        page.Find("[data-testid=review-name]").Input("Omar");
        page.Find("[data-testid=review-vote-A]").Click();
        page.WaitForAssertion(() => Assert.StartsWith("Preference saved: A wins. Output A was ", Text(page, "review-outcome").Trim(), StringComparison.Ordinal));
        string outcome = Text(page, "review-outcome");
        Assert.Contains("Alpha 8B", outcome, StringComparison.Ordinal);
        Assert.Contains("Beta 4B", outcome, StringComparison.Ordinal);
        Assert.Contains($"Output A was {page.Find("[data-testid=review-output-a] .c-note").TextContent},", outcome, StringComparison.Ordinal);
        Assert.Empty(page.FindAll("[data-testid^=review-vote]"));
        page.WaitForAssertion(() => ctx.JSInterop.VerifyFocusAsyncInvoke()); // the pressed button is gone: focus goes to the bar, where Next comparison is (after the render)
        Assert.Equal(1, Ballots());
        var summaries = new[] { await _store.SummarizeReviewsAsync(a, a.Trials[0], TestContext.Current.CancellationToken), await _store.SummarizeReviewsAsync(b, b.Trials[0], TestContext.Current.CancellationToken) };
        Assert.Equal(1, summaries.Sum(s => s.Wins));
        // The win and loss counts exist in the summary but are not drawn on the review screen (missed.md 25).
        Assert.DoesNotContain("1 win", page.Markup, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("loss", page.Markup, StringComparison.OrdinalIgnoreCase);

        page.Find("[data-testid=review-next]").Click();
        page.WaitForAssertion(() => Assert.Equal(4, page.FindAll("[data-testid^=review-vote]").Count));
        Assert.Equal("model hidden", page.Find("[data-testid=review-output-a] .c-note").TextContent);
        Assert.Equal("", Text(page, "review-outcome").Trim());
        Assert.Equal("Omar", page.Find("[data-testid=review-name]").GetAttribute("value"));
    }

    [Fact]
    public async Task BlindComparison_IsOffWithItsReason_ForAGroupWithOneModel()
    {
        await SaveAsync(Run(Alpha, Landing, [Ok(4096, 1)], minutesAgo: 6));
        await SaveAsync(Run(Alpha, Landing, [Ok(4096, 1)], minutesAgo: 5));
        using var ctx = Context("scenario-reviews");
        var page = ctx.Render<ScenarioReviews>();

        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=review-blind]")));
        var off = page.Find("[data-testid=review-blind]");
        Assert.True(off.HasAttribute("disabled"));
        Assert.Equal("Blind comparison is off: this group has outputs of one model, and it needs two.", Text(page, "review-blind-why").Trim());
        Assert.Equal(page.Find("[data-testid=review-blind-why]").Id, off.GetAttribute("aria-describedby"));
        Assert.Empty(page.FindAll("[data-testid=review-mode]"));
        Assert.Equal(2, page.FindAll("[data-testid=review-output-row]").Count);
    }

    [Fact]
    public async Task ThePreview_IsClosedOnArrival_AndOpensSandboxedWithNoNetwork_AtTheChosenSize()
    {
        var run = await SaveAsync(Run(Alpha, Landing, [Ok(4096, 1, Page)]));
        using var ctx = Context(ObjectLinks.Review(run.Id, 4096, 1));
        var page = ctx.Render<ScenarioReviews>();

        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=out-preview-off]")));
        Assert.Equal("true", page.Find("#tab-out-preview").GetAttribute("aria-selected"));
        Assert.Empty(page.FindAll("iframe"));
        Assert.Contains("The response contains index.html.", Text(page, "out-preview-off"), StringComparison.Ordinal);

        page.FindAll("[data-testid=review-preview-size] button").Single(b => b.TextContent.Trim() == "Desktop 1024 px").Click();
        var frame = page.Find("iframe");
        Assert.Equal("allow-scripts", frame.GetAttribute("sandbox"));
        Assert.Equal("no-referrer", frame.GetAttribute("referrerpolicy"));
        Assert.Contains("connect-src 'none'", frame.GetAttribute("srcdoc"), StringComparison.Ordinal);
        Assert.Contains("Fresh bread", frame.GetAttribute("srcdoc"), StringComparison.Ordinal);
        Assert.Equal("--w:1024px", page.Find(".c-rv-fit").GetAttribute("style"));
        Assert.Contains("1024 × 540 px, scaled to this pane", page.Find("[data-testid=out-preview]").Parent!.TextContent, StringComparison.Ordinal);

        page.FindAll("[data-testid=review-preview-size] button").Single(b => b.TextContent.Trim() == "Off").Click();
        Assert.Empty(page.FindAll("iframe"));
        page.Find("[data-testid=out-preview-open]").Click();
        Assert.Equal("--w:390px", page.Find(".c-rv-fit").GetAttribute("style"));
    }

    [Fact]
    public async Task AnOutputWithImagesOrText_OpensOnTheTabThatShowsIt()
    {
        const string badge = """{"files":[{"name":"badge.png","base64":"iVBORw0KGgo="}]}""";
        var run = await SaveAsync(Run(Alpha, Landing, [Ok(4096, 1, badge), Ok(4096, 2)]));
        using var ctx = Context(ObjectLinks.Review(run.Id, 4096, 1));
        var page = ctx.Render<ScenarioReviews>();

        page.WaitForAssertion(() => Assert.Equal("true", page.Find("#tab-out-images").GetAttribute("aria-selected")));
        Assert.Empty(page.FindAll("#tab-out-preview"));
        Assert.Equal("1", page.Find("[data-testid=out-tabs-tab-out-images-count]").TextContent);
        Assert.Equal("data:image/png;base64,iVBORw0KGgo=", page.Find("img").GetAttribute("src"));
        Assert.Equal("1812", page.Find("[data-testid=out-tabs-tab-out-text-count]").TextContent);
        Assert.Empty(page.FindAll("[data-testid=review-preview-size]"));

        page.FindAll("[data-testid=review-group] button")[0].Click();
        page.WaitForAssertion(() => Assert.Equal("true", page.Find("#tab-out-text").GetAttribute("aria-selected")));
        page.Find("#tab-out-images").Click();
        Assert.Contains("No images in this response.", Text(page, "out-no-images"), StringComparison.Ordinal);
    }

    [Fact]
    public void NothingToReview_SaysWhatMakesATrialReviewable_AndLinksToScenariosAndRunASuite()
    {
        using var ctx = Context("scenario-reviews");
        var page = ctx.Render<ScenarioReviews>();

        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=reviews-nothing]")));
        Assert.Contains("An output is listed here when its scenario has at least one review criterion and its run has finished.", Text(page, "reviews-nothing"), StringComparison.Ordinal);
        Assert.Equal(["scenarios", "benchmark-jobs"], page.FindAll("[data-testid=reviews-nothing] a").Select(a => a.GetAttribute("href")));
        Assert.Empty(page.FindAll("[data-testid=review-mode]"));
    }
}
