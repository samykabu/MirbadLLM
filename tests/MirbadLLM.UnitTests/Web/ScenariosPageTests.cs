using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;
using TestContext = Xunit.TestContext;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names

/// <summary>
/// Scenarios in option C (changes.md 5.9 to 5.16, review BT-09, SD-01): a list beside the editor, numbered revisions
/// naming the jobs that ran them, unsaved edits protected (another scenario, a revision, a new form, the example, leaving
/// the page), Archive… and the example ask first, Save says why it is off and prints its outcome in the save bar, a
/// refused save marks its field in plain words, limits at their fields, input files read in words.
/// </summary>
public sealed class ScenariosPageTests : IDisposable
{
    private readonly string _dataPath = Path.Combine(Path.GetTempPath(), "mirbadllm-scenarios-" + Guid.NewGuid().ToString("N"));
    private readonly BenchmarkStore _store;
    private readonly Toasts _toasts = new();

    public ScenariosPageTests() => _store = new BenchmarkStore(Options.Create(new MirbadLLMOptions { DataPath = _dataPath }));

    public void Dispose()
    {
        if (Directory.Exists(_dataPath))
        {
            Directory.Delete(_dataPath, recursive: true);
        }
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly ReviewCriterion Layout = new("Layout", "Broken", "Fine", "Clear");

    // Two scenarios: "Bakery" with two revisions (the second has a criterion) run by one job, then "Badge" saved last.
    private async Task<(ScenarioRevision Bakery1, ScenarioRevision Bakery2, ScenarioRevision Badge, ScenarioJob Job)> SeedAsync()
    {
        var b1 = await _store.SaveReviewedRevisionAsync(null, "Bakery", "A landing page", "Build a page", null, null, null, null, Ct);
        await Task.Delay(5, Ct);
        var b2 = await _store.SaveReviewedRevisionAsync(b1.Id, "Bakery", "A landing page", "Build a page with a menu", null, null, null, [Layout], Ct);
        await Task.Delay(5, Ct);
        var badge = await _store.SaveReviewedRevisionAsync(null, "Badge", "A badge", "Draw a badge", null, "{\"size\":96}", null, null, Ct);
        var job = new ScenarioJob(Guid.NewGuid(), new ScenarioPlan([b2.Revision], ["qwen"], [4096], 1, PresetProtocol: false),
            [], new DateTimeOffset(2026, 12, 9, 10, 0, 0, TimeSpan.Zero), "Completed");
        await _store.SaveScenarioJobAsync(job);
        return (b1, b2, badge, job);
    }

    private BunitContext Context()
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(_store);
        ctx.Services.AddSingleton(_toasts);
        return ctx;
    }

