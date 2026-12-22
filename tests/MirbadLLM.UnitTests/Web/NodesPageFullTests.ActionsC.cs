using Bunit;
using MirbadLLM.Core;
using MirbadLLM.Web.Api;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;
using NodeRow = MirbadLLM.Web.Components.Pages.Nodes.NodeRow;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707, CA2000, xUnit1051 // underscore test names; the context owns what it renders; the real services take no test token.

/// <summary>
/// Phase 6, actions package: the node dialogs and the row menu inside <see cref="CScope"/> (option C), over the same real
/// services as the rest of this class. Nodes and the node page are rebuilt in wave 2; until then these tests are the proof
/// of the option C look and of the promises the parts keep there (changes.md 6.4-6.6, 6.9, 6.11, 6.28; XC-03, 05, 06).
/// </summary>
public sealed partial class NodesPageFullTests
{
    [Fact]
    public async Task C_Approve_DrawsOptionC_AndARefusalStaysInTheDialogInPlainWords()
    {
        Setup();
        await PendingAsync("pc-office");
        var dialogs = RenderDialogs(NodeAction.Approve, await RowAsync("pc-office"));

        var dialog = dialogs.Cut.Find("[data-testid=node-approve]");
        Assert.Contains("c-dlg", dialog.ClassName, StringComparison.Ordinal);
        Assert.Equal("Approve pc-office", Text(dialogs.Cut, "node-approve-confirm"));
        Assert.Contains("c-kv", dialogs.Cut.Find("[data-testid=node-approve-facts]").ClassName, StringComparison.Ordinal);

        var second = await Admin.CreateJoinTokenAsync(new JoinTokenCreateRequest { NodeId = "pc-office", Password = Password }, TestCaller);
        await EnrollAsync(second.Token, "pc-office");
        dialogs.Cut.ClickAt("[data-testid=node-approve-confirm]");

        dialogs.Cut.WaitForAssertion(() => Assert.Contains("enrolled again with another key", Text(dialogs.Cut, "node-approve-refusal"), StringComparison.Ordinal), Wait);
        Assert.Empty(dialogs.Cut.FindAll("[data-testid=node-action-error]")); // the classic callout is not drawn twice
        Assert.Equal("true", dialogs.Cut.Find("[data-testid=node-approve]").GetAttribute("data-open"));
        Assert.Null(dialogs.Done);
    }

    [Fact]
    public async Task C_Revoke_SaysWhyItsConfirmIsOff_AndReportsTheOutcome()
    {
        Setup();
        await Nodes.UpsertAsync(Approved("pc-office"));
        await Models.UpsertAsync(Placed("qwen", "pc-office"));
        await Models.UpsertAsync(Placed("gemma", "pc-office"));
        _cache.Set(Live("pc-office", NodeState.Online));
        var dialogs = RenderDialogs(NodeAction.Revoke, await RowAsync("pc-office"), [Placed("qwen", "pc-office"), Placed("gemma", "pc-office")]);
        var cut = dialogs.Cut;

        Assert.Equal("Off until the box is ticked and pc-office is typed", Text(cut, "node-revoke-why"));
        Assert.True(cut.Find("[data-testid=node-revoke-confirm]").HasAttribute("disabled"));
        Assert.Contains("c-btn--confirm-danger", cut.Find("[data-testid=node-revoke-confirm]").ClassName, StringComparison.Ordinal);
        cut.ChangeAt("[data-testid=node-revoke-unplace]", true);
        Assert.Equal("Off until pc-office is typed", Text(cut, "node-revoke-why"));
        InputAt(cut, "[data-testid=node-revoke-typed]", "pc-office");
        Assert.Empty(cut.FindAll("[data-testid=node-revoke-why]"));
        Assert.Equal("Revoke pc-office", Text(cut, "node-revoke-confirm"));

        cut.ClickAt("[data-testid=node-revoke-confirm]");
        cut.WaitForAssertion(() => Assert.NotNull(dialogs.Done), Wait);
        Assert.Equal(Tone.Ready, dialogs.Done!.Outcome!.Tone);
        Assert.Contains("unplaced gemma, qwen", dialogs.Done.Message, StringComparison.Ordinal);
        Assert.True((await Nodes.GetAsync("pc-office"))!.Revoked);
    }

