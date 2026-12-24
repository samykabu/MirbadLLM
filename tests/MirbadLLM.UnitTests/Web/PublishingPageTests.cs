using System.Net;
using Bunit;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;
using FakeHttpMessageHandler = MirbadLLM.UnitTests.Orchestration.Fakes.FakeHttpMessageHandler;

#pragma warning disable CA1707 // underscore test names

namespace MirbadLLM.UnitTests.Web;

/// <summary>
/// Evaluate › Publishing (option C's "almanac"; changes.md 5.32-5.37, review BT-10): the pairing card in each of its
/// states, Pair again… and Unpair… behind confirmations that name the portal, and the list of what this installation
/// published, from the local ledger. Model Almanac is a fake handler; the page calls it only from a button.
/// </summary>
public sealed class PublishingPageTests : IDisposable
{
    private const string Origin = "https://almanac.test";
    private const string Credential = "Almanac https://almanac.test";
    private const string Invitation = "invitation-0123456789abcdef0123456789abcdef";
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);

    private readonly string _dataDir = Path.Combine(Path.GetTempPath(), "mirbadllm-publishing-" + Guid.NewGuid().ToString("N"));
    private readonly JsonTokenStore _tokens;
    private readonly BenchmarkStore _store;
    private readonly FakeHttpMessageHandler _portal = new();

    public PublishingPageTests()
    {
        var options = Options.Create(new MirbadLLMOptions { DataPath = _dataDir });
        _tokens = new JsonTokenStore(options, new EphemeralDataProtectionProvider(), TimeProvider.System);
        _store = new BenchmarkStore(options);
    }

    private static CancellationToken Ct => Xunit.TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _portal.Dispose();
        _tokens.Dispose();
        if (Directory.Exists(_dataDir))
        {
            Directory.Delete(_dataDir, recursive: true);
        }
    }

    private BunitContext Context(string? origin = Origin, string? configuredToken = null)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["MirbadLLM:Almanac:Origin"] = origin,
            ["MirbadLLM:Almanac:PublisherToken"] = configuredToken,
        }).Build();
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddHttpClient(AlmanacPublisher.ClientName).ConfigurePrimaryHttpMessageHandler(() => _portal);
        ctx.Services.AddSingleton(sp => new AlmanacPublisher(sp.GetRequiredService<IHttpClientFactory>(), configuration, _tokens));
        ctx.Services.AddSingleton(_store);
        ctx.Services.AddSingleton(new Toasts());
        return ctx;
    }

    private static string Text(IRenderedComponent<AlmanacSettings> page, string testId) => page.Find($"[data-testid={testId}]").TextContent.Trim();

    /// <summary>Text with each run of white space as one space, as a reader sees it.</summary>
    private static string Squash(string text) => System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " ");

    private async Task PairedAsync() => await _tokens.AddAsync(Credential, "credential-value", Ct);

    [Fact]
    public void IsARebuiltPage_NamedPublishing()
    {
        using var ctx = Context();
        var page = ctx.Render<AlmanacSettings>();
        page.WaitForAssertion(() => Assert.Equal("Not paired", Text(page, "almanac-paired")), Wait);

        Assert.Equal(["c-ui", "c-page"], page.Find("[data-testid=almanac]").ClassList.ToArray()); // the CPage root
        Assert.Equal("Publishing", page.Find("[data-testid=almanac] h1").TextContent.Trim());
        Assert.Contains("Model Almanac at almanac.test · 0 published · 0 withdrawn", Text(page, "almanac-stamp"), StringComparison.Ordinal);
        Assert.Contains("A run is published only when you press Publish on it and confirm.", Text(page, "almanac-what"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("too-short-0123456789")]
    public void Pair_AnInvitationOutsideTheLengthRule_IsRefusedAtTheField_WithoutCallingModelAlmanac(string code)
    {
        using var ctx = Context();
        var page = ctx.Render<AlmanacSettings>();
        page.WaitForElement("[data-testid=almanac-invitation]", Wait).Input(code);

        page.Find("[data-testid=almanac-pair]").Click();

        page.WaitForAssertion(() => Assert.Equal("Paste the invitation first. It is 32 to 256 characters long.", Text(page, "almanac-invitation-error")), Wait);
        Assert.Equal("true", page.Find("[data-testid=almanac-invitation]").GetAttribute("aria-invalid"));
        Assert.Empty(_portal.Requests);
    }

    [Fact]
    public async Task Pair_ARefusedInvitation_StaysInTheField_AndTheReasonIsPlain()
    {
        _portal.Handler = _ => new HttpResponseMessage(HttpStatusCode.Forbidden);
        using var ctx = Context();
        var page = ctx.Render<AlmanacSettings>();
        page.WaitForElement("[data-testid=almanac-invitation]", Wait).Input(Invitation);

        page.Find("[data-testid=almanac-pair]").Click();

        page.WaitForAssertion(() => Assert.StartsWith("Pairing failed: Model Almanac did not accept this invitation.", Text(page, "almanac-invitation-error"), StringComparison.Ordinal), Wait);
        Assert.Equal(Invitation, page.Find("[data-testid=almanac-invitation]").GetAttribute("value"));
        Assert.Equal("Not paired", Text(page, "almanac-paired"));
        Assert.DoesNotContain(await _tokens.ListAsync(Ct), t => t.Name == Credential);
    }

    [Fact]
    public void Pair_ANetworkFailure_IsAPlainSentence_NeverTheFrameworksText()
    {
        _portal.Handler = _ => throw new HttpRequestException("No such host is known. (almanac.test:443)");
        using var ctx = Context();
        var page = ctx.Render<AlmanacSettings>();
        page.WaitForElement("[data-testid=almanac-invitation]", Wait).Input(Invitation);

        page.Find("[data-testid=almanac-pair]").Click();

        page.WaitForAssertion(() => Assert.Equal("Pairing failed: Model Almanac could not be reached. Check the master's connection to it, then try again.",
            Text(page, "almanac-invitation-error")), Wait);
        Assert.DoesNotContain("No such host", page.Markup, StringComparison.Ordinal);
        Assert.Equal(Invitation, page.Find("[data-testid=almanac-invitation]").GetAttribute("value"));
    }

    [Fact]
    public void Pair_Accepted_ReadsPaired_WithTheSavedTokenNamed()
    {
        using var ctx = Context();
        var page = ctx.Render<AlmanacSettings>();
        page.WaitForElement("[data-testid=almanac-invitation]", Wait).Input(Invitation);

        page.Find("[data-testid=almanac-pair]").Click();

        page.WaitForAssertion(() => Assert.Equal("Paired", Text(page, "almanac-paired")), Wait);
        Assert.Equal("Paired.", Text(page, "almanac-pair-result"));
        Assert.Contains($"saved token \"{Credential}\"", Text(page, "almanac-credential"), StringComparison.Ordinal);
        Assert.Equal("access/tokens", page.Find("[data-testid=almanac-credential] a").GetAttribute("href"));
        Assert.Single(_portal.Requests);
    }

    [Fact]
    public async Task Unpair_AsksFirst_NamingThePortalAndTheToken_AndDeletesOnlyOnConfirm()
    {
        await PairedAsync();
        using var ctx = Context();
        var page = ctx.Render<AlmanacSettings>();
        page.WaitForAssertion(() => Assert.Equal("Paired", Text(page, "almanac-paired")), Wait);

        page.Find("[data-testid=almanac-unpair]").Click();
        var dialog = page.Find("[data-testid=almanac-unpair-dialog]");
        Assert.Equal("true", dialog.GetAttribute("data-open"));
        Assert.Contains("Unpair this installation from almanac.test?", Squash(dialog.TextContent), StringComparison.Ordinal);
        Assert.Contains($"The saved token \"{Credential}\" is deleted", Squash(dialog.TextContent), StringComparison.Ordinal);
        Assert.Contains("stay on Model Almanac", Squash(dialog.TextContent), StringComparison.Ordinal);
        Assert.Single(await _tokens.ListAsync(Ct)); // nothing before the confirmation

        page.Find("[data-testid=almanac-unpair-dialog-cancel]").Click();
        Assert.Single(await _tokens.ListAsync(Ct));

        page.Find("[data-testid=almanac-unpair]").Click();
        page.Find("[data-testid=almanac-unpair-dialog-confirm]").Click();

        page.WaitForAssertion(() => Assert.Equal("Not paired", Text(page, "almanac-paired")), Wait);
        Assert.Empty(await _tokens.ListAsync(Ct));
        Assert.Equal("Unpaired.", Text(page, "almanac-pair-result"));
        Assert.Empty(_portal.Requests);
    }

    [Fact]
    public async Task PairAgain_AsksFirst_WithTheInvitationInTheDialog_AndKeepsTheCredentialWhenRefused()
    {
        await PairedAsync();
        _portal.Handler = _ => new HttpResponseMessage(HttpStatusCode.Gone);
        using var ctx = Context();
        var page = ctx.Render<AlmanacSettings>();
        page.WaitForAssertion(() => Assert.Equal("Paired", Text(page, "almanac-paired")), Wait);

        page.Find("[data-testid=almanac-pair-again]").Click();
        var dialog = page.Find("[data-testid=almanac-pair-again-dialog]");
        Assert.Equal("true", dialog.GetAttribute("data-open"));
        Assert.Contains("Pair again with almanac.test?", Squash(dialog.TextContent), StringComparison.Ordinal);
        Assert.Contains("replaced only after Model Almanac accepts the new invitation", Squash(dialog.TextContent), StringComparison.Ordinal);

        page.Find("[data-testid=almanac-pair-again-dialog-confirm]").Click();
        page.WaitForAssertion(() => Assert.Equal("Paste the invitation first. It is 32 to 256 characters long.",
            page.Find("[data-testid=almanac-pair-again-dialog-refusal] .c-ct").TextContent), Wait);
        Assert.Empty(_portal.Requests);

        page.Find("[data-testid=almanac-invitation-again]").Input(Invitation);
        page.Find("[data-testid=almanac-pair-again-dialog-confirm]").Click();
        page.WaitForAssertion(() => Assert.StartsWith("Pairing failed: Model Almanac did not accept this invitation.",
            page.Find("[data-testid=almanac-pair-again-dialog-refusal] .c-ct").TextContent, StringComparison.Ordinal), Wait);
        Assert.Equal(Invitation, page.Find("[data-testid=almanac-invitation-again]").GetAttribute("value"));
        Assert.Equal("true", page.Find("[data-testid=almanac-pair-again-dialog]").GetAttribute("data-open"));
        var saved = Assert.Single(await _tokens.ListAsync(Ct), t => t.Name == Credential);
        Assert.Equal("credential-value", await _tokens.GetValueAsync(saved.Id, Ct));
    }

    [Fact]
    public async Task ACredentialFromTheConfiguration_HasNoPairAgainOrUnpair_AndTheCardSaysWhy()
    {
        await PairedAsync();
        using var ctx = Context(configuredToken: "from-config");
        var page = ctx.Render<AlmanacSettings>();
        page.WaitForAssertion(() => Assert.Equal("Paired", Text(page, "almanac-paired")), Wait);

        Assert.Equal("publisher token from the master's configuration", Text(page, "almanac-credential"));
        Assert.Contains("cannot be replaced or dropped from this screen", Text(page, "almanac-configured"), StringComparison.Ordinal);
        Assert.Empty(page.FindAll("[data-testid=almanac-pair-again]"));
        Assert.Empty(page.FindAll("[data-testid=almanac-unpair]"));
        Assert.Empty(page.FindAll("[data-testid=almanac-invitation]"));
    }

    [Theory]
    [InlineData(null, "No portal address is configured, so publishing is off", "not set")]
    [InlineData("https://almanac.test/path", "The portal address is not valid, so publishing is off", "not a valid address")]
    public async Task NoPortal_IsItsOwnState_NamingTheSetting_WithPairAndTheRecordActionsOff(string? origin, string title, string portal)
    {
        await _store.RecordPublicationAsync("benchmark\ncoder\n20261201T100000Z", Guid.NewGuid(), DateTimeOffset.UtcNow, Ct);
        using var ctx = Context(origin);
        var page = ctx.Render<AlmanacSettings>();
        page.WaitForAssertion(() => Assert.Equal("No portal", Text(page, "almanac-paired")), Wait);
        page.WaitForElement("[data-testid=almanac-act-why]", Wait); // the ledger is read after the pairing

        Assert.Equal(title, page.Find("[data-testid=almanac-no-portal] .c-ct").TextContent);
        Assert.Contains("MirbadLLM:Almanac:Origin", Text(page, "almanac-no-portal"), StringComparison.Ordinal);
        Assert.Equal(portal, Text(page, "almanac-portal"));
        Assert.Equal("Pair is off: no portal address.", Text(page, "almanac-pair-why"));
        Assert.True(page.Find("[data-testid=almanac-pair]").HasAttribute("disabled"));
        Assert.Equal("Check and Withdraw are off: no portal address.", Text(page, "almanac-act-why"));
        Assert.All(page.FindAll("[data-testid=almanac-ledger] td.c-act button"), b => Assert.True(b.HasAttribute("disabled")));
    }

    [Fact]
    public async Task TheLedger_ListsEveryRecordWithItsRunAndState_AndCallsNothingOnLoad()
    {
        var at = new DateTimeOffset(2026, 12, 2, 10, 5, 0, TimeSpan.Zero);
        var model = new ModelDefinition { Id = "coder", ServedName = "Coder", ModelPath = "Coder", MemoryBudgetGiB = 4 };
        var run = new BenchmarkRun(BenchmarkStore.NewId(at), "coder", BenchmarkOrigin.OnDemand, at, at.AddMinutes(7), model, "h", null, "stopped", Cancelled: false, TuningGoal.InteractiveChat);
        await _store.SaveBenchmarkAsync(run, Ct);
        var published = Guid.NewGuid();
        var withdrawn = Guid.NewGuid();
        var scenario = Guid.NewGuid();
        await _store.RecordPublicationAsync($"benchmark\ncoder\n{run.Id}", published, at.AddMinutes(15), Ct);
        await _store.RecordPublicationAsync("tuning/coder/20261120T090000Z", withdrawn, at.AddDays(-10), Ct);
        await _store.RecordWithdrawalAsync("tuning/coder/20261120T090000Z", withdrawn, at.AddDays(-8), Ct);
        await _store.RecordPublicationAsync($"scenario/{Guid.NewGuid()}/8192/1", scenario, at.AddDays(-1), Ct);
        await PairedAsync();
        using var ctx = Context();
        var page = ctx.Render<AlmanacSettings>();
        page.WaitForAssertion(() => Assert.Equal("3", Text(page, "almanac-ledger-count")), Wait);

        Assert.Contains("2 published · 1 withdrawn", Text(page, "almanac-stamp"), StringComparison.Ordinal);
        var row = page.Find($"[data-testid=almanac-record-{published:N}]");
        Assert.Equal(ObjectLinks.Run("coder", run.Id), row.QuerySelector("a.c-name")!.GetAttribute("href"));
        Assert.Equal("Published", Text(page, $"almanac-state-{published:N}"));
        Assert.Equal($"{Origin}/benchmarks/?result={published:D}", page.Find($"[data-testid=almanac-open-{published:N}]").GetAttribute("href"));
        Assert.Equal("Withdrawn", Text(page, $"almanac-state-{withdrawn:N}"));
        Assert.Contains("no longer saved on this installation", page.Find($"[data-testid=almanac-record-{withdrawn:N}]").TextContent, StringComparison.Ordinal);
        Assert.Contains("public link stopped", page.Find($"[data-testid=almanac-record-{withdrawn:N}]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Scenario answer · 8K·1", page.Find($"[data-testid=almanac-record-{scenario:N}]").TextContent, StringComparison.Ordinal);
        Assert.Empty(_portal.Requests); // nothing is checked or withdrawn on arrival

        page.Find("[data-testid=almanac-filter-withdrawn]").Click();
        page.WaitForAssertion(() =>
        {
            Assert.Equal("true", page.Find("[data-testid=almanac-filter-withdrawn]").GetAttribute("aria-pressed"));
            Assert.Single(page.FindAll("[data-testid=almanac-ledger] tbody tr"));
        }, Wait);
        Assert.NotNull(page.Find($"[data-testid=almanac-record-{withdrawn:N}]"));
    }

    [Fact]
    public async Task Withdraw_AsksFirst_SayingPublishingAgainCanBeRefused_ThenTheRecordReadsWithdrawn()
    {
        var id = Guid.NewGuid();
        await _store.RecordPublicationAsync("tuning/coder/20261120T090000Z", id, DateTimeOffset.UtcNow, Ct);
        await PairedAsync();
        using var ctx = Context();
        var page = ctx.Render<AlmanacSettings>();
        page.WaitForAssertion(() => Assert.Equal("Published", Text(page, $"almanac-state-{id:N}")), Wait);

        page.Find($"[data-testid=almanac-withdraw-{id:N}]").Click();
        // bUnit's Click returns before the press is handled when the renderer's dispatcher is still busy with the page's own work.
        page.WaitForAssertion(() => Assert.Equal("true", page.Find("[data-testid=almanac-withdraw-dialog]").GetAttribute("data-open")), Wait);
        var dialog = page.Find("[data-testid=almanac-withdraw-dialog]");
        Assert.Contains("This snapshot was withdrawn.", Squash(dialog.TextContent), StringComparison.Ordinal);
        Assert.Contains("can refuse to publish a withdrawn run again", Squash(dialog.TextContent), StringComparison.Ordinal);
        Assert.Empty(_portal.Requests);

        page.Find("[data-testid=almanac-withdraw-dialog-confirm]").Click();

        page.WaitForAssertion(() => Assert.Equal("Withdrawn", Text(page, $"almanac-state-{id:N}")), Wait);
        var request = Assert.Single(_portal.Requests);
        Assert.Equal((HttpMethod.Delete, $"/api/benchmarks/{id:D}"), (request.Method, request.RequestUri!.AbsolutePath));
        Assert.False((await _store.PublicationAsync("tuning/coder/20261120T090000Z", Ct))!.Active);
    }

    [Fact]
    public async Task CheckStatus_WhenModelAlmanacDoesNotAnswer_ReadsNotChecked_WithTheReason_AndTheLedgerStays()
    {
        var id = Guid.NewGuid();
        await _store.RecordPublicationAsync("tuning/coder/20261120T090000Z", id, DateTimeOffset.UtcNow, Ct);
        await PairedAsync();
        _portal.Handler = _ => new HttpResponseMessage(HttpStatusCode.BadGateway);
        using var ctx = Context();
        var page = ctx.Render<AlmanacSettings>();
        page.WaitForAssertion(() => Assert.Equal("Published", Text(page, $"almanac-state-{id:N}")), Wait);

        page.Find($"[data-testid=almanac-check-{id:N}]").Click();

        page.WaitForAssertion(() => Assert.Equal("Not checked", Text(page, $"almanac-state-{id:N}")), Wait);
        Assert.Contains(PublicationWords.Reason(PublicationState.NotChecked)!, page.Find($"[data-testid=almanac-record-{id:N}]").TextContent, StringComparison.Ordinal);
        Assert.True((await _store.PublicationAsync("tuning/coder/20261120T090000Z", Ct))!.Active);
        Assert.Equal(HttpMethod.Get, Assert.Single(_portal.Requests).Method);
    }

    [Fact]
    public async Task NotPaired_CheckAndWithdrawAreOff_WithTheReason()
    {
        var id = Guid.NewGuid();
        await _store.RecordPublicationAsync("tuning/coder/20261120T090000Z", id, DateTimeOffset.UtcNow, Ct);
        using var ctx = Context();
        var page = ctx.Render<AlmanacSettings>();
        page.WaitForAssertion(() => Assert.Equal("Check and Withdraw are off: no publisher credential.", Text(page, "almanac-act-why")), Wait);
        Assert.Equal("Not paired", Text(page, "almanac-paired"));
        var buttons = page.FindAll($"[data-testid=almanac-record-{id:N}] button");
        Assert.Equal(2, buttons.Count);
        Assert.All(buttons, b => Assert.Equal("almanac-act-why", b.GetAttribute("aria-describedby")));
        Assert.Empty(page.FindAll($"[data-testid=almanac-withdraw-{id:N}]"));
    }

    [Fact]
    public void NothingPublished_IsTheEmptyState_WithItsNextStep()
    {
        using var ctx = Context();
        var page = ctx.Render<AlmanacSettings>();
        page.WaitForElement("[data-testid=almanac-ledger-empty]", Wait);

        Assert.Equal("Nothing published yet", page.Find("[data-testid=almanac-ledger-empty] h3").TextContent);
        Assert.Equal("benchmark-history", page.Find("[data-testid=almanac-ledger-empty] a").GetAttribute("href"));
    }
}
