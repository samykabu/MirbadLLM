using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Agents;
using MirbadLLM.Orchestration.Multinode;
using MirbadLLM.Orchestration.Recovery;
using MirbadLLM.UnitTests.Downloads.Fakes;
using MirbadLLM.UnitTests.Recovery;
using FakeApiKeyStore = MirbadLLM.UnitTests.Router.Fakes.FakeApiKeyStore;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;

#pragma warning disable CA1707 // underscore test names

namespace MirbadLLM.UnitTests.Web;

/// <summary>Access › Tokens (option C, changes.md 7.37-7.42): saving a token by name from the Add/Edit dialog, never
/// rendering a saved value, what uses each token, a refused save that keeps what was typed, focus back on the row, and the
/// token picker's link.</summary>
public sealed class TokensPageTests : IDisposable
{
    private const string Value = "hf_pageTokenSecret0123456789abcd";

    private readonly string _dataDir = Path.Combine(Path.GetTempPath(), "mirbadllm-tests-" + Guid.NewGuid().ToString("N"));
    private readonly JsonTokenStore _store;

    public TokensPageTests() =>
        _store = new JsonTokenStore(Options.Create(new MirbadLLMOptions { DataPath = _dataDir }), new EphemeralDataProtectionProvider(), TimeProvider.System);

    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);

    private static CancellationToken Ct => Xunit.TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _store.Dispose();
        if (Directory.Exists(_dataDir))
        {
            Directory.Delete(_dataDir, recursive: true);
        }
    }

    private BunitContext Context(params ModelDefinition[] models)
    {
        var ctx = new BunitContext();
        ctx.Services.AddSingleton<ITokenStore>(_store);
        ctx.Services.AddSingleton<IModelRegistry>(new FakeModelRegistry(models));
        ctx.Services.AddScoped<Toasts>();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        return ctx;
    }

    private static ModelDefinition Gated(string id, string tokenName) => new()
    {
        Id = id,
        ServedName = id,
        ModelPath = "repo/model",
        Runtime = RuntimeKind.Sglang,
        MemoryBudgetGiB = 16,
        Container = new ContainerRuntimeSettings { Image = "lmsysorg/sglang:latest", SecretEnv = new Dictionary<string, string> { ["HF_TOKEN"] = tokenName } },
    };

    // The element that was focused last: bUnit records FocusAsync with the element's reference id, which the element
    // carries as "blazor:elementreference" when it is first rendered (read it then: a later render leaves it empty).
    private static void AssertFocused(BunitContext ctx, IRenderedComponent<Tokens> cut, string referenceId) =>
        cut.WaitForAssertion(() =>
        {
            var focus = ctx.JSInterop.Invocations.LastOrDefault(i => i.Identifier.EndsWith("focus", StringComparison.Ordinal));
            Assert.NotNull(focus.Identifier);
            Assert.False(string.IsNullOrEmpty(referenceId));
            Assert.Equal(referenceId, Assert.IsType<ElementReference>(focus.Arguments[0]).Id);
        }, Wait);

    private static string ReferenceOf(IRenderedComponent<Tokens> cut, string testId) =>
        cut.Find($"[data-testid={testId}]").GetAttribute("blazor:elementreference") ?? "";

    [Fact]
    public async Task Save_ListsTheTokenByNameWithItsHint_NeverRendersTheValue_AndFocusLandsOnTheNewRow()
    {
        using var ctx = Context();
        var cut = ctx.Render<Tokens>();
        cut.WaitForElement("[data-testid=tokens-empty]", Wait);
        Assert.Equal("none saved", cut.Find("[data-testid=tokens-stamp]").TextContent);

        cut.Find("[data-testid=add-token]").Click();
        Assert.Equal("true", cut.Find("[data-testid=token-dialog]").GetAttribute("data-open"));
        cut.Find("[data-testid=field-token-name]").Input("hf-personal");
        cut.Find("[data-testid=field-token-value]").Input(Value);
        cut.Find("[data-testid=token-form]").Submit();

        var saved = Assert.Single(await _store.ListAsync(Ct));
        var row = cut.WaitForElement($"[data-testid=token-row-{saved.Id}]", Wait);
        Assert.Contains("hf-personal", row.TextContent, StringComparison.Ordinal);
        Assert.Contains("…abcd", row.TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain(Value, cut.Markup, StringComparison.Ordinal);
        Assert.Equal("false", cut.Find("[data-testid=token-dialog]").GetAttribute("data-open"));
        Assert.Equal("1 saved · times in UTC", cut.Find("[data-testid=tokens-stamp]").TextContent);
        Assert.Equal("Token hf-personal saved (…abcd). It is in the list and in every token picker.",
            Assert.Single(ctx.Services.GetRequiredService<Toasts>().Entries).Outcome.Text);
        AssertFocused(ctx, cut, ReferenceOf(cut, $"edit-token-{saved.Id}"));
    }

    [Fact]
    public async Task ThePageIsRebuilt_WithItsOwnTitle_UpdatedInUtc_AndNoAccessTabs()
    {
        var saved = await _store.AddAsync("hf", Value, Ct);
        using var ctx = Context();

        var cut = ctx.Render<Tokens>();

        Assert.NotNull(cut.Find(".c-ui.c-page[data-testid=tokens-page]"));
        Assert.Equal("Tokens", cut.Find("[data-testid=page-title]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=access-tabs]"));
        Assert.Equal(["Name", "Token", "Used by", "Updated UTC", "Actions"], cut.FindAll("[data-testid=tokens-table] thead th").Select(h => h.TextContent.Trim()));
        Assert.Contains(UiFormat.ShortDateUtc(saved.UpdatedAt), cut.Find($"[data-testid=token-row-{saved.Id}]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UsedBy_ListsTheModelsThatNameTheToken_AndDeleteSaysWhatHappensToEach()
    {
        var used = await _store.AddAsync("huggingface", Value, Ct);
        var unused = await _store.AddAsync("old-hf", "hf_otherValue000000000000wxyz", Ct);
        using var ctx = Context(Gated("fake-gated", "HuggingFace"));
        var cut = ctx.Render<Tokens>();

        string usedBy = cut.WaitForElement($"[data-testid=used-by-{used.Id}]", Wait).TextContent;
        Assert.Contains("In use", usedBy, StringComparison.Ordinal);
        Assert.Contains("fake-gated, secret variable HF_TOKEN", usedBy, StringComparison.Ordinal);
        Assert.Equal("models/fake-gated#g-server", cut.Find($"[data-testid=used-by-{used.Id}] a").GetAttribute("href"));
        Assert.Contains("Not in use", cut.Find($"[data-testid=used-by-{unused.Id}]").TextContent, StringComparison.Ordinal);

        cut.Find($"[data-testid=delete-token-{used.Id}]").Click();
        string uses = cut.Find("[data-testid=delete-token-uses]").TextContent;
        Assert.Contains("1 thing uses huggingface", uses, StringComparison.Ordinal);
        Assert.Contains("fake-gated names it for its secret variable HF_TOKEN. It keeps running; its next start fails until another token is chosen there.", uses, StringComparison.Ordinal);
        Assert.Contains("Downloads already running keep going", uses, StringComparison.Ordinal);
        Assert.Equal("Keep the token", cut.Find("[data-testid=delete-token-dialog-cancel]").TextContent.Trim());
        Assert.Equal(2, (await _store.ListAsync(Ct)).Count); // nothing deleted until confirmed

        cut.Find($"[data-testid=confirm-delete-token-{used.Id}]").Click();
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll($"[data-testid=token-row-{used.Id}]")), Wait);
        Assert.Equal("huggingface deleted. fake-gated needs another token before its next start.",
            Assert.Single(ctx.Services.GetRequiredService<Toasts>().Entries).Outcome.Text);

        cut.Find($"[data-testid=delete-token-{unused.Id}]").Click();
        Assert.Contains("No model names old-hf.", cut.Find("[data-testid=delete-token-unused]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=delete-token-uses]"));
    }

    /// <summary>
    /// D4 (AC-04, 7.37): a running download, move and restore that recorded the token's name are in Used by and in Delete's
    /// list; one without a name (started before, or with a raw token through the API), and a finished download, are not.
    /// </summary>
    [Fact]
    public async Task UsedBy_ListsTheRunningDownloadMoveAndRestoreThatNamedTheToken_NotOnesWithoutAName()
    {
        var used = await _store.AddAsync("huggingface", Value, Ct);
        var unused = await _store.AddAsync("old-hf", "hf_otherValue000000000000wxyz", Ct);
        var options = Options.Create(new MirbadLLMOptions { DataPath = _dataDir });

        using var references = new JsonAgentOperationReferenceStore(options, TimeProvider.System);
        var downloads = new FakeHuggingFaceDownloader();
        foreach (var (folder, repo, state, name) in new[]
        {
            ("named", "org/Named", DownloadState.Downloading, "HuggingFace"),
            ("raw", "org/Raw", DownloadState.Downloading, null),
            ("done", "org/Done", DownloadState.Completed, "huggingface"),
        })
        {
            downloads.Seed(new DownloadStatus(folder, repo, null, state, 1_073_741_824, 4_294_967_296, null, null));
            await references.AddAsync(new AgentOperationReference
            {
                OperationId = "op-" + folder, NodeId = "pc", NodeUid = "uid-pc", Action = MirbadLLM.Agent.Contracts.OperationKinds.Download,
                Target = folder, PayloadDigest = "d", IssuedAt = DateTimeOffset.UtcNow, ExpiresAt = DateTimeOffset.UtcNow.AddHours(1), TokenName = name,
            }, Ct);
        }

        using var ownership = new OwnershipStore(options);
        foreach (var (model, name) in new[] { ("m1", "huggingface"), ("m2", (string?)null) })
        {
            await ownership.TryAcquireAsync(new OwnershipRecord
            {
                Id = "move-" + model, Kind = OwnershipKind.Move, ModelId = model, Stage = MoveStages.Downloading, StartedAt = DateTimeOffset.UtcNow,
                Move = new MoveDetails { SourceNodeId = "dgx", SourceNodeUid = "uid-dgx", TargetNodeId = "pc", TargetNodeUid = "uid-pc", TokenName = name },
            }, Ct);
        }

        var folders = new FakeCheckpointFolders();
        var restores = new RestoreJobService(new FakeModelRegistry(), new FakeApiKeyStore(), new FakeModelRuntime(),
            new SequencedDownloader(folders) { PollsToComplete = int.MaxValue }, folders,
            new RestoreJobOptions { PollInterval = TimeSpan.FromMilliseconds(5) }, TimeProvider.System, NullLogger<RestoreJobService>.Instance);
        var backup = new BackupDocument { Models = [new ModelDefinition { Id = "a", ServedName = "a", ModelPath = "A", MemoryBudgetGiB = 1, Sources = [new ModelSource("o/A", "A")] }] };
        restores.Start(new RestoreRequest(backup, null, ["a"], true, false, false, HuggingFaceToken: Value) { HuggingFaceTokenName = "huggingface" });

        try
        {
            using var ctx = Context();
            ctx.Services.AddSingleton<IAgentOperationReferenceStore>(references);
            ctx.Services.AddSingleton<IRestoreNodeResources>(new SingleNodeRestoreResources(folders, downloads));
            ctx.Services.AddSingleton<IOwnershipStore>(ownership);
            ctx.Services.AddSingleton(restores);
            var cut = ctx.Render<Tokens>();

            string usedBy = cut.WaitForElement($"[data-testid=used-by-{used.Id}]", Wait).TextContent;
            Assert.Contains("In use", usedBy, StringComparison.Ordinal);
            Assert.Contains("Download of org/Named on pc, 1.00 GiB of 4.00 GiB", usedBy, StringComparison.Ordinal);
            Assert.Contains("Move of m1 to pc, running", usedBy, StringComparison.Ordinal);
            Assert.Contains("Restore job, running", usedBy, StringComparison.Ordinal);
            Assert.DoesNotContain("org/Raw", cut.Markup, StringComparison.Ordinal);
            Assert.DoesNotContain("org/Done", cut.Markup, StringComparison.Ordinal);
            Assert.DoesNotContain("m2", cut.Markup, StringComparison.Ordinal);
            Assert.DoesNotContain(Value, cut.Markup, StringComparison.Ordinal);
            Assert.Equal(["nodes/pc?tab=operations", "models/m1/overview#placement", ObjectLinks.Restore],
                cut.FindAll($"[data-testid=used-by-{used.Id}] a").Select(a => a.GetAttribute("href")));
            Assert.Contains("Not in use", cut.Find($"[data-testid=used-by-{unused.Id}]").TextContent, StringComparison.Ordinal);

            cut.Find($"[data-testid=delete-token-{used.Id}]").Click();
            string uses = cut.Find("[data-testid=delete-token-uses]").TextContent;
            Assert.Contains("3 things use huggingface", uses, StringComparison.Ordinal);
            Assert.Contains("Download of org/Named on pc keeps going: it already holds the value.", uses, StringComparison.Ordinal);
            Assert.Contains("Move of m1 to pc keeps going: it already holds the value.", uses, StringComparison.Ordinal);
            Assert.Contains("Restore job keeps going: it already holds the value.", uses, StringComparison.Ordinal);
        }
        finally
        {
            await restores.CancelAsync();
        }
    }

    [Fact]
    public async Task ADuplicateName_IsSaidUnderTheName_AndSaveIsOffWithTheReason()
    {
        await _store.AddAsync("hf", Value, Ct);
        using var ctx = Context();
        var cut = ctx.Render<Tokens>();

        cut.WaitForElement("[data-testid=add-token]", Wait).Click();
        cut.Find("[data-testid=field-token-name]").Input("HF");
        cut.Find("[data-testid=field-token-value]").Input("hf_otherValue000000000000wxyz");

        Assert.Contains("A token named HF exists. Pick another name, or edit that token.", cut.Find("[data-testid=token-name-error]").TextContent, StringComparison.Ordinal);
        Assert.Equal("true", cut.Find("[data-testid=field-token-name]").GetAttribute("aria-invalid"));
        Assert.Equal("Save is off: the name is in use.", cut.Find("[data-testid=token-save-why]").TextContent);
        Assert.True(cut.Find("[data-testid=token-save]").HasAttribute("disabled"));
        cut.Find("[data-testid=token-form]").Submit();
        Assert.Equal("true", cut.Find("[data-testid=token-dialog]").GetAttribute("data-open"));
        Assert.Single(await _store.ListAsync(Ct));
    }

    [Fact]
    public async Task ANewTokenNeedsAValue()
    {
        using var ctx = Context();
        var cut = ctx.Render<Tokens>();
        cut.WaitForElement("[data-testid=add-token]", Wait).Click();
        Assert.Equal("Save is off: the token needs a name.", cut.Find("[data-testid=token-save-why]").TextContent);

        cut.Find("[data-testid=field-token-name]").Input("hf-team");

        Assert.Contains("Paste the token: a new token needs a value.", cut.Find("[data-testid=token-value-error]").TextContent, StringComparison.Ordinal);
        Assert.Equal("Save is off: the token box is empty.", cut.Find("[data-testid=token-save-why]").TextContent);
        cut.Find("[data-testid=token-form]").Submit();
        Assert.Empty(await _store.ListAsync(Ct));
    }

    [Fact]
    public async Task ARefusedSave_KeepsTheNameAndThePastedValue()
    {
        using var ctx = Context();
        var cut = ctx.Render<Tokens>();
        cut.WaitForElement("[data-testid=add-token]", Wait).Click();
        cut.Find("[data-testid=field-token-name]").Input("hf");
        cut.Find("[data-testid=field-token-value]").Input(Value);
        await _store.AddAsync("hf", "hf_someoneElse00000000000000zzzz", Ct); // another tab saves the same name first

        cut.Find("[data-testid=token-form]").Submit();

        Assert.Contains("already exists", cut.WaitForElement("[data-testid=token-form-error]", Wait).TextContent, StringComparison.Ordinal);
        Assert.Equal("true", cut.Find("[data-testid=token-dialog]").GetAttribute("data-open"));
        Assert.Equal("hf", cut.Find("[data-testid=field-token-name]").GetAttribute("value"));
        Assert.Equal(Value, cut.Find("[data-testid=field-token-value]").GetAttribute("value"));
        Assert.Contains("a refused save keeps what you pasted", cut.Find("#token-value-hint").TextContent, StringComparison.Ordinal);

        cut.Find("[data-testid=token-cancel]").Click(); // closing forgets it
        cut.Find("[data-testid=add-token]").Click();
        Assert.Equal("", cut.Find("[data-testid=field-token-value]").GetAttribute("value") ?? "");
    }

    [Fact]
    public async Task Edit_RenamesAndKeepsTheValueWhenLeftEmpty_FocusReturnsToItsRow_AndDeleteRemovesIt()
    {
        var saved = await _store.AddAsync("hf", Value, Ct);
        using var ctx = Context();
        var cut = ctx.Render<Tokens>();

        cut.WaitForElement($"[data-testid=edit-token-{saved.Id}]", Wait);
        string editButton = ReferenceOf(cut, $"edit-token-{saved.Id}");
        cut.Find($"[data-testid=edit-token-{saved.Id}]").Click();
        Assert.Equal("hf", cut.Find("[data-testid=field-token-name]").GetAttribute("value"));
        Assert.Equal("Saved · …abcd", cut.Find("[data-testid=field-token-value]").GetAttribute("placeholder"));
        cut.Find("[data-testid=field-token-name]").Input("hf-work");
        cut.Find("[data-testid=token-form]").Submit();

        cut.WaitForAssertion(() => Assert.Contains("hf-work", cut.Find($"[data-testid=token-row-{saved.Id}]").TextContent, StringComparison.Ordinal), Wait);
        Assert.Equal(Value, await _store.GetValueAsync(saved.Id, Ct));
        AssertFocused(ctx, cut, editButton); // the same button, although the row was renamed
        Assert.Equal("hf-work saved (was hf); its value was kept.", Assert.Single(ctx.Services.GetRequiredService<Toasts>().Entries).Outcome.Text);

        cut.Find($"[data-testid=delete-token-{saved.Id}]").Click();
        cut.WaitForElement($"[data-testid=confirm-delete-token-{saved.Id}]", Wait).Click();
        cut.WaitForElement("[data-testid=tokens-empty]", Wait);
        Assert.Empty(await _store.ListAsync(Ct));
    }

    [Fact]
    public async Task RenamingATokenAModelNames_SaysWhatBreaks()
    {
        var saved = await _store.AddAsync("huggingface", Value, Ct);
        using var ctx = Context(Gated("fake-gated", "huggingface"));
        var cut = ctx.Render<Tokens>();

        cut.WaitForElement($"[data-testid=edit-token-{saved.Id}]", Wait).Click();
        Assert.Empty(cut.FindAll("[data-testid=token-rename-warning]"));
        cut.Find("[data-testid=field-token-name]").Input("hf-main");

        Assert.Equal("fake-gated names huggingface: after a rename, a start fails until the token is chosen again in the model's settings.",
            cut.Find("[data-testid=token-rename-warning]").TextContent);
    }

    [Fact]
    public async Task DeletedMeanwhile_KeepsTheForm_AndOffersSaveAsANewToken()
    {
        var saved = await _store.AddAsync("hf", Value, Ct);
        using var ctx = Context();
        var cut = ctx.Render<Tokens>();
        cut.WaitForElement($"[data-testid=edit-token-{saved.Id}]", Wait).Click();
        cut.Find("[data-testid=field-token-name]").Input("hf-team");
        await _store.DeleteAsync(saved.Id, Ct); // another admin deletes it

        cut.Find("[data-testid=token-form]").Submit();

        Assert.Equal("hf was deleted meanwhile", cut.WaitForElement("[data-testid=token-gone] .c-ct", Wait).TextContent);
        Assert.Equal("true", cut.Find("[data-testid=token-dialog]").GetAttribute("data-open"));
        Assert.Equal("hf-team", cut.Find("[data-testid=field-token-name]").GetAttribute("value"));
        Assert.Contains("Save as a new token", cut.Find("[data-testid=token-save]").TextContent, StringComparison.Ordinal);
        Assert.Equal("Save is off: the token box is empty.", cut.Find("[data-testid=token-save-why]").TextContent); // a new token needs a value

        cut.Find("[data-testid=field-token-value]").Input(Value);
        cut.Find("[data-testid=token-form]").Submit();

        var added = Assert.Single(await _store.ListAsync(Ct));
        Assert.Equal("hf-team", added.Name);
        Assert.NotEqual(saved.Id, added.Id);
        cut.WaitForElement($"[data-testid=token-row-{added.Id}]", Wait);
    }

    [Fact]
    public async Task TokenPicker_LinksToTokensInTheSameTab_AndKeepsItsParameters()
    {
        using var ctx = Context();
        string? picked = null;

        var picker = ctx.Render<TokenPicker>(p => p
            .Add(x => x.Id, "field-token").Add(x => x.TestId, "field-token")
            .Add(x => x.ValueChanged, (string? id) => picked = id));

        var link = picker.Find("[data-testid=field-token-manage]");
        Assert.Equal("access/tokens", link.GetAttribute("href"));
        Assert.Null(link.GetAttribute("target")); // same tab (changes.md 7.19)
        Assert.Equal("Add a token", link.TextContent.Trim());
        Assert.Contains("c-input", picker.Find("select").ClassList); // option C's field on every page

        var saved = await _store.AddAsync("hf", Value, Ct);
        picker.Find("select").Focus(); // the list reloads on focus
        picker.WaitForAssertion(() => Assert.Equal("Manage tokens", picker.Find("[data-testid=field-token-manage]").TextContent.Trim()), Wait);
        picker.Find("select").Change(saved.Id);
        Assert.Equal(saved.Id, picked);
        Assert.DoesNotContain(Value, picker.Markup, StringComparison.Ordinal);

        var inC = ctx.Render<CascadingValue<UiKit>>(p => p.Add(x => x.Value, UiKit.C)
            .AddChildContent<TokenPicker>(c => c.Add(x => x.Id, "restore-hf-token").Add(x => x.TestId, "restore-hf-token")));
        Assert.Contains("c-input", inC.Find("select").ClassList);
        Assert.Contains("c-hint", inC.Find("[data-testid=restore-hf-token-manage]").ClassList);
    }
}