    [Fact]
    public async Task C_Drain_ListsWhatKeepsServing_AndItsMessageIsAWarning()
    {
        Setup();
        await Nodes.UpsertAsync(Approved("pc-office"));
        _cache.Set(Live("pc-office", NodeState.Online) with
        {
            Runtimes = [new NodeModelRuntime { ModelId = "qwen", NodeId = "pc-office", State = ModelState.Ready }],
        });
        var dialogs = RenderDialogs(NodeAction.Drain, await RowAsync("pc-office"));

        Assert.Contains("qwen", Text(dialogs.Cut, "node-drain-facts"), StringComparison.Ordinal);
        Assert.Equal("models/qwen/overview", dialogs.Cut.Find("[data-testid=node-drain-facts] a").GetAttribute("href"));
        dialogs.Cut.ClickAt("[data-testid=node-drain-confirm]");
        dialogs.Cut.WaitForAssertion(() => Assert.NotNull(dialogs.Done), Wait);
        // changes.md 6.6: the message takes the tone of the outcome; draining is done with a caveat.
        Assert.Equal(Tone.Busy, dialogs.Done!.Outcome!.Tone);
        Assert.True((await Nodes.GetAsync("pc-office"))!.Draining);
    }

    [Fact]
    public async Task C_RePair_HasOneName_AndShowsTheCommandWithTheTokenApart()
    {
        Setup();
        await Nodes.UpsertAsync(Approved("pc-office"));
        _cache.Set(Live("pc-office", NodeState.Online));
        var dialogs = RenderDialogs(NodeAction.Rekey, await RowAsync("pc-office"));
        var cut = dialogs.Cut;

        Assert.Contains("c-dlg--wide", cut.Find("[data-testid=node-rekey]").ClassName, StringComparison.Ordinal);
        Assert.Equal("Create re-pair command", Text(cut, "node-rekey-confirm"));
        Assert.False(VisibleWords(cut).Contains("rekey", StringComparison.OrdinalIgnoreCase), "a label says rekey before the token");

        cut.ClickAt("[data-testid=node-rekey-confirm]");
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=node-rekey-command]")), Wait);
        Assert.Contains("works until it expires", cut.Find("[data-testid=node-rekey] footer").TextContent, StringComparison.Ordinal);
        // The token sits apart, in the secret box, with its own Copy; the command at a prompt carries no token.
        Assert.NotNull(cut.Find(".c-secret [data-testid=node-rekey-command-token]"));
        Assert.Equal("true", cut.Find("[data-testid=node-rekey-command-mode-prompt]").GetAttribute("aria-pressed"));
        Assert.Contains("Re-pair token", cut.Find("[data-testid=node-rekey-command] .c-lbl").TextContent, StringComparison.Ordinal);
        Assert.False(VisibleWords(cut).Contains("rekey", StringComparison.OrdinalIgnoreCase), "a label says rekey beside the command");
        cut.ClickAt("[data-testid=node-rekey-command-mode-inline]");
        Assert.Equal("true", cut.Find("[data-testid=node-rekey-command-mode-inline]").GetAttribute("aria-pressed"));
        Assert.NotNull(cut.Find("[data-testid=node-rekey-command-linux]"));
    }

    [Fact]
    public async Task C_WithdrawToken_AsksFirst_ThenSaysWhichOfItsTwoOutcomes()
    {
        Setup();
        await Admin.CreateJoinTokenAsync(new JoinTokenCreateRequest { NodeId = "pc-new", Password = Password }, TestCaller);
        var dialogs = RenderDialogs(NodeActionRequest.WithdrawToken("pc-new", "Office PC"));
        var cut = dialogs.Cut;

        Assert.Equal("Withdraw the join token for Office PC?", cut.Find("[data-testid=node-withdraw] h2").TextContent);
        Assert.Equal("Keep the token", Text(cut, "node-withdraw-cancel"));
        Assert.Contains("c-btn--confirm-danger", cut.Find("[data-testid=node-withdraw-confirm]").ClassName, StringComparison.Ordinal);
        Assert.Contains(await Nodes.ListJoinTokensAsync(), t => t.NodeId == "pc-new" && t.UsedAt is null && t.ExpiresAt > _time.GetUtcNow());

        cut.ClickAt("[data-testid=node-withdraw-confirm]");
        cut.WaitForAssertion(() => Assert.NotNull(dialogs.Done), Wait);
        Assert.Equal(Outcome.Ok("The join token for pc-new was withdrawn; it no longer works."), dialogs.Done!.Outcome);
        Assert.False(dialogs.Done.Removed);

        dialogs.Done = null;
        dialogs.Open(NodeActionRequest.WithdrawToken("pc-new"));
        cut.ClickAt("[data-testid=node-withdraw-confirm]");
        cut.WaitForAssertion(() => Assert.NotNull(dialogs.Done), Wait);
        Assert.Equal(Outcome.Warn("No unused join token was left for pc-new."), dialogs.Done!.Outcome);
    }

    [Fact]
    public async Task C_RowMenu_KeepsRotateWithItsReason_OffersServicesAndAddModel_AndAPendingRowHasNoApprove()
    {
        Setup();
        await Nodes.UpsertAsync(Approved("pc-office"));
        _cache.Set(Live("pc-office", NodeState.Offline));
        var menu = RenderMenu(await RowAsync("pc-office"), canRotate: true);

        var rotate = menu.Find("[data-testid=nodes-rotate-pc-office]");
        Assert.Equal("span", rotate.LocalName);
        Assert.Contains("c-off", rotate.ClassName, StringComparison.Ordinal);
        Assert.Equal("Rotate certificate: the node must be reachable", rotate.TextContent.Trim());
        Assert.Equal("services?node=pc-office", menu.Find("[data-testid=nodes-services-pc-office]").GetAttribute("href"));
        Assert.Equal("models/new?node=pc-office", menu.Find("[data-testid=nodes-add-model-pc-office]").GetAttribute("href"));
        Assert.Contains("c-danger-item", menu.Find("[data-testid=nodes-revoke-pc-office]").ClassName, StringComparison.Ordinal);
        Assert.Equal("Re-pair…", menu.Find("[data-testid=nodes-rekey-pc-office]").TextContent.Trim());

        _cache.Set(Live("pc-office", NodeState.Online));
        var noService = RenderMenu(await RowAsync("pc-office"), canRotate: false);
        Assert.Equal("Rotate certificate: certificate rotation does not run on this master", Text(noService, "nodes-rotate-pc-office"));

        await PendingAsync("pc-new");
        var pending = RenderMenu(await RowAsync("pc-new"), canRotate: true);
        Assert.Empty(pending.FindAll("[data-testid=nodes-approve-pc-new]"));
        Assert.NotNull(pending.Find("[data-testid=nodes-reject-pc-new]"));
        Assert.NotNull(pending.Find("[data-testid=nodes-rekey-pc-new]"));
        Assert.Empty(pending.FindAll("[data-testid=nodes-services-pc-new]"));
    }

    [Fact]
    public async Task C_Inline_TheBarAndTheCertificateCard_SayEachConditionBesideItsButton()
    {
        Setup(loginEnabled: false);
        await Nodes.UpsertAsync(Approved("pc-office"));
        _cache.Set(Live("pc-office", NodeState.Online));
        var row = await RowAsync("pc-office");
        NodeActionRequest? picked = null;

        var bar = _ctx.Render<CScope>(p => p.AddChildContent<NodeRowMenu>(m => m
            .Add(x => x.Row, row).Add(x => x.Inline, true).Add(x => x.CanRotate, true).Add(x => x.TestIdPrefix, "node")
            .Add(x => x.Models, [Placed("qwen", "pc-office"), Placed("gemma", "pc-office")]).Add(x => x.OnPick, r => picked = r)));
        // Login off: Re-pair and Revoke stay, off, with the reason beside them (XC-06); Drain and Rotate still work.
        Assert.Equal("Needs admin login", Text(bar, "node-rekey-pc-office-why"));
        Assert.Equal("Needs admin login", Text(bar, "node-revoke-pc-office-why"));
        Assert.True(bar.Find("[data-testid=node-revoke-pc-office]").HasAttribute("disabled"));
        bar.ClickAt("[data-testid=node-rotate-pc-office]");
        Assert.Equal(NodeAction.RotateCertificate, picked!.Action);

        var card = _ctx.Render<CScope>(p => p.AddChildContent<NodeRowMenu>(m => m
            .Add(x => x.Row, row).Add(x => x.Inline, true).Add(x => x.CanRotate, true).Add(x => x.TestIdPrefix, "node-cert")
            .Add(x => x.Only, [NodeAction.RotateCertificate, NodeAction.Rekey])));
        Assert.Equal(2, card.FindAll("button").Count);
        Assert.NotNull(card.Find("[data-testid=node-cert-rotate-pc-office]"));
        Assert.NotNull(card.Find("[data-testid=node-cert-rekey-pc-office]"));

        // A join token was made for pc-new, and its agent has not enrolled: no key to pin yet.
        await Nodes.UpsertAsync(new NodeRecord { Id = "pc-new", Uid = "pc-new-uid", Address = "https://pc-new.lan:9443" });
        var notEnrolled = await RowAsync("pc-new");
        var pendingBar = _ctx.Render<CScope>(p => p.AddChildContent<NodeRowMenu>(m => m
            .Add(x => x.Row, notEnrolled).Add(x => x.Inline, true).Add(x => x.TestIdPrefix, "node")));
        Assert.Equal("Not enrolled", Text(pendingBar, "node-approve-open-why"));
        Assert.NotNull(pendingBar.Find("[data-testid=node-reject-pc-new]"));
        Assert.Empty(pendingBar.FindAll("[data-testid=node-drain-pc-new]"));
    }

    [Fact]
    public async Task C_Inline_RevokeCarriesItsCondition_WhenLoginIsOn()
    {
        Setup();
        await Nodes.UpsertAsync(Approved("pc-office"));
        _cache.Set(Live("pc-office", NodeState.Online));
        var row = await RowAsync("pc-office");
        var bar = _ctx.Render<CScope>(p => p.AddChildContent<NodeRowMenu>(m => m
            .Add(x => x.Row, row).Add(x => x.Inline, true).Add(x => x.TestIdPrefix, "node")
            .Add(x => x.Models, [Placed("qwen", "pc-office"), Placed("gemma", "pc-office")])));
        Assert.Equal("also unplaces its 2 models", Text(bar, "node-revoke-condition-pc-office"));
        Assert.False(bar.Find("[data-testid=node-revoke-pc-office]").HasAttribute("disabled"));
        Assert.Null(NodeActionRules.RevokeCondition(row, []));
    }

    private async Task<NodeRow> RowAsync(string id) =>
        MirbadLLM.Web.Components.Pages.Nodes.Merge(await Nodes.GetAsync(id), _cache.GetNode(id), []);

    private IRenderedComponent<CScope> RenderMenu(NodeRow row, bool canRotate) =>
        _ctx.Render<CScope>(p => p.AddChildContent<NodeRowMenu>(m => m.Add(x => x.Row, row).Add(x => x.CanRotate, canRotate)));

    private Host RenderDialogs(NodeAction action, NodeRow row, IReadOnlyList<ModelDefinition>? models = null) =>
        RenderDialogs(new NodeActionRequest(action, row), models);

    private Host RenderDialogs(NodeActionRequest request, IReadOnlyList<ModelDefinition>? models = null)
    {
        var host = new Host { Request = request };
        host.Cut = _ctx.Render<CScope>(p => p.AddChildContent<NodeActionDialogs>(d => d
            .Add(x => x.Request, request).Add(x => x.Caller, TestCaller).Add(x => x.Models, models)
            .Add(x => x.RequestChanged, r => host.Request = r).Add(x => x.OnDone, r => host.Done = r)));
        host.Models = models;
        host.Caller = TestCaller;
        return host;
    }

    /// <summary>Everything the dialog shows in words, without the command lines and the token (product text, not labels).</summary>
    private static string VisibleWords(IRenderedComponent<CScope> cut)
    {
        string all = cut.Find("dialog").TextContent;
        foreach (var code in cut.FindAll("dialog pre, dialog .c-secret"))
        {
            all = all.Replace(code.TextContent, "", StringComparison.Ordinal);
        }

        return all;
    }

    /// <summary>The page's side of the dialogs: what it was told.</summary>
    private sealed class Host
    {
        public IRenderedComponent<CScope> Cut { get; set; } = null!;

        public NodeActionRequest? Request { get; set; }

        public NodeActionResult? Done { get; set; }

        public IReadOnlyList<ModelDefinition>? Models { get; set; }

        public NodeApiCaller Caller { get; set; } = null!;

        /// <summary>Opens another action, as a page does by setting <c>Request</c>.</summary>
        public void Open(NodeActionRequest request)
        {
            Request = request;
            var models = Models;
            var caller = Caller;
            Cut.Render(p => p.AddChildContent<NodeActionDialogs>(d => d
                .Add(x => x.Request, request).Add(x => x.Caller, caller).Add(x => x.Models, models)
                .Add(x => x.RequestChanged, r => Request = r).Add(x => x.OnDone, r => Done = r)));
        }
    }
}