    // The interactions below are awaited (ClickAsync, InputAsync): right after the load the renderer can still be busy,
    // and a plain Click() then returns before the posted event has run.
    private static IRenderedComponent<Scenarios> Render(BunitContext ctx)
    {
        var page = ctx.Render<Scenarios>();
        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll("[data-testid=scenario-id], [data-testid=scenarios-empty]")), TimeSpan.FromSeconds(5));
        return page;
    }

    private static string Text(IRenderedComponent<Scenarios> page, string testId) => page.Find($"[data-testid={testId}]").TextContent;

    private static bool IsOpen(IRenderedComponent<Scenarios> page, string dialog) =>
        page.Find($"[data-testid={dialog}]").GetAttribute("data-open") == "true";

    [Fact]
    public async Task IsARebuiltPage_ListingScenariosLastSavedFirst_AndOpeningTheNewest_WithNothingSavedOnLoad()
    {
        await SeedAsync();
        using var ctx = Context();
        var page = Render(ctx);

        Assert.Equal(["c-ui", "c-page"], page.Find("[data-testid=scenarios]").ClassList.ToArray()); // the CPage root
        Assert.Equal("Scenarios", page.Find("[data-testid=page-title]").TextContent);
        Assert.Equal("2 scenarios · 3 revisions", Text(page, "scenarios-stamp"));
        var rows = page.FindAll(".c-sc-list button");
        Assert.StartsWith("Badge", rows[0].TextContent, StringComparison.Ordinal);
        Assert.Contains("1 revision · fields · never run", rows[0].TextContent, StringComparison.Ordinal);
        Assert.Contains("2 revisions · 1 criterion · last run 9 Dec", rows[1].TextContent, StringComparison.Ordinal);
        Assert.Equal("true", rows[0].GetAttribute("aria-current"));
        Assert.Equal("Badge", Text(page, "scenario-name"));
        Assert.Empty(page.FindAll("[data-testid=scenario-savebar]")); // a clean form has no save bar
        Assert.Equal(3, (await _store.ScenarioRevisionsAsync(Ct)).Count);
    }

    [Fact]
    public async Task RevisionsAreNumbered_AndEachNamesTheJobsThatRanIt()
    {
        var (b1, _, _, job) = await SeedAsync();
        using var ctx = Context();
        var page = Render(ctx);

        await page.FindAll(".c-sc-list button")[1].ClickAsync(new MouseEventArgs());
        Assert.Equal("Bakery", Text(page, "scenario-name"));
        Assert.StartsWith("revision 2 · ", Text(page, "scenario-id"), StringComparison.Ordinal);
        Assert.Contains("c-sel", page.Find("[data-testid=revision-row-2]").ClassName, StringComparison.Ordinal);
        var link = page.Find("[data-testid=revision-jobs-2] a");
        Assert.Equal(ObjectLinks.Job(job.Id), link.GetAttribute("href"));
        Assert.Equal(UiFormat.ShortDate(job.StartedAt), link.TextContent);
        Assert.Equal("not run", Text(page, "revision-jobs-1").Trim());

        await page.Find("[data-testid=revision-open-1]").ClickAsync(new MouseEventArgs()); // the form is clean: it opens at once
        Assert.StartsWith("revision 1 · " + b1.Revision.ToString("N")[..8], Text(page, "scenario-id"), StringComparison.Ordinal);
        Assert.Equal("Build a page", page.Find("[data-testid=scenario-prompt]").GetAttribute("value"));
        Assert.Equal("0", page.Find("[data-testid=rubric-count]").TextContent[..1]);
    }

    [Fact]
    public async Task UnsavedEdits_AskBeforeAnotherScenarioOpens_StayKeepsThem_DiscardOpensTheOther()
    {
        await SeedAsync();
        using var ctx = Context();
        var page = Render(ctx);

        await page.Find("[data-testid=scenario-prompt]").InputAsync(new ChangeEventArgs { Value = "Draw a round badge" });
        Assert.Equal("Unsaved changes", Text(page, "scenario-state").Trim());
        Assert.Contains("1 unsaved change: Test prompt. Saving adds revision 2.", Text(page, "scenario-changes"), StringComparison.Ordinal);

        await page.FindAll(".c-sc-list button")[1].ClickAsync(new MouseEventArgs());
        Assert.True(IsOpen(page, "scenario-leave-dialog"));
        Assert.Contains("Changed since revision 1: Test prompt.", Text(page, "scenario-leave-dialog"), StringComparison.Ordinal);
        await page.Find("[data-testid=scenario-leave-dialog-cancel]").ClickAsync(new MouseEventArgs());
        Assert.Equal("Badge", Text(page, "scenario-name"));
        Assert.Equal("Draw a round badge", page.Find("[data-testid=scenario-prompt]").GetAttribute("value"));

        await page.Find("[data-testid=scenario-new]").ClickAsync(new MouseEventArgs());
        Assert.True(IsOpen(page, "scenario-leave-dialog"));
        await page.Find("[data-testid=scenario-leave-dialog-confirm]").ClickAsync(new MouseEventArgs());
        Assert.Equal("New scenario", Text(page, "scenario-name"));
        Assert.Equal("", page.Find("[data-testid=scenario-prompt]").GetAttribute("value") ?? "");
        Assert.Single(await _store.ScenarioRevisionsAsync(Ct), r => r.Title == "Badge"); // nothing was saved
    }

    [Fact]
    public async Task LeavingThePage_WithUnsavedEdits_IsHeldUntilDiscardAndLeave()
    {
        await SeedAsync();
        using var ctx = Context();
        var page = Render(ctx);
        var nav = ctx.Services.GetRequiredService<NavigationManager>();
        string here = nav.Uri;
        Assert.Equal("clean", page.Find("[data-leave-guard]").GetAttribute("data-leave-guard")); // a clean form holds nothing

        await page.Find("[data-testid=scenario-title]").InputAsync(new ChangeEventArgs { Value = "Badge, round" });
        Assert.Equal("dirty", page.Find("[data-leave-guard]").GetAttribute("data-leave-guard")); // shell.js holds Back, Forward and the bars' links
        await page.InvokeAsync(() => nav.NavigateTo("reviews"));
        Assert.Equal(here, nav.Uri);
        Assert.True(IsOpen(page, "scenario-leave-dialog"));
        Assert.Equal("Discard and leave", Text(page, "scenario-leave-dialog-confirm").Trim());

        await page.Find("[data-testid=scenario-leave-dialog-confirm]").ClickAsync(new MouseEventArgs());
        Assert.EndsWith("/reviews", nav.Uri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task BackOrForward_WithUnsavedEdits_AsksThePagesQuestion_StayKeepsTheForm_DiscardTakesTheStep()
    {
        await SeedAsync();
        using var ctx = Context();
        var go = ctx.JSInterop.SetupVoid("mirbadllmLeave.go");
        go.SetVoidResult();
        var page = Render(ctx);
        var nav = ctx.Services.GetRequiredService<NavigationManager>();
        string here = nav.Uri;
        await page.Find("[data-testid=scenario-prompt]").InputAsync(new ChangeEventArgs { Value = "Draw a round badge" });

        // shell.js caught the step, put the address back and pressed the guard's button.
        await page.Find("[data-testid=leave-guard-ask]").ClickAsync(new MouseEventArgs());
        Assert.True(IsOpen(page, "scenario-leave-dialog"));
        Assert.Equal("Discard and leave", Text(page, "scenario-leave-dialog-confirm").Trim());
        Assert.Contains("Changed since revision 1: Test prompt.", Text(page, "scenario-leave-dialog"), StringComparison.Ordinal);
        Assert.Contains("Leaving the page drops them.", Text(page, "scenario-leave-dialog"), StringComparison.Ordinal);

        await page.Find("[data-testid=scenario-leave-dialog-cancel]").ClickAsync(new MouseEventArgs());
        Assert.False(IsOpen(page, "scenario-leave-dialog"));
        Assert.Equal("Draw a round badge", page.Find("[data-testid=scenario-prompt]").GetAttribute("value"));
        Assert.Equal("dirty", page.Find("[data-leave-guard]").GetAttribute("data-leave-guard"));
        Assert.Empty(go.Invocations);

        await page.Find("[data-testid=leave-guard-ask]").ClickAsync(new MouseEventArgs());
        await page.Find("[data-testid=scenario-leave-dialog-confirm]").ClickAsync(new MouseEventArgs());
        Assert.Single(go.Invocations); // the same step again, once
        Assert.Equal(here, nav.Uri); // the history step is the browser's; the page made no navigation of its own
        Assert.Equal("clean", page.Find("[data-leave-guard]").GetAttribute("data-leave-guard"));
        Assert.Empty(_toasts.Entries); // leaving says nothing: the next page shows
        Assert.Single(await _store.ScenarioRevisionsAsync(Ct), r => r.Title == "Badge"); // nothing was saved
    }

    [Fact]
    public async Task Archive_AsksFirst_NamesEveryRevisionAndWhatStays_AndOnlyTheConfirmArchives()
    {
        await SeedAsync();
        using var ctx = Context();
        var page = Render(ctx);
        await page.FindAll(".c-sc-list button")[1].ClickAsync(new MouseEventArgs()); // Bakery, 2 revisions, 1 job

        await page.Find("[data-testid=scenario-archive]").ClickAsync(new MouseEventArgs());
        Assert.True(IsOpen(page, "scenario-archive-dialog"));
        string body = Text(page, "scenario-archive-dialog");
        Assert.Contains("Archive \"Bakery\" with all 2 revisions?", body, StringComparison.Ordinal);
        Assert.Contains("revisions 1 and 2, the one open now included", body, StringComparison.Ordinal);
        Assert.Contains("moves to Archived and cannot run until you unarchive it", body, StringComparison.Ordinal);
        Assert.Contains("The job that used it keeps its prompt, outputs, scores and reviews.", body, StringComparison.Ordinal);
        Assert.Contains("A saved suite that contains it cannot run while it is archived.", body, StringComparison.Ordinal);
        Assert.Contains("Unarchive, under Archived in the list.", body, StringComparison.Ordinal);
        Assert.Equal("Archive all 2 revisions", Text(page, "scenario-archive-dialog-confirm").Trim());

        await page.Find("[data-testid=scenario-archive-dialog-cancel]").ClickAsync(new MouseEventArgs());
        Assert.Equal(3, (await _store.ScenarioRevisionsAsync(Ct)).Count);

        await page.Find("[data-testid=scenario-archive]").ClickAsync(new MouseEventArgs());
        await page.Find("[data-testid=scenario-archive-dialog-confirm]").ClickAsync(new MouseEventArgs());
        page.WaitForAssertion(() => Assert.Equal("Badge", Text(page, "scenario-name")));
        Assert.DoesNotContain(await _store.ScenarioRevisionsAsync(Ct), r => r.Title == "Bakery");
        Assert.Single(page.FindAll(".c-sc-list button"));

        // Under Archived it is read only and cannot run; Unarchive brings it back.
        await page.Find("[data-testid=scenarios-archived]").ClickAsync(new MouseEventArgs());
        Assert.Equal("Bakery", Text(page, "scenario-name"));
        Assert.NotNull(page.Find("[data-testid=scenario-archived]"));
        Assert.Empty(page.FindAll("[data-testid=scenario-run]"));
        await page.Find("[data-testid=scenario-unarchive]").ClickAsync(new MouseEventArgs());
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".c-sc-list button").Count));
        Assert.Equal("Bakery", Text(page, "scenario-name"));
        Assert.Empty(page.FindAll("[data-testid=scenarios-archived]")); // nothing is archived any more
        Assert.Equal(3, (await _store.ScenarioRevisionsAsync(Ct)).Count);
    }

    [Fact]
    public async Task TheExample_AsksFirst_AndStartsANewScenarioWithFilesFieldsAndCriteriaEmpty()
    {
        await SeedAsync();
        using var ctx = Context();
        var page = Render(ctx);
        await page.FindAll(".c-sc-list button")[1].ClickAsync(new MouseEventArgs()); // Bakery r2 has a criterion
        await page.Find("[data-testid=scenario-new]").ClickAsync(new MouseEventArgs());

        await page.Find("[data-testid=scenario-example]").ClickAsync(new MouseEventArgs());
        Assert.True(IsOpen(page, "scenario-example-dialog"));
        Assert.Contains("Input files, expected fields and review criteria start empty", Text(page, "scenario-example-dialog"), StringComparison.Ordinal);
        Assert.Equal("", page.Find("[data-testid=scenario-title]").GetAttribute("value") ?? "");

        await page.Find("[data-testid=scenario-example-dialog-confirm]").ClickAsync(new MouseEventArgs());
        Assert.Equal("New scenario", Text(page, "scenario-name"));
        Assert.Equal("Extract invoice totals", page.Find("[data-testid=scenario-title]").GetAttribute("value"));
        Assert.Equal("0 of 8", Text(page, "rubric-count"));
        Assert.Equal("0 of 4", Text(page, "inputs-count"));
        Assert.Equal(3, (await _store.ScenarioRevisionsAsync(Ct)).Count);
    }

    [Fact]
    public async Task FirstUse_SaysWhatAScenarioIs_AndOffersANewOneAndTheExample()
    {
        using var ctx = Context();
        var page = Render(ctx);

        string empty = Text(page, "scenarios-empty");
        Assert.Contains("No scenario yet", empty, StringComparison.Ordinal);
        Assert.Contains("A scenario is a repeatable test", empty, StringComparison.Ordinal);
        Assert.Equal("dialog", page.Find("[data-testid=scenarios-first-example]").GetAttribute("aria-haspopup"));

        await page.Find("[data-testid=scenarios-first-new]").ClickAsync(new MouseEventArgs());
        Assert.Equal("New scenario", Text(page, "scenario-name"));
        Assert.Contains("No saved scenario yet.", Text(page, "scenario-list"), StringComparison.Ordinal);
        Assert.Empty(await _store.ScenarioRevisionsAsync(Ct));
    }

    [Fact]
    public async Task ABlankNewForm_HasSaveOff_WithItsReason()
    {
        await SeedAsync();
        using var ctx = Context();
        var page = Render(ctx);
        await page.Find("[data-testid=scenario-new]").ClickAsync(new MouseEventArgs());

        var save = page.Find("[data-testid=scenario-save]");
        Assert.True(save.HasAttribute("disabled"));
        Assert.Equal("Save as revision 1", save.TextContent.Trim());
        Assert.Equal("Save is off until the brief is filled in: a title, a description and a test prompt.", Text(page, "scenario-save-why"));
    }

    [Fact]
    public async Task ARefusedSave_MarksTheEmptyField_InPlainWords_AndKeepsTheChanges()
    {
        await SeedAsync();
        using var ctx = Context();
        var page = Render(ctx);

        await page.Find("[data-testid=scenario-title]").InputAsync(new ChangeEventArgs { Value = "" });
        await page.Find("[data-testid=scenario-expected-json]").InputAsync(new ChangeEventArgs { Value = "{\"size\":96,}" });
        await page.Find("[data-testid=scenario-save]").ClickAsync(new MouseEventArgs());

        Assert.Equal("Enter a title. It names the scenario in suites, jobs and reviews.", Text(page, "scenario-title-error"));
        Assert.Contains("c-is-invalid", page.Find("[data-testid=scenario-title]").ClassName, StringComparison.Ordinal);
        Assert.Equal("sc-title-err", page.Find("[data-testid=scenario-title]").GetAttribute("aria-describedby"));
        Assert.StartsWith("Not a JSON object", Text(page, "scenario-expected-error"), StringComparison.Ordinal);
        Assert.Contains("Not saved: 2 fields need a fix. Title, Expected answer fields. Your changes are kept.", Text(page, "scenario-save-result"), StringComparison.Ordinal);
        Assert.Single(await _store.ScenarioRevisionsAsync(Ct), r => r.Title == "Badge");

        await page.Find("[data-testid=scenario-title]").InputAsync(new ChangeEventArgs { Value = "Badge" });
        Assert.Empty(page.FindAll("[data-testid=scenario-title-error]"));
    }

    [Fact]
    public async Task Save_AddsARevision_AndPrintsTheOutcomeInTheSaveBar_OnTheSameScenario()
    {
        var (_, _, badge, _) = await SeedAsync();
        using var ctx = Context();
        var page = Render(ctx);

        await page.Find("[data-testid=scenario-prompt]").InputAsync(new ChangeEventArgs { Value = "Draw a round badge" });
        await page.Find("[data-testid=scenario-save]").ClickAsync(new MouseEventArgs());

        page.WaitForAssertion(() => Assert.Contains("Revision 2 saved at ", Text(page, "scenario-save-result"), StringComparison.Ordinal));
        Assert.Contains("Jobs that already ran keep revision 1.", Text(page, "scenario-save-result"), StringComparison.Ordinal);
        Assert.Equal("Badge", Text(page, "scenario-name"));
        Assert.StartsWith("revision 2 · ", Text(page, "scenario-id"), StringComparison.Ordinal);
        Assert.Equal("benchmark-jobs", page.Find("[data-testid=scenario-run-after-save]").GetAttribute("href"));
        var revisions = (await _store.ScenarioRevisionsAsync(Ct)).Where(r => r.Id == badge.Id).ToList();
        Assert.Equal(2, revisions.Count);
        Assert.Contains(revisions, r => r.Prompt == "Draw a round badge");
    }

    [Fact]
    public async Task APickedFile_TurnsSaveOffWithTheReason_AndAddingItListsItInWords()
    {
        await SeedAsync();
        using var ctx = Context();
        var page = Render(ctx);
        byte[] png = [137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 0];

        page.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary(png, "badge-ref.png"));
        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid=input-picked]")));
        Assert.Equal("Save is off while a picked file is not added. Add badge-ref.png under Input files, or clear it.", Text(page, "scenario-save-why"));

        await page.Find("[data-testid=input-add]").ClickAsync(new MouseEventArgs());
        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid='input-row-badge-ref.png']")));
        var cells = page.FindAll("[data-testid='input-row-badge-ref.png'] td");
        Assert.Equal("Image", cells[1].TextContent);
        Assert.Equal("whole file", cells[2].TextContent);
        Assert.Equal("1 of 4", Text(page, "inputs-count"));
        Assert.Empty(page.FindAll("[data-testid=scenario-save-why]"));
    }

    [Fact]
    public void TheRubric_CountsToEight_AddIsOffAtEightWithTheReason_AndThePresetOnlyOnAnEmptyList()
    {
        using var ctx = Context();
        var empty = ctx.Render<ScenarioRubric>(p => p.Add(c => c.Value, []));
        Assert.Equal("0 of 8", empty.Find("[data-testid=rubric-count]").TextContent);
        Assert.NotNull(empty.Find("[data-testid=rubric-preset]"));
        Assert.NotNull(empty.Find("[data-testid=rubric-empty]"));

        var full = ctx.Render<ScenarioRubric>(p => p.Add(c => c.Value, [.. Enumerable.Range(1, 8).Select(i => Layout with { Name = $"C{i}" })]));
        Assert.Equal("8 of 8", full.Find("[data-testid=rubric-count]").TextContent);
        Assert.True(full.Find("[data-testid=rubric-add]").HasAttribute("disabled"));
        Assert.Equal("8 of 8: remove one to add another.", full.Find("[data-testid=rubric-add-why]").TextContent);
        Assert.Empty(full.FindAll("[data-testid=rubric-preset]"));
        Assert.Equal("Remove criterion 1: C1", full.Find("[data-testid=rubric-remove-1]").GetAttribute("aria-label"));
    }

    [Theory]
    [InlineData("pdf-text", "Document text")]
    [InlineData("pdf-image", "Rendered image (vision models)")]
    [InlineData("worksheet", "Worksheet")]
    [InlineData("document", "Document")]
    [InlineData("image", "Image")]
    public void InputModes_AreWords(string mode, string words) => Assert.Equal(words, Scenarios.ReadAs(mode));

    [Fact]
    public void TheFieldChecks_SayWhatIsWrong_InPlainWords()
    {
        Assert.Null(Scenarios.ExpectedProblem(""));
        Assert.Null(Scenarios.ExpectedProblem("{\"invoice\":\"A17\",\"total\":120.50}"));
        Assert.StartsWith("Not a JSON object: the text is not valid JSON.", Scenarios.ExpectedProblem("{\"a\":1,}"), StringComparison.Ordinal);
        Assert.StartsWith("Not a JSON object: write the fields inside braces.", Scenarios.ExpectedProblem("[1]"), StringComparison.Ordinal);
        Assert.Equal("Give 1 to 32 named fields; this object has 0.", Scenarios.ExpectedProblem("{}"));
        Assert.Equal("A field name appears twice. Each field needs its own name.", Scenarios.ExpectedProblem("{\"a\":1,\"a\":2}"));
        Assert.Equal("Each field needs a name of 1 to 80 characters.", Scenarios.ExpectedProblem($"{{\"{new string('k', 81)}\":1}}"));

        Assert.Equal("Criterion 1 needs a name.", Scenarios.RubricProblem([Layout with { Name = " " }]));
        Assert.Equal("Criterion Layout needs all three descriptions: 1, 3 and 5.", Scenarios.RubricProblem([Layout with { Middle = "" }]));
        Assert.Equal("Two criteria are named Layout. Each criterion needs its own name.", Scenarios.RubricProblem([Layout, Layout with { Name = "layout " }]));
        Assert.Null(Scenarios.RubricProblem([Layout]));

        Assert.Equal(["title", "description", "prompt"], Scenarios.Problems("", " ", "", null, []).Keys);
    }

    [Fact]
    public async Task ThePrintedLimits_AreTheStoresLimits()
    {
        Task Save(string title = "t", string description = "d", string prompt = "p", string? expected = null, IReadOnlyList<ReviewCriterion>? rubric = null) =>
            _store.SaveReviewedRevisionAsync(null, title, description, prompt, null, expected, null, rubric, Ct);

        await Save(title: new string('t', Scenarios.TitleMax), description: new string('d', Scenarios.DescriptionMax), prompt: new string('p', Scenarios.PromptMax));
        await Assert.ThrowsAsync<ArgumentException>(() => Save(title: new string('t', Scenarios.TitleMax + 1)));
        await Assert.ThrowsAsync<ArgumentException>(() => Save(description: new string('d', Scenarios.DescriptionMax + 1)));
        await Assert.ThrowsAsync<ArgumentException>(() => Save(prompt: new string('p', Scenarios.PromptMax + 1)));

        string Fields(int n) => "{" + string.Join(",", Enumerable.Range(1, n).Select(i => $"\"f{i}\":{i}")) + "}";
        await Save(expected: Fields(Scenarios.ExpectedFieldsMax));
        await Assert.ThrowsAsync<ArgumentException>(() => Save(expected: Fields(Scenarios.ExpectedFieldsMax + 1)));
        await Assert.ThrowsAsync<ArgumentException>(() => Save(expected: $"{{\"{new string('k', Scenarios.ExpectedNameMax + 1)}\":1}}"));
        await Assert.ThrowsAsync<ArgumentException>(() => Save(expected: $"{{\"k\":\"{new string('v', Scenarios.ExpectedMax)}\"}}"));

        await Save(rubric: [.. Enumerable.Range(1, ScenarioRubric.Max).Select(i => Layout with { Name = $"C{i}" })]);
        await Assert.ThrowsAsync<ArgumentException>(() => Save(rubric: [.. Enumerable.Range(1, ScenarioRubric.Max + 1).Select(i => Layout with { Name = $"C{i}" })]));
        await Assert.ThrowsAsync<ArgumentException>(() => Save(rubric: [Layout with { Name = new string('n', ScenarioRubric.NameMax + 1) }]));
        await Assert.ThrowsAsync<ArgumentException>(() => Save(rubric: [Layout with { High = new string('h', ScenarioRubric.TextMax + 1) }]));

        var five = Enumerable.Range(1, Scenarios.MaxInputs + 1).Select(i => new ScenarioInput(Guid.NewGuid(), $"f{i}.png", "image", "")).ToArray();
        await Assert.ThrowsAsync<ArgumentException>(() => _store.SaveReviewedRevisionAsync(null, "t", "d", "p", five, null, null, null, Ct));
    }

    [Fact]
    public void AddingAFile_SaysTheRefusalInPlainWords_NeverTheFrameworksText()
    {
        Assert.Equal("x.png was not added: a file with that name is already in the form. Input files need distinct names.",
            Scenarios.AddPrecheck("x.png", 10, [new(Guid.NewGuid(), "X.PNG", "image", "")]));
        Assert.Equal("big.pdf was not added: it is 5.0 MiB, and a file can be up to 4 MiB.", Scenarios.AddPrecheck("big.pdf", 5 * 1024 * 1024, []));
        Assert.StartsWith("e.png was not added: a scenario has up to 4 input files.",
            Scenarios.AddPrecheck("e.png", 10, [.. Enumerable.Range(1, 4).Select(i => new ScenarioInput(Guid.NewGuid(), $"{i}.png", "image", ""))]), StringComparison.Ordinal);
        Assert.Null(Scenarios.AddPrecheck("ok.png", 10, []));

        var product = Assert.ThrowsAny<ArgumentException>(() => ScenarioInputs.PrepareAsync("a.png", [1, 2, 3], "image", "", Ct).GetAwaiter().GetResult());
        Assert.Equal("Choose a PNG, JPEG or WebP image.", Scenarios.AddProblem(product));
        var framework = Assert.ThrowsAny<InvalidDataException>(() => ScenarioInputs.PrepareAsync("a.docx", [1, 2, 3], "document", "", Ct).GetAwaiter().GetResult());
        Assert.Equal("the file could not be read. Check that it is a valid PNG, JPEG, WebP, PDF, DOCX or XLSX file.", Scenarios.AddProblem(framework));
        Assert.Equal("the browser could not send the file. Pick it again.", Scenarios.AddProblem(new Microsoft.JSInterop.JSException("lost")));
    }
}
