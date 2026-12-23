using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Core;
using MirbadLLM.UnitTests.Router.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Auth;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>bUnit tests for Access › API keys (<c>/access/keys</c>, <c>/keys</c>; option C, changes.md 7.30-7.36): listing
/// (active first, revoked under their own group row with the revoked date, dates in UTC), creating in the Add key dialog
/// (the new key stays until "I have copied it" is ticked), editing scopes, revoking and deleting, each behind its dialog.</summary>
public sealed class ApiKeysPageTests
{
    private static CancellationToken Ct => Xunit.TestContext.Current.CancellationToken;

    private static Bunit.BunitContext MakeContext(FakeApiKeyStore store)
    {
        var ctx = new Bunit.BunitContext();
        ctx.Services.AddSingleton<IApiKeyStore>(store);
        ctx.Services.AddScoped<Toasts>();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        return ctx;
    }

    private static string CreateKey(IRenderedComponent<ApiKeys> cut, string name)
    {
        cut.Find("[data-testid=add-key]").Click();
        cut.Find("[data-testid=field-key-name]").Input(name);
        cut.Find("[data-testid=create-key-form]").Submit();
        return cut.Find("[data-testid=add-key-dialog] [data-testid=created-key-value]").TextContent;
    }

    [Fact]
    public void ListsExistingKeys_WithPrefixAndStatus()
    {
        var store = new FakeApiKeyStore();
        var created = store.AddActiveKey("ssk_abcdefgh12345678", ApiKeyScope.Inference, "laptop");
        using var ctx = MakeContext(store);

        var cut = ctx.Render<ApiKeys>();

        var row = cut.Find($"[data-testid=key-row-{created.Id}]");
        Assert.Contains("laptop", row.TextContent, StringComparison.Ordinal);
        Assert.Contains("Inference", row.TextContent, StringComparison.Ordinal);
        Assert.Equal($"ssk_{created.Prefix}…", cut.Find($"[data-testid=prefix-{created.Id}]").TextContent);
        Assert.Contains("Active", cut.Find($"[data-testid=status-{created.Id}]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePageIsRebuilt_WithItsOwnTitle_AndTheActiveCountInItsHead_AndNoAccessTabs()
    {
        var store = new FakeApiKeyStore();
        store.AddActiveKey("ssk_abcdefgh12345678", ApiKeyScope.Inference, "laptop");
        store.AddActiveKey("ssk_bbbbbbbb12345678", ApiKeyScope.Metrics, "prometheus");
        store.AddRevokedKey("ssk_cccccccc12345678", ApiKeyScope.Inference, "old");
        using var ctx = MakeContext(store);

        var cut = ctx.Render<ApiKeys>();

        Assert.NotNull(cut.Find(".c-ui.c-page[data-testid=keys-page]"));
        Assert.Equal("API keys", cut.Find("[data-testid=page-title]").TextContent);
        Assert.Equal("2 active · 1 revoked · times in UTC", cut.Find("[data-testid=keys-stamp]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=access-tabs]")); // the sub-menu is the shell's (changes.md 7.25)
        Assert.Equal("dialog", cut.Find("[data-testid=add-key]").GetAttribute("aria-haspopup"));
    }

    [Fact]
    public void EmptyState_WhenNoKeysExist_OffersAddKeyAndConnect()
    {
        using var ctx = MakeContext(new FakeApiKeyStore());

        var cut = ctx.Render<ApiKeys>();

        Assert.Equal("no keys yet", cut.Find("[data-testid=keys-stamp]").TextContent);
        var empty = cut.Find("[data-testid=keys-empty]");
        Assert.Contains("Until the first Inference key exists", empty.TextContent, StringComparison.Ordinal);
        Assert.NotNull(cut.Find("[data-testid=keys-empty] [data-testid=add-key-empty]"));
        Assert.Equal("access", cut.Find("[data-testid=keys-connect]").GetAttribute("href"));
        Assert.Contains("/v1 and /metrics are open until their first key exists.", cut.Find("[data-testid=keys-gate]").TextContent, StringComparison.Ordinal);

        cut.Find("[data-testid=add-key-empty]").Click();
        Assert.Equal("true", cut.Find("[data-testid=add-key-dialog]").GetAttribute("data-open"));
    }

    [Fact]
    public void Table_ListsActiveKeysFirst_AndRevokedUnderTheirOwnGroupRow_WithTheRevokedDateInUtc()
    {
        var store = new FakeApiKeyStore();
        var revoked = store.AddRevokedKey("ssk_revoked1234567", ApiKeyScope.Inference, "old-laptop");
        var active = store.AddActiveKey("ssk_abcdefgh12345678", ApiKeyScope.Metrics, "grafana");
        using var ctx = MakeContext(store);

        var cut = ctx.Render<ApiKeys>();

        var rows = cut.FindAll("[data-testid=keys-table] tbody tr").Select(r => r.GetAttribute("data-testid")).ToArray();
        Assert.Equal(["keys-group-active", $"key-row-{active.Id}", "keys-group-revoked", $"key-row-{revoked.Id}"], rows);
        Assert.Equal("Active · 1", cut.Find("[data-testid=keys-group-active]").TextContent.Trim());
        Assert.Equal("Revoked · 1", cut.Find("[data-testid=keys-group-revoked]").TextContent.Trim());

        string[] heads = [.. cut.FindAll("[data-testid=keys-table] thead th").Select(h => h.TextContent.Trim())];
        Assert.Contains("Created UTC", heads);
        Assert.Contains("Last used UTC", heads);
        Assert.Equal(UiFormat.ShortDateUtc(revoked.RevokedAt!.Value), cut.Find($"[data-testid=revoked-at-{revoked.Id}]").TextContent);
        Assert.Equal(UiFormat.ShortDateUtc(active.CreatedAt), cut.Find($"[data-testid=created-{active.Id}]").TextContent);
        Assert.Equal("Never", cut.Find($"[data-testid=last-used-{active.Id}]").TextContent);
        Assert.Empty(cut.FindAll($"[data-testid=revoked-at-{active.Id}]"));
    }

    [Fact]
    public void ShortDateUtc_PrintsUtc_WithTheYearOnlyWhenItDiffers()
    {
        var at = new DateTimeOffset(2026, 12, 2, 9, 14, 0, TimeSpan.FromHours(3)); // 06:14 UTC
        Assert.Equal("2 Dec 06:14", UiFormat.ShortDateUtc(at, new DateTimeOffset(2026, 12, 22, 0, 0, 0, TimeSpan.Zero)));
        Assert.Equal("2 Dec 2026 06:14", UiFormat.ShortDateUtc(at, new DateTimeOffset(2027, 1, 2, 0, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public async Task CreatingAKey_KeepsItOnScreen_UntilIHaveCopiedItIsTicked_ThenDoneForgetsIt()
    {
        var store = new FakeApiKeyStore();
        using var ctx = MakeContext(store);
        var cut = ctx.Render<ApiKeys>();

        string shown = CreateKey(cut, "laptop");

        Assert.StartsWith("ssk_", shown, StringComparison.Ordinal);
        Assert.Equal("Key created: laptop", cut.Find("#add-key-title").TextContent);
        var stored = Assert.Single(await store.ListAsync(Ct));
        Assert.Equal("laptop", stored.Name);
        Assert.DoesNotContain(shown, cut.Find($"[data-testid=key-row-{stored.Id}]").TextContent, StringComparison.Ordinal);

        // Done is off with its reason, and there is no close button, until the key is marked as copied (AC-01).
        Assert.True(cut.Find("[data-testid=add-key-done]").HasAttribute("disabled"));
        Assert.Equal("add-key-done-why", cut.Find("[data-testid=add-key-done]").GetAttribute("aria-describedby"));
        Assert.Contains("Done is off until \"I have copied it\" is ticked.", cut.Find("[data-testid=add-key-done-why]").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=add-key-close]"));

        cut.Find("[data-testid=created-key-copied]").Change(true);
        Assert.False(cut.Find("[data-testid=add-key-done]").HasAttribute("disabled"));
        cut.Find("[data-testid=add-key-done]").Click();

        Assert.Equal("false", cut.Find("[data-testid=add-key-dialog]").GetAttribute("data-open"));
        Assert.DoesNotContain(shown, cut.Markup, StringComparison.Ordinal);
        var toast = Assert.Single(ctx.Services.GetRequiredService<Toasts>().Entries);
        Assert.StartsWith("laptop is in the list: Active, Inference, created ", toast.Outcome.Text, StringComparison.Ordinal);
        Assert.DoesNotContain(shown, toast.Outcome.Text, StringComparison.Ordinal);

        cut.Find("[data-testid=add-key]").Click();
        Assert.Empty(cut.FindAll("[data-testid=created-key-value]"));
        Assert.Equal("", cut.Find("[data-testid=field-key-name]").GetAttribute("value") ?? "");
    }

    [Fact]
    public void Esc_DoesNotCloseTheNewKey_UntilItIsMarkedCopied_AndABrowserCloseOpensItAgain()
    {
        using var ctx = MakeContext(new FakeApiKeyStore());
        var cut = ctx.Render<ApiKeys>();
        string shown = CreateKey(cut, "laptop");
        var dialog = cut.Find("[data-testid=add-key-dialog]");

        // Esc raises 'cancel'; the page prevents it while the key is on screen and keeps the key.
        dialog.TriggerEvent("oncancel", EventArgs.Empty);
        Assert.Equal("true", cut.Find("[data-testid=add-key-dialog]").GetAttribute("data-open"));
        Assert.Equal(shown, cut.Find("[data-testid=created-key-value]").TextContent);

        // A browser that closes the dialog anyway (a second Esc) gets it shown again.
        int shows = ctx.JSInterop.Invocations.Count(i => i.Identifier == "showDialog");
        cut.Find("[data-testid=add-key-dialog]").TriggerEvent("onclose", EventArgs.Empty);
        Assert.Equal(shown, cut.Find("[data-testid=created-key-value]").TextContent);
        cut.WaitForAssertion(() => Assert.True(ctx.JSInterop.Invocations.Count(i => i.Identifier == "showDialog") > shows), TimeSpan.FromSeconds(5));

        // Once ticked, Esc closes and the key is gone.
        cut.Find("[data-testid=created-key-copied]").Change(true);
        Assert.NotNull(cut.Find("[data-testid=add-key-close]"));
        cut.Find("[data-testid=add-key-dialog]").TriggerEvent("oncancel", EventArgs.Empty);
        Assert.Equal("false", cut.Find("[data-testid=add-key-dialog]").GetAttribute("data-open"));
        Assert.DoesNotContain(shown, cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void ARefusedCopy_SaysSoBesideTheButton_AndAGoodOneToo()
    {
        using var ctx = MakeContext(new FakeApiKeyStore());
        var module = ctx.JSInterop.SetupModule("./interop.js");
        var copy = module.Setup<bool>("copyText", _ => true);
        copy.SetResult(false);
        var cut = ctx.Render<ApiKeys>();
        CreateKey(cut, "laptop");

        cut.Find("[data-testid=created-key-copy]").Click();
        cut.WaitForAssertion(() => Assert.Contains("Not copied: the browser refused. Select the key above and press Ctrl+C.",
            cut.Find("[data-testid=created-key-copy-result]").TextContent, StringComparison.Ordinal), TimeSpan.FromSeconds(5));
        Assert.Equal("alert", cut.Find("[data-testid=created-key-copy-result]").GetAttribute("role"));
    }

    [Fact]
    public async Task ScopeChoices_CreateAMetricsKey_AndRevealItInsideTheDialog()
    {
        var store = new FakeApiKeyStore();
        using var ctx = MakeContext(store);
        var cut = ctx.Render<ApiKeys>();
        cut.Find("[data-testid=add-key]").Click();
        cut.Find("[data-testid=field-key-name]").Input("prometheus");
        cut.Find("[data-testid=key-scope-inference]").Change(false);
        cut.Find("[data-testid=key-scope-metrics]").Change(true);
        cut.Find("[data-testid=create-key-form]").Submit();
        Assert.Equal(ApiKeyScope.Metrics, Assert.Single(await store.ListAsync(Ct)).Scope);
        Assert.NotNull(cut.Find("[data-testid=add-key-dialog] [data-testid=created-key-banner]"));
        Assert.Contains("shown once", cut.Find("[data-testid=created-key-banner]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Scope Metrics.", cut.Find("[data-testid=created-key-banner]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ScopeChoices_CreateMcpOperatorKey_AndDescribeMcpEndpoint()
    {
        var store = new FakeApiKeyStore();
        using var ctx = MakeContext(store);
        var cut = ctx.Render<ApiKeys>();
        cut.Find("[data-testid=add-key]").Click();
        cut.Find("[data-testid=field-key-name]").Input("automation");
        cut.Find("[data-testid=key-scope-inference]").Change(false);
        cut.Find("[data-testid=key-scope-mcp-operator]").Change(true);
        cut.Find("[data-testid=create-key-form]").Submit();

        Assert.Equal(ApiKeyScope.McpOperator, Assert.Single(await store.ListAsync(Ct)).Scope);
        Assert.Contains("/mcp", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NoScope_IsSaidUnderTheScopes_AndCreateIsOffWithTheReason()
    {
        var store = new FakeApiKeyStore();
        using var ctx = MakeContext(store);
        var cut = ctx.Render<ApiKeys>();
        cut.Find("[data-testid=add-key]").Click();
        cut.Find("[data-testid=field-key-name]").Input("everything");

        cut.Find("[data-testid=key-scope-inference]").Change(false);
        Assert.Contains("Pick at least one scope.", cut.Find("[data-testid=key-scope-error]").TextContent, StringComparison.Ordinal);
        Assert.Equal("Create is off: no scope is ticked.", cut.Find("[data-testid=create-key-why]").TextContent);
        Assert.True(cut.Find("[data-testid=create-key-submit]").HasAttribute("disabled"));
        cut.Find("[data-testid=create-key-form]").Submit(); // Enter in the form does nothing either
        Assert.Empty(await store.ListAsync(Ct));

        cut.Find("[data-testid=key-scope-inference]").Change(true);
        cut.Find("[data-testid=key-scope-mcp-read]").Change(true);
        Assert.Empty(cut.FindAll("[data-testid=create-key-why]"));
        cut.Find("[data-testid=create-key-form]").Submit();

        var stored = Assert.Single(await store.ListAsync(Ct));
        Assert.Equal([ApiKeyScope.Inference, ApiKeyScope.McpRead], stored.Scopes);
        string chips = cut.Find($"[data-testid=scopes-{stored.Id}]").TextContent;
        Assert.Contains("Inference", chips, StringComparison.Ordinal);
        Assert.Contains("MCP Read", chips, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADuplicateName_IsSaidUnderTheName_AndCreateIsOffWithTheReason()
    {
        var store = new FakeApiKeyStore();
        store.AddActiveKey("ssk_abcdefgh12345678", ApiKeyScope.Inference, "laptop");
        using var ctx = MakeContext(store);
        var cut = ctx.Render<ApiKeys>();
        cut.Find("[data-testid=add-key]").Click();

        var name = cut.Find("[data-testid=field-key-name]");
        Assert.Equal("key-name-hint key-name-error", name.GetAttribute("aria-describedby"));
        Assert.Null(name.GetAttribute("aria-invalid"));
        Assert.Equal("Create is off: the key needs a name.", cut.Find("[data-testid=create-key-why]").TextContent);

        cut.Find("[data-testid=field-key-name]").Input("Laptop");

        Assert.Equal("true", cut.Find("[data-testid=field-key-name]").GetAttribute("aria-invalid"));
        Assert.Contains("An active key is already named Laptop.", cut.Find("[data-testid=add-key-dialog] #key-name-error").TextContent, StringComparison.Ordinal);
        Assert.Equal("Create is off: the name is in use by an active key.", cut.Find("[data-testid=create-key-why]").TextContent);
        Assert.True(cut.Find("[data-testid=create-key-submit]").HasAttribute("disabled"));
        cut.Find("[data-testid=create-key-form]").Submit();
        Assert.Empty(cut.FindAll("[data-testid=created-key-value]"));
        Assert.Single(await store.ListAsync(Ct));
    }

    [Fact]
    public void TheFirstInferenceOrMetricsKey_WarnsThatItClosesItsEndpoint()
    {
        using var ctx = MakeContext(new FakeApiKeyStore());
        var cut = ctx.Render<ApiKeys>();
        cut.Find("[data-testid=add-key]").Click();

        Assert.Equal("This is the first key for /v1", cut.Find("[data-testid=add-key-dialog] [data-testid=key-gate-warning] .c-ct").TextContent);
        cut.Find("[data-testid=key-scope-metrics]").Change(true);
        Assert.Equal("This is the first key for /v1 and /metrics", cut.Find("[data-testid=add-key-dialog] [data-testid=key-gate-warning] .c-ct").TextContent);
        cut.Find("[data-testid=key-scope-inference]").Change(false);
        cut.Find("[data-testid=key-scope-metrics]").Change(false);
        cut.Find("[data-testid=key-scope-mcp-read]").Change(true);
        Assert.Empty(cut.FindAll("[data-testid=key-gate-warning]"));
    }

    [Fact]
    public async Task EditScopes_SaysWhatTheClientLoses_AndWhySaveIsOff()
    {
        var store = new FakeApiKeyStore();
        var key = store.AddActiveKey("ssk_abcdefgh12345678", ApiKeyScope.Inference, "ci-runner");
        await store.UpdateScopesAsync(key.Id, [ApiKeyScope.Inference, ApiKeyScope.Metrics], Ct);
        using var ctx = MakeContext(store);
        var cut = ctx.Render<ApiKeys>();

        cut.Find($"[data-testid=edit-scopes-{key.Id}]").Click();
        Assert.Equal("true", cut.Find("[data-testid=edit-scopes-dialog]").GetAttribute("data-open"));
        Assert.True(cut.Find("[data-testid=edit-scopes-dialog-confirm]").HasAttribute("disabled"));
        Assert.Equal("Save is off: nothing changed.", cut.Find("[data-testid=edit-scopes-dialog-why]").TextContent);

        cut.Find("[data-testid=edit-scope-metrics]").Change(false);
        string loses = cut.Find("[data-testid=edit-scopes-loses]").TextContent;
        Assert.Contains("ci-runner loses Metrics", loses, StringComparison.Ordinal);
        Assert.Contains("It can still read /metrics, because Inference also reads it.", loses, StringComparison.Ordinal);
        Assert.Equal("Inference, Metrics → Inference", cut.Find("[data-testid=edit-scopes-change]").TextContent);
        Assert.False(cut.Find("[data-testid=edit-scopes-dialog-confirm]").HasAttribute("disabled"));

        cut.Find("[data-testid=edit-scope-inference]").Change(false);
        Assert.Equal("Save is off: a key needs at least one scope. To end its access, revoke it.", cut.Find("[data-testid=edit-scopes-dialog-why]").TextContent);
    }

    [Fact]
    public async Task EditScopes_ChangesAnActiveKey_WithoutShowingANewKey()
    {
        var store = new FakeApiKeyStore();
        var key = store.AddActiveKey("ssk_abcdefgh12345678", ApiKeyScope.McpRead, "laptop");
        using var ctx = MakeContext(store);
        var cut = ctx.Render<ApiKeys>();

        cut.Find($"[data-testid=edit-scopes-{key.Id}]").Click();
        Assert.True(cut.Find("[data-testid=edit-scope-mcp-read]").HasAttribute("checked"));
        cut.Find("[data-testid=edit-scope-mcp-read]").Change(false);
        cut.Find("[data-testid=edit-scope-mcp-operator]").Change(true);
        cut.Find("[data-testid=edit-scope-inference]").Change(true);
        Assert.Equal(ApiKeyScope.McpRead, (await store.ListAsync(Ct))[0].Scope); // not saved until confirmed

        cut.Find("[data-testid=edit-scopes-dialog-confirm]").Click();

        var stored = Assert.Single(await store.ListAsync(Ct));
        Assert.Equal([ApiKeyScope.Inference, ApiKeyScope.McpOperator], stored.Scopes);
        Assert.Equal(key.KeyHash, stored.KeyHash);
        cut.WaitForAssertion(() => Assert.Contains("MCP Operator", cut.Find($"[data-testid=scopes-{key.Id}]").TextContent, StringComparison.Ordinal), TimeSpan.FromSeconds(5));
        Assert.Equal("false", cut.Find("[data-testid=edit-scopes-dialog]").GetAttribute("data-open"));
        Assert.Empty(cut.FindAll("[data-testid=created-key-value]"));
        Assert.Equal("Scopes of laptop saved: Inference, MCP Operator. Applies from its next request.",
            Assert.Single(ctx.Services.GetRequiredService<Toasts>().Entries).Outcome.Text);
    }

    [Fact]
    public void ARefusedScopeChange_NamesTheKeyTheCauseAndTheNextStep()
    {
        var store = new FakeApiKeyStore();
        var key = store.AddActiveKey("ssk_abcdefgh12345678", ApiKeyScope.Inference, "old-laptop");
        using var ctx = MakeContext(store);
        var cut = ctx.Render<ApiKeys>();

        cut.Find($"[data-testid=edit-scopes-{key.Id}]").Click();
        cut.Find("[data-testid=edit-scope-metrics]").Change(true);
        store.Revoke("ssk_abcdefgh12345678"); // another admin revokes it while the dialog is open
        cut.Find("[data-testid=edit-scopes-dialog-confirm]").Click();

        cut.WaitForAssertion(() => Assert.Equal("The scopes of old-laptop were not changed: the key has been revoked",
            cut.Find("[data-testid=keys-error] .c-ct").TextContent), TimeSpan.FromSeconds(5));
        Assert.Contains("Create a new key if this client needs access again.", cut.Find("[data-testid=keys-error]").TextContent, StringComparison.Ordinal);
        Assert.Equal("alert", cut.Find("[data-testid=keys-error]").GetAttribute("role"));
        Assert.Contains("Revoked", cut.Find($"[data-testid=status-{key.Id}]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void ARevokedKey_CannotBeEdited()
    {
        var store = new FakeApiKeyStore();
        var key = store.AddRevokedKey("ssk_revoked1234567", ApiKeyScope.Inference, "old");
        using var ctx = MakeContext(store);

        var cut = ctx.Render<ApiKeys>();

        Assert.Empty(cut.FindAll($"[data-testid=edit-scopes-{key.Id}]"));
    }

    [Fact]
    public void AddingAnOpenEndpointsScope_WarnsThatItClosesForClientsWithoutAKey()
    {
        var store = new FakeApiKeyStore();
        var key = store.AddActiveKey("ssk_abcdefgh12345678", ApiKeyScope.McpRead, "laptop");
        using var ctx = MakeContext(store);
        var cut = ctx.Render<ApiKeys>();

        cut.Find($"[data-testid=edit-scopes-{key.Id}]").Click();
        Assert.Empty(cut.FindAll("[data-testid=edit-scopes-dialog] [data-testid=key-gate-warning]"));

        cut.Find("[data-testid=edit-scope-metrics]").Change(true);
        string warning = cut.Find("[data-testid=edit-scopes-dialog] [data-testid=key-gate-warning]").TextContent;
        Assert.Contains("/metrics", warning, StringComparison.Ordinal);
        Assert.DoesNotContain("/v1", warning, StringComparison.Ordinal);

        cut.Find("[data-testid=edit-scope-inference]").Change(true);
        Assert.Contains("/v1 and /metrics", cut.Find("[data-testid=edit-scopes-dialog] [data-testid=key-gate-warning]").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RevokeDialog_NamesEveryEndpointTheKeyReaches_AndItsLastUse()
    {
        var store = new FakeApiKeyStore();
        var key = store.AddActiveKey("ssk_abcdefgh12345678", ApiKeyScope.Inference, "laptop");
        await store.UpdateScopesAsync(key.Id, [ApiKeyScope.Inference, ApiKeyScope.McpRead, ApiKeyScope.McpOperator], Ct);
        using var ctx = MakeContext(store);
        var cut = ctx.Render<ApiKeys>();

        cut.Find($"[data-testid=revoke-{key.Id}]").Click();

        string body = cut.Find("[data-testid=revoke-dialog]").TextContent;
        Assert.Contains("/v1, /mcp immediately", body, StringComparison.Ordinal);
        Assert.Contains("It has not been used.", body, StringComparison.Ordinal);
        Assert.Equal("Keep the key", cut.Find("[data-testid=revoke-dialog-cancel]").TextContent.Trim());
    }

    [Fact]
    public async Task RevokeConfirmButton_RevokesTheKey_AndListsItUnderRevokedWithItsDate()
    {
        var store = new FakeApiKeyStore();
        var created = store.AddActiveKey("ssk_torevoke1234567", ApiKeyScope.Metrics, "old-dashboard");
        using var ctx = MakeContext(store);
        var cut = ctx.Render<ApiKeys>();

        // Revoke only opens the dialog; nothing is revoked until its confirm button is pressed.
        cut.Find($"[data-testid=revoke-{created.Id}]").Click();
        Assert.Equal("true", cut.Find("[data-testid=revoke-dialog]").GetAttribute("data-open"));
        Assert.True(Assert.Single(await store.ListAsync(Ct)).IsActive);
        Assert.Contains("401", cut.Find("[data-testid=revoke-dialog]").TextContent, StringComparison.Ordinal);

        cut.Find($"[data-testid=confirm-revoke-{created.Id}]").Click();

        var stored = Assert.Single(await store.ListAsync(Ct));
        Assert.False(stored.IsActive);
        cut.WaitForAssertion(() => Assert.Contains("Revoked", cut.Find($"[data-testid=status-{created.Id}]").TextContent, StringComparison.Ordinal), TimeSpan.FromSeconds(5));
        Assert.Equal(UiFormat.ShortDateUtc(stored.RevokedAt!.Value), cut.Find($"[data-testid=revoked-at-{created.Id}]").TextContent);
        Assert.NotNull(cut.Find("[data-testid=keys-group-revoked]"));
        var toast = Assert.Single(ctx.Services.GetRequiredService<Toasts>().Entries);
        Assert.Equal($"old-dashboard revoked at {UiFormat.ShortDateUtc(stored.RevokedAt.Value)} UTC. It is listed under Revoked with that date.", toast.Outcome.Text);
    }

    [Fact]
    public void ARevokeOfAKeyRevokedMeanwhile_IsRefused_NamingTheKeyAndSayingNothingElseChanged()
    {
        // cov 103, changes.md 7.36: the "already revoked" refusal (another admin revoked it while the dialog was open).
        var store = new FakeApiKeyStore();
        var key = store.AddActiveKey("ssk_twoadmins12345678", ApiKeyScope.Inference, "shared-laptop");
        using var ctx = MakeContext(store);
        var cut = ctx.Render<ApiKeys>();
        cut.Find($"[data-testid=revoke-{key.Id}]").Click();
        store.Revoke("ssk_twoadmins12345678");

        cut.Find($"[data-testid=confirm-revoke-{key.Id}]").Click();

        cut.WaitForAssertion(() => Assert.Equal("shared-laptop was not revoked: another admin revoked or deleted it meanwhile",
            cut.Find("[data-testid=keys-error] .c-ct").TextContent), TimeSpan.FromSeconds(5));
        Assert.Contains("The list shows the key as it is now; nothing else changed.", cut.Find("[data-testid=keys-error]").TextContent, StringComparison.Ordinal);
        Assert.Contains("Revoked", cut.Find($"[data-testid=status-{key.Id}]").TextContent, StringComparison.Ordinal);
        Assert.Empty(ctx.Services.GetRequiredService<Toasts>().Entries); // no outcome toast for a change that did not happen
    }

    [Fact]
    public void ActiveKey_HasNoDeleteAction()
    {
        var store = new FakeApiKeyStore();
        var created = store.AddActiveKey("ssk_active12345678", ApiKeyScope.Inference, "laptop");
        using var ctx = MakeContext(store);
        var cut = ctx.Render<ApiKeys>();

        Assert.Empty(cut.FindAll($"[data-testid=delete-{created.Id}]"));
    }

    [Fact]
    public async Task DeleteConfirmButton_RemovesTheRevokedKey_AfterNamingItAndItsRevokedDate()
    {
        var store = new FakeApiKeyStore();
        var created = store.AddRevokedKey("ssk_todelete123456", ApiKeyScope.Inference, "old-laptop");
        using var ctx = MakeContext(store);
        var cut = ctx.Render<ApiKeys>();

        Assert.Empty(cut.FindAll($"[data-testid=revoke-{created.Id}]"));

        // Delete only opens the dialog; nothing is removed until its confirm button is pressed.
        cut.Find($"[data-testid=delete-{created.Id}]").Click();
        Assert.Equal("true", cut.Find("[data-testid=delete-dialog]").GetAttribute("data-open"));
        Assert.Single(await store.ListAsync(Ct));
        string body = cut.Find("[data-testid=delete-dialog-body]").TextContent;
        Assert.Contains("for good", body, StringComparison.Ordinal);
        Assert.Contains(created.Name, body, StringComparison.Ordinal);
        Assert.Contains($"revoked {UiFormat.ShortDateUtc(created.RevokedAt!.Value)} UTC", body, StringComparison.Ordinal);
        Assert.Contains("/v1 keeps requiring a key.", body, StringComparison.Ordinal);

        cut.Find($"[data-testid=confirm-delete-{created.Id}]").Click();

        Assert.Empty(await store.ListAsync(Ct));
        cut.WaitForElement("[data-testid=keys-empty]", TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task AddKey_OpensAModalDialog_LabelledByItsTitle_AndCancelClosesItWithoutCreating()
    {
        var store = new FakeApiKeyStore();
        store.AddActiveKey("ssk_abcdefgh12345678", ApiKeyScope.Inference, "laptop");
        using var ctx = MakeContext(store);
        var cut = ctx.Render<ApiKeys>();

        var dialog = cut.Find("[data-testid=add-key-dialog]");
        Assert.Equal("false", dialog.GetAttribute("data-open"));
        Assert.Contains("c-dlg", dialog.ClassName, StringComparison.Ordinal);

        cut.Find("[data-testid=add-key]").Click();
        dialog = cut.Find("[data-testid=add-key-dialog]");
        Assert.Equal("true", dialog.GetAttribute("data-open"));
        Assert.Equal("add-key-title", dialog.GetAttribute("aria-labelledby"));
        Assert.Equal("Add an API key", cut.Find("#add-key-title").TextContent);
        Assert.Contains(ctx.JSInterop.Invocations, i => i.Identifier == "showDialog");

        cut.Find("[data-testid=field-key-name]").Input("other");
        cut.Find("[data-testid=add-key-cancel]").Click();
        Assert.Equal("false", cut.Find("[data-testid=add-key-dialog]").GetAttribute("data-open"));
        Assert.Contains(ctx.JSInterop.Invocations, i => i.Identifier == "closeDialog");
        Assert.Single(await store.ListAsync(Ct));

        // Esc on the form closes it too.
        cut.Find("[data-testid=add-key]").Click();
        cut.Find("[data-testid=add-key-dialog]").TriggerEvent("oncancel", EventArgs.Empty);
        Assert.Equal("false", cut.Find("[data-testid=add-key-dialog]").GetAttribute("data-open"));
    }

    [Fact]
    public void KeysTable_IsOptionCsTableInACard_WithSecondPriorityColumnsForPhones()
    {
        var store = new FakeApiKeyStore();
        store.AddActiveKey("ssk_abcdefgh12345678", ApiKeyScope.Inference, "laptop");
        using var ctx = MakeContext(store);
        var cut = ctx.Render<ApiKeys>();

        var table = cut.Find("[data-testid=keys-card] [data-testid=keys-table]");
        Assert.Contains("c-tbl", table.ClassList);
        Assert.Equal(["Key", "Created UTC", "Last used UTC"], cut.FindAll("[data-testid=keys-table] thead th.c-p2").Select(h => h.TextContent.Trim()));
        Assert.NotNull(cut.Find("[data-testid=keys-card] [data-testid=keys-pager]"));
    }
}
