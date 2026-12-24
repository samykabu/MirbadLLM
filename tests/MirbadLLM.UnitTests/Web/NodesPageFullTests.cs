using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Audit;
using MirbadLLM.Orchestration.Nodes;
using MirbadLLM.Orchestration.Pki;
using MirbadLLM.Pki;
using MirbadLLM.UnitTests.Orchestration.Fakes;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Api;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;
using MirbadLLM.Web.Enrollment;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707, CA2000, xUnit1051 // underscore test names; the context owns the services it is given; the real services take no test token.

/// <summary>
/// MN-117: the complete Nodes page and node detail (design §12.1), rendered with bUnit over the real
/// <see cref="NodeAdminService"/> (MN-102), <see cref="JsonNodeRegistry"/>, <see cref="JsonModelRegistry"/>,
/// <see cref="JsonlAuditLog"/> (MN-116), <see cref="AdminReauthenticator"/> and <see cref="EnrollmentService"/>; only the
/// live status cache, the metrics history and the fencing coordinator are hand-written fakes. Covers the Add node
/// dialog (token, per-OS commands with a prompt variant, copy, live wait, approve with the pin, reject), the row "⋯"
/// menu actions (approve, reject, drain / undrain, rekey, revoke with typed confirmation and admin re-auth), the detail
/// tabs (GPUs, Models, Operations, Recent commands, Certificates with CA rotation, Settings) and the single-DGX view.
/// </summary>
public sealed partial class NodesPageFullTests : IAsyncDisposable
{
    private const string Password = "correct horse battery staple";
    private const string AgentIp = "192.0.2.50";

    // Generous: the real registries do file I/O and the suite shares the machine with other suites.
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(15);

    private static readonly NodeApiCaller TestCaller = new("admin:test", "test-client") { User = TestAdmin.User };

    private readonly string _root = Path.Combine(Path.GetTempPath(), "mirbadllm-nodes-ui-" + Guid.NewGuid().ToString("N"));
    private readonly ManualTimeProvider _time = new();
    // One CA for the class: creating one per test costs more than the rest of the test, and nothing here changes it.
    private static readonly CertificateAuthority SharedCa = CertificateAuthority.Create();
    private readonly CertificateAuthority _ca = SharedCa;
    private readonly FakeCache _cache = new();
    private readonly FakeMetricsHistory _history = new();
    private readonly BunitContext _ctx = new();
    private BunitJSModuleInterop? _module;
    private BunitAuthorizationContext? _auth;
    private JsonNodeRegistry? _nodes;
    private JsonModelRegistry? _models;
    private JsonlAuditLog? _audit;
    private GatedNodeRegistry? _gatedNodes;

    private string DataDir => Path.Combine(_root, "data");

    private JsonNodeRegistry Nodes => _nodes ??= new JsonNodeRegistry(Options.Create(new MirbadLLMOptions { DataPath = DataDir }), _time);

    private JsonModelRegistry Models => _models ??= new JsonModelRegistry(Options.Create(new MirbadLLMOptions { DataPath = DataDir }));

    private JsonlAuditLog Audit => _audit ??= new JsonlAuditLog(Path.Combine(DataDir, "audit"), _time);

    private NodeAdminService Admin => _ctx.Services.GetRequiredService<NodeAdminService>();

    public async ValueTask DisposeAsync()
    {
        await _ctx.DisposeAsync();
        _nodes?.Dispose();
        _models?.Dispose();
        _audit?.Dispose();
        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch (IOException)
        {
            // Best effort.
        }
    }

    // ---------- Add node (its own page since phase 6: /add-node) ----------

    [Fact]
    public async Task AddNode_CreatesTheToken_ShowsPromptAndOneLineCommands_WaitsLive_AndApprovesThePinnedKey()
    {
        Setup();
        var cut = RenderAddNode();

        // Nothing can be created before an id is typed, and the button says why (XC-06).
        Assert.True(cut.Find("[data-testid=add-node-confirm]").HasAttribute("disabled"));
        Assert.Equal("Type a node id", Text(cut, "add-node-confirm-why"));

        // The id is checked as it is typed.
        InputAt(cut, "[data-testid=add-node-id]", "PC Office");
        Assert.Contains("lower-case letters", Text(cut, "add-node-id-error"), StringComparison.Ordinal);
        InputAt(cut, "[data-testid=add-node-id]", "pc-office");
        Assert.Empty(cut.FindAll("[data-testid=add-node-id-error]"));
        InputAt(cut, "[data-testid=add-node-name]", "Office PC");
        cut.ChangeAt("[data-testid=add-node-ttl]", "30");
        cut.ClickAt("[data-testid=add-node-confirm]");

        // The command: a token prompt by default, the token beside it; the one-line form carries it in the environment.
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=add-node-command]")), Wait);
        string token = Text(cut, "add-node-command-token");
        Assert.Matches("^[A-Za-z0-9_-]{43}$", token);
        string prompt = Text(cut, "add-node-command-linux-prompt");
        Assert.StartsWith("sudo ./install-agent.sh --node-id pc-office --enroll-url https://", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain(token, prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("MIRBADLLM_JOIN_TOKEN", prompt, StringComparison.Ordinal);
        Assert.Contains("--ca-hash sha256:", prompt, StringComparison.Ordinal);
        Assert.Contains("(in 30 min)", Text(cut, "add-node-command-expires"), StringComparison.Ordinal);
        Assert.StartsWith("sha256:", Text(cut, "add-node-command-ca-hash"), StringComparison.Ordinal);
        Assert.Contains("Windows and macOS", Text(cut, "add-node-command-os-note"), StringComparison.Ordinal);
        Assert.NotNull(cut.Find("[data-testid=add-node-waiting]"));
        // The three steps side by side; the stepper says what each one decided (changes.md 6.26), the expiry is in step 2's header.
        Assert.Equal("pc-office · token for 30 minutes", cut.Find("[data-testid=add-node-step-details] span").TextContent);
        Assert.Contains("c-done", cut.Find("[data-testid=add-node-step-details]").ClassName, StringComparison.Ordinal);
        Assert.StartsWith("waiting for the agent · 30 min left", cut.Find("[data-testid=add-node-step-join] span").TextContent, StringComparison.Ordinal);
        Assert.Contains("in 30 min", Text(cut, "add-node-expiry"), StringComparison.Ordinal);
        Assert.Equal("pc-office", Text(cut, "add-node-details-id"));

        cut.ClickAt("[data-testid=add-node-command-mode-inline]");
        string inline = Text(cut, "add-node-command-linux");
        Assert.Equal($"sudo MIRBADLLM_JOIN_TOKEN='{token}' {prompt["sudo ".Length..]}", inline);

        // Copy sends the exact text.
        cut.ClickAt("[data-testid=add-node-command-linux-copy]");
        Assert.Equal(inline, _module!.Invocations["copyText"][^1].Arguments[0]);

        // The token is never in the URL.
        Assert.DoesNotContain(token, _ctx.Services.GetRequiredService<NavigationManager>().Uri, StringComparison.Ordinal);

        // The agent enrolls with it; the page moves on to approval and shows what to check.
        _time.Advance(TimeSpan.FromSeconds(20));
        string pin = await EnrollAsync(token, "pc-office");
        cut.ClickAt("[data-testid=add-node-check]");
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=add-node-enrolled]")), Wait);
        Assert.Equal(Spki.ToDisplayFingerprint(pin), Text(cut, "add-node-facts-fingerprint"));
        Assert.Equal(AgentIp, Text(cut, "add-node-facts-from"));
        Assert.Contains("Ubuntu 24.04 LTS · amd64", Text(cut, "add-node-facts-os"), StringComparison.Ordinal);
        Assert.Equal("1 × NVIDIA GeForce RTX 4060 Ti 16.0 GiB", Text(cut, "add-node-facts-gpus"));
        // The used token is not shown again.
        Assert.DoesNotContain(token, cut.Markup, StringComparison.Ordinal);
        Assert.Equal("Token used", Text(cut, "add-node-expiry"));

        // Approve opens the shared confirmation (the one Nodes uses), which pins the key it shows.
        cut.ClickAt("[data-testid=add-node-approve]");
        Assert.Equal("true", cut.Find("[data-testid=node-approve]").GetAttribute("data-open"));
        Assert.Equal(Spki.ToDisplayFingerprint(pin), Text(cut, "node-approve-facts-fingerprint"));
        cut.ClickAt("[data-testid=node-approve-confirm]");

        cut.WaitForAssertion(() => Assert.Contains("is approved", Text(cut, "add-node-status"), StringComparison.Ordinal), Wait);
        // MO-16: the result of approving links to Add model on that node, and to the node.
        Assert.Equal("models/new?node=pc-office", cut.Find("[data-testid=add-node-status-add-model]").GetAttribute("href"));
        Assert.Equal("nodes/pc-office", cut.Find("[data-testid=add-node-status-open]").GetAttribute("href"));
        Assert.Contains("key pinned", cut.Find("[data-testid=add-node-step-approve] span").TextContent, StringComparison.Ordinal);
        NodeRecord record = (await Nodes.GetAsync("pc-office"))!;
        Assert.True(record.Approved);
        Assert.True(Spki.PinEquals(pin, record.CertSpkiSha256!));
        Assert.Equal("Office PC", record.DisplayName);

        // Audit lines for both steps, none holding the token.
        var lines = await Audit.ReadAsync(new AuditQuery { NodeId = "pc-office" });
        Assert.Contains(lines, l => l.Action == AuditActions.NodeJoinToken && l.Result == AuditResults.Succeeded);
        Assert.Contains(lines, l => l.Action == AuditActions.NodeApprove && l.Result == AuditResults.Succeeded);
        string auditText = string.Concat(Directory.GetFiles(Path.Combine(DataDir, "audit")).Select(File.ReadAllText));
        Assert.DoesNotContain(token, auditText, StringComparison.Ordinal);
        Assert.DoesNotContain(Password, auditText, StringComparison.Ordinal);

        // Add another node: an empty form again.
        cut.ClickAt("[data-testid=add-node-another]");
        cut.WaitForAssertion(() => Assert.Equal("", cut.Find("[data-testid=add-node-id]").GetAttribute("value") ?? ""), Wait);
        Assert.Empty(cut.FindAll("[data-testid=add-node-status]"));
    }

    [Fact]
    public async Task AddNode_AnonymousSession_IsRefusedInPlace()
    {
        Setup();
        _auth!.SetNotAuthorized();
        var cut = RenderAddNode();
        InputAt(cut, "[data-testid=add-node-id]", "pc-office");

        cut.ClickAt("[data-testid=add-node-confirm]");

        cut.WaitForAssertion(() => Assert.Contains("Sign in to the portal", Text(cut, "add-node-error"), StringComparison.Ordinal), Wait);
        Assert.Empty(cut.FindAll("[data-testid=add-node-command]"));
        Assert.Empty(cut.FindAll("[data-testid=add-node-password]"));
        Assert.Empty(await Nodes.ListJoinTokensAsync());
        Assert.Contains(await Audit.ReadAsync(new AuditQuery { NodeId = "pc-office" }),
            l => l.Action == AuditActions.NodeJoinToken && l.Result == AuditResults.Refused && l.ErrorCode == ErrorCodes.ReauthenticationFailed);
    }

    [Fact]
    public async Task AddNode_IdCheck_RefusesEnrolledRevokedAndReservedIds_AndATakenIdLinksToItsNode()
    {
        Setup();
        await Nodes.UpsertAsync(Approved("dgx"));
        await Nodes.UpsertAsync(Approved("old"));
        await Nodes.RevokeAsync("old");
        var existing = await Nodes.ListAsync();

        Assert.Contains("already enrolled", AddNode.IdRefusal("dgx", existing), StringComparison.Ordinal);
        Assert.Contains("revoked", AddNode.IdRefusal("old", existing), StringComparison.Ordinal);
        Assert.Contains("reserved", AddNode.IdRefusal("join-tokens", existing), StringComparison.Ordinal);
        Assert.NotNull(AddNode.IdRefusal("-bad", existing));
        Assert.NotNull(AddNode.IdRefusal(new string('a', 41), existing));
        Assert.Null(AddNode.IdRefusal("pc-office", existing));

        var cut = RenderAddNode();
        InputAt(cut, "[data-testid=add-node-id]", "dgx");
        // The page reads the registry when it opens; the check applies as soon as that read is in.
        cut.WaitForAssertion(() => Assert.Contains("use Re-pair", Text(cut, "add-node-id-error"), StringComparison.Ordinal), Wait);
        // A taken id links to the node, where Re-pair is (changes.md 6.29).
        Assert.Equal("nodes/dgx", cut.Find("[data-testid=add-node-id-open]").GetAttribute("href"));
        Assert.Contains("use Re-pair. Open dgx", Text(cut, "add-node-id-error"), StringComparison.Ordinal);
        Assert.True(cut.Find("[data-testid=add-node-confirm]").HasAttribute("disabled"));
        Assert.Equal("The node id is taken", Text(cut, "add-node-confirm-why"));

        // A revoked id is refused without a link: that node cannot be re-paired.
        InputAt(cut, "[data-testid=add-node-id]", "old");
        Assert.Contains("revoked", Text(cut, "add-node-id-error"), StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=add-node-id-open]"));
    }

    [Fact]
    public async Task AddNode_IdCheck_WaitsForTheRegistryRead_SoATakenIdNeverLooksFree()
    {
        // W8 review (MN-128): the check ran against an empty list until the dialog's read finished.
        _gatedNodes = new GatedNodeRegistry(Nodes);
        Setup();
        await Nodes.UpsertAsync(Approved("dgx"));

        _gatedNodes.Hold();
        var cut = _ctx.Render<AddNode>();
        InputAt(cut, "[data-testid=add-node-id]", "dgx");

        Assert.Equal(["Details", "Join command", "Approve"], cut.FindAll("[data-testid=add-node-steps] li b").Select(b => b.TextContent).ToArray());
        Assert.Equal("step", cut.Find("[data-testid=add-node-steps] li div").GetAttribute("aria-current"));
        Assert.NotNull(cut.Find("[data-testid=add-node-id-checking]"));
        Assert.Empty(cut.FindAll("[data-testid=add-node-id-error]"));
        Assert.True(cut.Find("[data-testid=add-node-confirm]").HasAttribute("disabled"));

        _gatedNodes.Release();
        cut.WaitForAssertion(() => Assert.Contains("use Re-pair", Text(cut, "add-node-id-error"), StringComparison.Ordinal), Wait);
        Assert.Empty(cut.FindAll("[data-testid=add-node-id-checking]"));
        Assert.True(cut.Find("[data-testid=add-node-confirm]").HasAttribute("disabled"));
        Assert.Empty(await Nodes.ListJoinTokensAsync());
    }

    [Fact]
    public void AddNode_WithoutAdminLogin_SaysSoUpFront_AndCannotCreateAToken()
    {
        Setup(loginEnabled: false);
        var cut = RenderAddNode();
        InputAt(cut, "[data-testid=add-node-id]", "pc-office");

        Assert.NotNull(cut.Find("[data-testid=add-node-login-disabled]"));
        Assert.Empty(cut.FindAll("[data-testid=add-node-password]"));
        Assert.True(cut.Find("[data-testid=add-node-confirm]").HasAttribute("disabled"));
        Assert.Equal("Admin login: off", Text(cut, "add-node-confirm-why"));

        // Nodes says it before the page opens (changes.md 6.8): Add node is off with the reason beside it.
        var list = RenderList();
        Assert.True(list.Find("[data-testid=nodes-add]").HasAttribute("disabled"));
        Assert.Equal("Needs admin login: off", Text(list, "nodes-add-why"));
        Assert.NotNull(list.Find("[data-testid=nodes-login-off]"));
    }

    [Fact]
    public void Nodes_AddNode_IsALinkToItsPage_WithTheLoginRequirementBesideIt()
    {
        Setup();
        var list = RenderList();

        Assert.Equal("add-node", list.Find("[data-testid=nodes-add]").GetAttribute("href"));
        Assert.Equal("Needs admin login: on", Text(list, "nodes-add-login"));
        Assert.Empty(list.FindAll("[data-testid=nodes-login-off]"));
    }

    [Fact]
    public async Task AddNode_WithdrawToken_AsksFirst_ThenExpiresItOnTheMaster()
    {
        Setup();
        var cut = RenderAddNode();
        InputAt(cut, "[data-testid=add-node-id]", "pc-office");
        cut.ClickAt("[data-testid=add-node-confirm]");
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=add-node-command-token]")), Wait);
        string token = Text(cut, "add-node-command-token");

        // FL-10: Withdraw token opens a confirmation; nothing is withdrawn until it is confirmed.
        cut.ClickAt("[data-testid=add-node-withdraw]");
        Assert.Equal("true", cut.Find("[data-testid=node-withdraw]").GetAttribute("data-open"));
        Assert.Contains(await Nodes.ListJoinTokensAsync(), t => t.NodeId == "pc-office" && t.UsedAt is null && t.ExpiresAt > _time.GetUtcNow());
        cut.ClickAt("[data-testid=node-withdraw-confirm]");

        cut.WaitForAssertion(() => Assert.Contains("withdrawn", Text(cut, "add-node-status"), StringComparison.Ordinal), Wait);
        Assert.Contains("c-callout--ok", cut.Find("[data-testid=add-node-status]").ClassName, StringComparison.Ordinal);
        Assert.Equal(JoinTokenConsumeOutcome.Expired, (await Nodes.TryConsumeJoinTokenAsync(token, "pc-office")).Outcome);
        // The page is back at step 1 and the token is gone from it.
        Assert.NotNull(cut.Find("[data-testid=add-node-id]"));
        Assert.DoesNotContain(token, cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AddNode_Reject_AsksFirst_ThenRemovesThePendingNode()
    {
        Setup();
        var cut = RenderAddNode();
        InputAt(cut, "[data-testid=add-node-id]", "pc-office");
        cut.ClickAt("[data-testid=add-node-confirm]");
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=add-node-command-token]")), Wait);
        _time.Advance(TimeSpan.FromSeconds(20));
        await EnrollAsync(Text(cut, "add-node-command-token"), "pc-office");
        cut.ClickAt("[data-testid=add-node-check]");
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=add-node-enrolled]")), Wait);

        // FL-10: the same Reject confirmation as on Nodes; the node stays until it is confirmed.
        cut.ClickAt("[data-testid=add-node-reject]");
        Assert.Equal("true", cut.Find("[data-testid=node-reject]").GetAttribute("data-open"));
        Assert.NotNull(await Nodes.GetAsync("pc-office"));
        cut.ClickAt("[data-testid=node-reject-confirm]");

        cut.WaitForAssertion(() => Assert.Contains("rejected", Text(cut, "add-node-status"), StringComparison.Ordinal), Wait);
        Assert.Contains("c-callout--warn", cut.Find("[data-testid=add-node-status]").ClassName, StringComparison.Ordinal);
        Assert.Null(await Nodes.GetAsync("pc-office"));
    }

    [Fact]
    public async Task AddNode_ANodeApprovedElsewhere_EndsThePageAsApproved_WithItsNextSteps()
    {
        // cov 107, missed 24: the page looks for the enrolment and moves on by itself when the node was approved elsewhere.
        Setup();
        var cut = RenderAddNode();
        InputAt(cut, "[data-testid=add-node-id]", "pc-office");
        cut.ClickAt("[data-testid=add-node-confirm]");
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=add-node-waiting]")), Wait);
        Assert.Contains("looks every 2 s", Text(cut, "add-node-waiting"), StringComparison.Ordinal);
        _time.Advance(TimeSpan.FromSeconds(20));
        await EnrollAsync(Text(cut, "add-node-command-token"), "pc-office");
        await Nodes.UpdateAsync("pc-office", n => n with { Approved = true }); // another tab, or the API

        cut.ClickAt("[data-testid=add-node-check]");

        cut.WaitForAssertion(() => Assert.Contains("pc-office is approved.", Text(cut, "add-node-status"), StringComparison.Ordinal), Wait);
        Assert.Contains("c-callout--ok", cut.Find("[data-testid=add-node-status]").ClassName, StringComparison.Ordinal);
        Assert.Equal("nodes/pc-office", cut.Find("[data-testid=add-node-status-open]").GetAttribute("href"));
        Assert.Contains("node=pc-office", cut.Find("[data-testid=add-node-status-add-model]").GetAttribute("href"), StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=add-node-waiting]"));
    }

    [Fact]
    public void AddNode_AnExpiredToken_OffersANewOne_WithTheSameDetails()
    {
        Setup();
        var cut = RenderAddNode();
        InputAt(cut, "[data-testid=add-node-id]", "pc-office");
        cut.ChangeAt("[data-testid=add-node-ttl]", "10");
        cut.ClickAt("[data-testid=add-node-confirm]");
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=add-node-command-token]")), Wait);
        string first = Text(cut, "add-node-command-token");

        _time.Advance(TimeSpan.FromMinutes(11));
        cut.ClickAt("[data-testid=add-node-check]");

        // changes.md 6.27: the expired command is not shown; a new token keeps the details from step 1.
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=add-node-expired]")), Wait);
        Assert.DoesNotContain(first, cut.Markup, StringComparison.Ordinal);
        Assert.Contains("c-fail", cut.Find("[data-testid=add-node-step-join]").ClassName, StringComparison.Ordinal);
        Assert.Equal("Token expired", Text(cut, "add-node-expiry"));

        cut.ClickAt("[data-testid=add-node-new-token]");
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=add-node-command-token]")), Wait);
        Assert.NotEqual(first, Text(cut, "add-node-command-token"));
        Assert.Equal("pc-office", Text(cut, "add-node-details-id"));
        Assert.Contains("(in 10 min)", Text(cut, "add-node-command-expires"), StringComparison.Ordinal);
    }

    // ---------- Row menu: approve, reject, drain, revoke, rekey ----------

    [Fact]
    public async Task AgentUpdates_TheAutomaticSwitchStaysVisible_WhenEveryAgentIsCurrent_OnAndOff()
    {
        // No node runs another build: the switch is still there, so automatic updates can be turned on (and off) any time.
        Setup();
        await PendingAsync("pc-office");
        var cut = RenderList();

        // Option C's "Agents" line on top of the node table: the setting in words and the button that changes it.
        Assert.Equal("Automatic agent updates: Off", Text(cut, "agent-updates-automatic-state"));
        Assert.Equal("Turn on…", Text(cut, "agent-updates-automatic"));

        Assert.Empty(cut.FindAll("[data-testid=agent-updates-password]"));
        Assert.False(cut.Find("[data-testid=agent-updates-automatic]").HasAttribute("disabled"));
        // The switch asks first (changes.md 6.4): nothing changes until the confirmation, and Keep it off leaves it off.
        cut.ClickAt("[data-testid=agent-updates-automatic]");
        Assert.Equal("true", cut.Find("[data-testid=agent-updates-confirm-automatic]").GetAttribute("data-open"));
        Assert.Contains("one node at a time", Text(cut, "agent-updates-confirm-automatic"), StringComparison.Ordinal);
        Assert.Contains("applies for every admin", Text(cut, "agent-updates-confirm-automatic"), StringComparison.Ordinal);
        Assert.False(Admin.UpdateSettings!.Automatic);
        Assert.Equal("Keep it off", Text(cut, "agent-updates-confirm-automatic-cancel"));
        cut.ClickAt("[data-testid=agent-updates-confirm-automatic-cancel]");
        Assert.False(Admin.UpdateSettings!.Automatic);

        cut.ClickAt("[data-testid=agent-updates-automatic]");
        cut.ClickAt("[data-testid=agent-updates-confirm-automatic-confirm]");
        // The result is the page's message, in the tone of the outcome (FL-09).
        cut.WaitForAssertion(() => Assert.Equal("Automatic agent updates are on.", cut.Find("[data-testid=nodes-status] .c-ct").TextContent.Trim()), Wait);
        Assert.True(Admin.UpdateSettings!.Automatic);
        Assert.Equal("Automatic agent updates: On", Text(cut, "agent-updates-automatic-state"));
        Assert.Equal("Turn off…", Text(cut, "agent-updates-automatic"));

        cut.ClickAt("[data-testid=agent-updates-automatic]");
        Assert.Contains("Turn automatic agent updates off?", Text(cut, "agent-updates-confirm-automatic"), StringComparison.Ordinal);
        cut.ClickAt("[data-testid=agent-updates-confirm-automatic-confirm]");
        cut.WaitForAssertion(() => Assert.Equal("Automatic agent updates are off.", cut.Find("[data-testid=nodes-status] .c-ct").TextContent.Trim()), Wait);
        Assert.False(Admin.UpdateSettings!.Automatic);
        Assert.Equal("Turn on…", Text(cut, "agent-updates-automatic"));
    }

    [Fact]
    public async Task RowMenu_PendingNode_OffersApproveAndReject_ApproveShowsAndPinsTheFingerprint()
    {
        Setup();
        string pin = await PendingAsync("pc-office");
        var cut = RenderList();

        Assert.Equal("pending-approval", cut.Find("[data-testid=nodes-state-pc-office]").GetAttribute("data-state"));
        var menu = cut.Find("[data-testid=nodes-more-pc-office-menu]");
        // Approve shows once per pending node (changes.md 6.5): the row's button, not the menu.
        Assert.Null(menu.QuerySelector("[data-testid=nodes-approve-pc-office]"));
        Assert.Single(cut.FindAll("[data-testid=nodes-approve-open-pc-office]"));
        Assert.NotNull(menu.QuerySelector("[data-testid=nodes-reject-pc-office]"));
        Assert.Null(menu.QuerySelector("[data-testid=nodes-services-pc-office]")); // not before it is approved
        Assert.Null(menu.QuerySelector("[data-testid=nodes-revoke-pc-office]"));
        Assert.Null(menu.QuerySelector("[data-testid=nodes-drain-pc-office]"));
        Assert.Null(menu.QuerySelector("[data-testid=nodes-add-model-pc-office]")); // not before it is approved

        cut.ClickAt("[data-testid=nodes-approve-open-pc-office]");
        Assert.Equal("true", cut.Find("[data-testid=node-approve]").GetAttribute("data-open"));
        Assert.Equal(Spki.ToDisplayFingerprint(pin), Text(cut, "node-approve-facts-fingerprint"));

        cut.ClickAt("[data-testid=node-approve-confirm]");

        cut.WaitForAssertion(() => Assert.Contains("is approved", Text(cut, "nodes-status"), StringComparison.Ordinal), Wait);
        // The result offers Add model on the node just approved (changes.md new 14, review MO-16).
        Assert.Equal("models/new?node=pc-office", cut.Find("[data-testid=nodes-status-add-model]").GetAttribute("href"));
        NodeRecord record = (await Nodes.GetAsync("pc-office"))!;
        Assert.True(record.Approved);
        Assert.True(Spki.PinEquals(pin, record.CertSpkiSha256!));
        cut.WaitForAssertion(() => Assert.Equal("offline", cut.Find("[data-testid=nodes-state-pc-office]").GetAttribute("data-state")), Wait);
    }

    [Fact]
    public async Task Approve_IsRefusedInPlace_WhenTheNodeEnrolledAgainWithAnotherKey()
    {
        Setup();
        await PendingAsync("pc-office");
        var cut = RenderList();
        cut.ClickAt("[data-testid=nodes-approve-open-pc-office]");

        // Another enrollment (a new token, a new key) lands while the dialog shows the first fingerprint.
        var second = await Admin.CreateJoinTokenAsync(new JoinTokenCreateRequest { NodeId = "pc-office", Password = Password }, TestCaller);
        string newPin = await EnrollAsync(second.Token, "pc-office");

        cut.ClickAt("[data-testid=node-approve-confirm]");

        Assert.Contains("enrolled again with another key", Text(cut, "node-approve-refusal"), StringComparison.Ordinal);
        Assert.Equal("true", cut.Find("[data-testid=node-approve]").GetAttribute("data-open"));
        NodeRecord record = (await Nodes.GetAsync("pc-office"))!;
        Assert.False(record.Approved);
        Assert.True(Spki.PinEquals(newPin, record.PendingCertSpkiSha256!));
    }

    [Fact]
    public async Task RowMenu_Reject_DeletesThePendingNode()
    {
        Setup();
        await PendingAsync("pc-office");
        var cut = RenderList();

        cut.ClickAt("[data-testid=nodes-reject-pc-office]");
        Assert.Contains("pending key", Text(cut, "node-reject"), StringComparison.Ordinal);
        Assert.Contains("c-btn--confirm-danger", cut.Find("[data-testid=node-reject-confirm]").ClassName, StringComparison.Ordinal);
        cut.ClickAt("[data-testid=node-reject-confirm]");

        cut.WaitForAssertion(() => Assert.Contains("rejected", Text(cut, "nodes-status"), StringComparison.Ordinal), Wait);
        Assert.Null(await Nodes.GetAsync("pc-office"));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=nodes-row-pc-office]")), Wait);
    }

    [Fact]
    public async Task RowMenu_DrainThenUndrain_SetsTheFlag_AndAnOfflineDrainingNodeShowsBoth()
    {
        Setup();
        await Nodes.UpsertAsync(Approved("pc-office"));
        var cut = RenderList();
        Assert.Equal("offline", cut.Find("[data-testid=nodes-state-pc-office]").GetAttribute("data-state"));

        cut.ClickAt("[data-testid=nodes-drain-pc-office]");
        Assert.Contains("No new model starts or placements", Text(cut, "node-drain"), StringComparison.Ordinal);
        cut.ClickAt("[data-testid=node-drain-confirm]");

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=nodes-draining-pc-office]")), Wait);
        Assert.True((await Nodes.GetAsync("pc-office"))!.Draining);
        // Offline and draining: the Offline badge and a Draining chip, not one or the other.
        Assert.Equal("offline", cut.Find("[data-testid=nodes-state-pc-office]").GetAttribute("data-state"));
        Assert.NotNull(cut.Find("[data-testid=nodes-undrain-pc-office]"));

        cut.ClickAt("[data-testid=nodes-undrain-pc-office]");
        cut.ClickAt("[data-testid=node-undrain-confirm]");

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=nodes-draining-pc-office]")), Wait);
        Assert.False((await Nodes.GetAsync("pc-office"))!.Draining);
        var actions = (await Audit.ReadAsync(new AuditQuery { NodeId = "pc-office" })).Select(l => l.Action).ToList();
        Assert.Contains(AuditActions.NodeDrain, actions);
        Assert.Contains(AuditActions.NodeUndrain, actions);
    }

    [Fact]
    public async Task DegradedAndDraining_ShowsTheDegradedBadgeAndADrainingChip_OnlineAndDrainingReadsDraining()
    {
        Setup();
        await Nodes.UpsertAsync(Approved("pc-office") with { Draining = true });
        await Nodes.UpsertAsync(Approved("pc-lab") with { Draining = true });
        _cache.Set(
            Live("pc-office", NodeState.Degraded) with { Draining = true, Reasons = ["GPU 1 is not answering."] },
            Live("pc-lab", NodeState.Online) with { Draining = true });

        var cut = RenderList();

        Assert.Equal("degraded", cut.Find("[data-testid=nodes-state-pc-office]").GetAttribute("data-state"));
        Assert.NotNull(cut.Find("[data-testid=nodes-draining-pc-office]"));
        Assert.Equal("draining", cut.Find("[data-testid=nodes-state-pc-lab]").GetAttribute("data-state"));
        Assert.Empty(cut.FindAll("[data-testid=nodes-draining-pc-lab]"));
    }

    [Fact]
    public async Task RowMenu_Revoke_NeedsTheTypedIdAndUnplaceChoice_ThenUnplacesAndRevokes()
    {
        Setup();
        await Nodes.UpsertAsync(Approved("pc-office"));
        await Models.UpsertAsync(Placed("qwen", "pc-office"));
        await Models.UpsertAsync(Placed("gemma", "pc-office"));
        await Models.UpsertAsync(Placed("other", "dgx"));
        var cut = RenderList();

        cut.ClickAt("[data-testid=nodes-revoke-pc-office]");
        string consequence = Text(cut, "node-revoke-consequence");
        Assert.Contains("pc-office", cut.Find("[data-testid=node-revoke] h2").TextContent, StringComparison.Ordinal);
        Assert.Contains("2 models placed there become unplaced and stop serving.", consequence, StringComparison.Ordinal);
        Assert.Contains("The agent keeps running but the master will no longer talk to it.", consequence, StringComparison.Ordinal);
        Assert.Contains("gemma, qwen", cut.Find("[data-testid=node-revoke]").TextContent, StringComparison.Ordinal);
        var confirm = () => cut.Find("[data-testid=node-revoke-confirm]");
        Assert.Contains("c-btn--confirm-danger", confirm().GetAttribute("class"), StringComparison.Ordinal);
        Assert.True(confirm().HasAttribute("disabled"));

        InputAt(cut, "[data-testid=node-revoke-typed]", "pc-office");
        Assert.True(confirm().HasAttribute("disabled")); // the placed models must be unplaced on purpose
        cut.ChangeAt("[data-testid=node-revoke-unplace]", true);
        Assert.False(confirm().HasAttribute("disabled"));

        cut.ClickAt("[data-testid=node-revoke-confirm]");

        cut.WaitForAssertion(() => Assert.Contains("unplaced gemma, qwen", Text(cut, "nodes-status"), StringComparison.Ordinal), Wait);
        Assert.True((await Nodes.GetAsync("pc-office"))!.Revoked);
        Assert.Null((await Models.GetAsync("qwen"))!.Placement);
        Assert.Null((await Models.GetAsync("gemma"))!.Placement);
        Assert.Equal("dgx", (await Models.GetAsync("other"))!.Placement!.NodeId);
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=nodes-row-pc-office]")), Wait);
        var revokes = (await Audit.ReadAsync(new AuditQuery { NodeId = "pc-office" })).Where(l => l.Action == AuditActions.NodeRevoke).ToList();
        Assert.DoesNotContain(revokes, l => l.Result == AuditResults.Refused);
        Assert.Contains(revokes, l => l.Result == AuditResults.Succeeded);
    }

    [Fact]
    public async Task RowMenu_Rekey_ShowsTheUidAndTheFullCommand_AndAPendingNodeStillNeedsApproval()
    {
        Setup();
        await PendingAsync("pc-office");
        string uid = (await Nodes.GetAsync("pc-office"))!.Uid;
        var cut = RenderList();

        cut.ClickAt("[data-testid=nodes-rekey-pc-office]");
        Assert.Contains(uid, cut.Find("[data-testid=node-rekey]").TextContent, StringComparison.Ordinal);
        Assert.False(cut.Find("[data-testid=node-rekey-confirm]").HasAttribute("disabled"));
        Assert.Empty(cut.FindAll("[data-testid=node-rekey-password]"));
        cut.ChangeAt("[data-testid=node-rekey-ttl]", "10");
        cut.ClickAt("[data-testid=node-rekey-confirm]");

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=node-rekey-command]")), Wait);
        Assert.Equal(uid, Text(cut, "node-rekey-command-uid"));
        string prompt = Text(cut, "node-rekey-command-linux-prompt");
        Assert.StartsWith($"sudo ./install-agent.sh --rekey --node-id pc-office --node-uid {uid} ", prompt, StringComparison.Ordinal);
        string token = Text(cut, "node-rekey-command-token");
        cut.ClickAt("[data-testid=node-rekey-command-mode-inline]");
        Assert.Contains($"MIRBADLLM_JOIN_TOKEN='{token}'", Text(cut, "node-rekey-command-linux"), StringComparison.Ordinal);
        Assert.NotNull(cut.Find("[data-testid=node-rekey-pending-note]"));
        Assert.Contains(await Nodes.ListJoinTokensAsync(), t => t.NodeId == "pc-office" && t.Purpose == JoinTokenPurpose.Rekey);

        // Closing drops the token from the page.
        cut.ClickAt("[data-testid=node-rekey-cancel]");
        Assert.DoesNotContain(token, cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RowMenu_Rekey_OfTheDgxContainerAgent_ShowsTheContainerProcedureNotTheInstaller()
    {
        // MN-124 (D105): the bootstrap node runs its agent in a container; install-agent.sh would add a second agent.
        Setup();
        await Nodes.UpsertAsync(Approved("dgx"));
        _cache.Set(Live("dgx", NodeState.Offline));
        string uid = (await Nodes.GetAsync("dgx"))!.Uid;
        var cut = RenderList();

        cut.ClickAt("[data-testid=nodes-rekey-dgx]");
        cut.ClickAt("[data-testid=node-rekey-confirm]");

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=node-rekey-container]")), Wait);
        string script = Text(cut, "node-rekey-container");
        string token = Text(cut, "node-rekey-container-token");
        Assert.Contains($"--node-id 'dgx' --node-uid '{uid}'", script, StringComparison.Ordinal);
        Assert.Contains("agent join --rekey --enroll-url https://mirbadllm:8443", script, StringComparison.Ordinal);
        Assert.DoesNotContain(token, script, StringComparison.Ordinal);
        Assert.DoesNotContain("install-agent.sh --rekey", cut.Markup, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=node-rekey-command]"));

        cut.ClickAt("[data-testid=node-rekey-cancel]");
        Assert.DoesNotContain(token, cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RowMenu_Rekey_WithAgentBundles_DownloadsAndRunsTheRekeyVerb_TheDgxKeepsTheContainerProcedure()
    {
        Setup();
        string bundles = Path.Combine(_root, "bundles");
        string x64 = AgentBundleFixtures.Write(bundles, "linux-x64");
        AgentBundleFixtures.Write(bundles, "linux-arm64");
        _ctx.Services.Configure<NodeApiOptions>(o => o.AgentBundleDirectory = bundles);
        await PendingAsync("pc-office");
        await Nodes.UpsertAsync(Approved("dgx"));
        _cache.Set(Live("dgx", NodeState.Offline));
        string uid = (await Nodes.GetAsync("pc-office"))!.Uid;
        var cut = RenderList();

        cut.ClickAt("[data-testid=nodes-rekey-pc-office]");
        cut.ClickAt("[data-testid=node-rekey-confirm]");
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=node-rekey-command]")), Wait);
        string prompt = Text(cut, "node-rekey-command-linux-prompt");
        string token = Text(cut, "node-rekey-command-token");
        Assert.Contains($"h={x64} ;;", prompt, StringComparison.Ordinal);
        Assert.Contains($"./mirbadllm-agent-*/install-agent.sh rekey --node-id pc-office --node-uid {uid} --enroll-url https://", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain(token, prompt, StringComparison.Ordinal);
        cut.ClickAt("[data-testid=node-rekey-cancel]");

        // The DGX's agent is a container: its rekey stays `docker compose run … join --rekey`, bundles or not.
        cut.ClickAt("[data-testid=nodes-rekey-dgx]");
        cut.ClickAt("[data-testid=node-rekey-confirm]");
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=node-rekey-container]")), Wait);
        Assert.Contains("agent join --rekey --enroll-url https://mirbadllm:8443", Text(cut, "node-rekey-container"), StringComparison.Ordinal);
        Assert.DoesNotContain("agent/bundles", cut.Markup, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=node-rekey-command]"));
    }

    [Fact]
    public async Task RowMenu_ApprovedNode_OffersDrainRekeyAndRevoke_RotateOnlyWithTheRotationService()
    {
        Setup();
        await Nodes.UpsertAsync(Approved("pc-office"));
        _cache.Set(Live("pc-office", NodeState.Online));
        var cut = RenderList();

        var menu = cut.Find("[data-testid=nodes-more-pc-office-menu]");
        Assert.NotNull(menu.QuerySelector("[data-testid=nodes-drain-pc-office]"));
        Assert.NotNull(menu.QuerySelector("[data-testid=nodes-rekey-pc-office]"));
        Assert.NotNull(menu.QuerySelector("[data-testid=nodes-revoke-pc-office]"));
        Assert.Equal("models/new?node=pc-office", menu.QuerySelector("[data-testid=nodes-add-model-pc-office]")!.GetAttribute("href")); // MO-16
        Assert.Equal("services?node=pc-office", menu.QuerySelector("[data-testid=nodes-services-pc-office]")!.GetAttribute("href")); // changes.md 6.9
        Assert.Equal("Re-pair…", menu.QuerySelector("[data-testid=nodes-rekey-pc-office]")!.TextContent.Trim()); // one name (6.5)
        Assert.Null(menu.QuerySelector("[data-testid=nodes-approve-pc-office]"));
        Assert.Null(menu.QuerySelector("[data-testid=nodes-reject-pc-office]"));
        // No CertificateRotationService in this master: the item stays, off, with its reason (changes.md 6.9, missed 13).
        Assert.Equal("Rotate certificate: certificate rotation does not run on this master", menu.QuerySelector("[data-testid=nodes-rotate-pc-office]")!.TextContent.Trim());
        Assert.All(menu.QuerySelectorAll("button"), b => Assert.Equal("menuitem", b.GetAttribute("role")));
    }

    // ---------- Single DGX ----------

    [Fact]
    public async Task OnlyTheDgx_LooksClean()
    {
        Setup();
        await Nodes.UpsertAsync(Approved("dgx") with { DisplayName = "DGX Spark" });
        await Models.UpsertAsync(new ModelDefinition { Id = "qwen", ServedName = "qwen3-coder", ModelPath = "q", MemoryBudgetGiB = 40 });
        _cache.Set(Dgx());

        var list = RenderList();

        Assert.Single(list.FindAll("[data-testid=nodes-table] tbody > tr"));
        Assert.Equal("online", list.Find("[data-testid=nodes-state-dgx]").GetAttribute("data-state"));
        Assert.Empty(list.FindAll("[data-testid=nodes-draining-dgx]"));
        Assert.Empty(list.FindAll("[data-testid=nodes-job-dgx]"));
        Assert.Empty(list.FindAll("[data-testid=nodes-pager-next]"));
        Assert.Equal("Nothing needs you.", list.Find("[data-testid=nodes-reasons-dgx]").TextContent.Trim());
        Assert.Empty(list.FindAll("[data-testid=nodes-status]"));
        Assert.Empty(list.FindAll("[data-testid=nodes-error]"));
        Assert.NotNull(list.Find("[data-testid=nodes-add]"));
        Assert.DoesNotContain("NaN", list.Markup, StringComparison.Ordinal);

        var detail = RenderDetail("dgx");

        Assert.Empty(detail.FindAll("[data-testid=node-fencing]"));
        Assert.Empty(detail.FindAll("[data-testid=node-draining]"));
        Assert.Empty(detail.FindAll("[data-testid=node-job]"));
        Assert.Empty(detail.FindAll("[data-testid=node-ca-pending]"));
        Assert.Empty(detail.FindAll("[data-testid=node-approve-open]"));
        Assert.NotNull(detail.Find("[data-testid=node-attention-none]"));
        Assert.Equal(
            ["overview", "gpus", "services", "operations", "settings"],
            detail.FindAll("[data-testid=node-tabs-list] [role=tab]").Select(t => t.GetAttribute("data-testid")!["node-tabs-tab-".Length..]).ToArray());
        Assert.Equal("1", detail.Find("[data-testid=node-tabs-tab-gpus-count]").TextContent);
        Assert.Empty(detail.FindAll("[data-testid=node-tabs-tab-settings-badge]"));

        // The DGX's models have no placement (P1 definitions) but run there: Overview lists them.
        Assert.NotNull(detail.Find("[data-testid=node-model-qwen]"));
        Assert.Equal("ready", detail.Find("[data-testid=node-model-state-qwen]").GetAttribute("data-state"));
        Assert.Contains("Shared", detail.Find("[data-testid=node-model-qwen]").TextContent, StringComparison.Ordinal);

        detail.ClickAt("[data-testid=node-tabs-tab-gpus]");
        Assert.Contains("Shares host memory", detail.Find("[data-testid=node-gpu-0]").TextContent, StringComparison.Ordinal);
        Assert.NotNull(detail.Find("[data-testid=node-gpus-unified]"));
        Assert.Equal("—", Text(detail, "node-gpu-0-util"));
        Assert.DoesNotContain("NaN", detail.Markup, StringComparison.Ordinal);
    }

    // ---------- Detail tabs ----------

    [Fact]
    public async Task Detail_GpusTab_ShowsEveryGpuWithVramReserveAndUtilization()
    {
        Setup();
        await Nodes.UpsertAsync(Approved("pc-office") with { GpuReserveGiB = new Dictionary<string, double> { ["GPU-a"] = 2 } });
        _cache.Set(Live("pc-office", NodeState.Online) with
        {
            Capabilities = PcCaps(),
            Memory = new NodeMemorySnapshot
            {
                Model = MemoryModel.Discrete,
                HostTotalGiB = 64,
                HostAvailableGiB = 40,
                Gpus = [new GpuMemorySnapshot(0, "GPU-a", 16, 4, 12), new GpuMemorySnapshot(1, "GPU-b", 16, null, null)],
            },
        });
        _history.HostSamples =
        [
            new HostSample(_time.GetUtcNow(), new MemorySnapshot(64, 40), null)
            {
                Gpus = [new HostGpuSample(0, "GPU-a", 37, 4, 16), new HostGpuSample(1, "GPU-b", null, null, 16)],
            },
        ];
        Navigate("nodes/pc-office?tab=gpus");

        var cut = RenderDetail("pc-office");

        var gpu0 = cut.Find("[data-testid=node-gpu-0]");
        Assert.Contains("NVIDIA GeForce RTX 4060 Ti", gpu0.TextContent, StringComparison.Ordinal);
        Assert.Contains("GPU-a", gpu0.TextContent, StringComparison.Ordinal);
        // Units in the column header (KIT rule 4): free 12.0, reserve 2.0, and the two computed columns (changes.md 6.16).
        Assert.Equal("12.0", gpu0.QuerySelector("[data-label=Free]")!.TextContent.Trim());
        Assert.Equal("2.0", gpu0.QuerySelector("[data-label=Reserve]")!.TextContent.Trim());
        Assert.Equal("10.0", Text(cut, "node-gpu-0-new"));
        Assert.Equal("37%", Text(cut, "node-gpu-0-util"));
        Assert.Equal("—", Text(cut, "node-gpu-1-util"));
        Assert.Contains("—", cut.Find("[data-testid=node-gpu-1]").TextContent, StringComparison.Ordinal);
        // The per-GPU headroom bars are Overview's; this tab is the per-GPU detail.
        Assert.Empty(cut.FindAll("[data-testid=node-memory-gpu-0]"));
        Assert.Equal("2", cut.Find("[data-testid=node-tabs-tab-gpus-count]").TextContent);
    }

    [Fact]
    public async Task Detail_GpusTab_OnAMac_ShowsTheAppleGpuFromTelemetry_AsSharingHostMemory()
    {
        // macOS Phase 4 (M8): a Mac reports no GPU in its capabilities (placement must not offer a GPU choice), but samples
        // its GPU's utilisation from IOKit; the tab shows that one GPU, named after the chip, with no power or VRAM.
        Setup();
        await Nodes.UpsertAsync(Approved("mac-1"));
        _cache.Set(Live("mac-1", NodeState.Online) with
        {
            Capabilities = PcCaps() with
            {
                Os = new NodeOsInfo("macos", "macOS 27.0.1"),
                Arch = "arm64",
                Cpu = new NodeCpuInfo(8, "Apple M2"),
                Memory = new NodeMemoryInfo(MemoryModel.Unified, 8),
                Gpus = [],
            },
        });
        _history.HostSamples = [new HostSample(_time.GetUtcNow(), new MemorySnapshot(8, 3), new GpuSnapshot(42, null, null, null))];
        Navigate("nodes/mac-1?tab=gpus");

        var cut = RenderDetail("mac-1");

        var gpu = cut.Find("[data-testid=node-gpu-0]");
        Assert.Contains("Apple M2 GPU", gpu.TextContent, StringComparison.Ordinal);
        Assert.Contains("Shares host memory", gpu.TextContent, StringComparison.Ordinal);
        Assert.Contains("IOKit", gpu.TextContent, StringComparison.Ordinal);
        Assert.Equal("42%", Text(cut, "node-gpu-0-util"));
        Assert.NotNull(cut.Find("[data-testid=node-gpus-unified]"));
        Assert.Equal("1", cut.Find("[data-testid=node-tabs-tab-gpus-count]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=node-gpus-empty]"));
    }

    [Fact]
    public async Task ACpuOnlyNode_IsShownAsCpuOnlyWithHostRam_AndNoGpuFigureIsInvented()
    {
        // Agent:Accelerator = cpu: unified admission against host RAM, no GPU. Nothing may read as a GPU value.
        Setup();
        await Nodes.UpsertAsync(Approved("cpu-1"));
        var caps = PcCaps() with { Accelerator = NodeAccelerators.Cpu, Memory = new NodeMemoryInfo(MemoryModel.Unified, 32), Gpus = [] };
        var memory = new NodeMemorySnapshot { Model = MemoryModel.Unified, HostTotalGiB = 32, HostAvailableGiB = 20 };
        _cache.Set(Live("cpu-1", NodeState.Online) with { Capabilities = caps, Memory = memory });

        var list = RenderList();
        Assert.Contains("Host RAM, CPU only", list.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("Unified memory", list.Find("[data-testid=nodes-ring-cpu-1]").ParentElement!.TextContent, StringComparison.Ordinal);

        Navigate("nodes/cpu-1?tab=gpus");
        var detail = RenderDetail("cpu-1");
        Assert.Equal("This node has no supported GPU. Its models run on the CPU and use host RAM.", detail.Find("[data-testid=node-gpus-empty]").TextContent.Trim());
        Assert.Empty(detail.FindAll("[data-testid=node-gpus-table]"));

        Assert.Equal("None (CPU only)", MirbadLLM.Web.Components.Pages.Nodes.GpuText(caps));
        Assert.Equal("None", MirbadLLM.Web.Components.Pages.Nodes.GpuText(caps with { Accelerator = null }));
        Assert.Equal(
            "CPU only · 32.0 GiB RAM",
            MirbadLLM.Web.Components.Pages.Nodes.MemoryModelText(new MirbadLLM.Web.Components.Pages.Nodes.NodeRow { Id = "cpu-1", Name = "cpu-1", State = NodeState.Online, Capabilities = caps, Memory = memory }));
    }

    [Fact]
    public async Task AVulkanNode_IsMarkedExperimental_AndAGpuWithoutAMemoryReadingShowsADash()
    {
        // Agent:Accelerator = vulkan: VRAM total from the driver, VRAM in use from the operating system. GPU 1's memory in
        // use could not be read, and nothing reads utilization: each of those is a dash, never a number.
        Setup();
        await Nodes.UpsertAsync(Approved("amd-1"));
        var caps = PcCaps() with
        {
            Accelerator = NodeAccelerators.Vulkan,
            Gpus =
            [
                new GpuCapability { Index = 0, Uuid = "GPU-a", Name = "AMD Radeon RX 7800 XT", MemoryTotalGiB = 16 },
                new GpuCapability { Index = 1, Uuid = "GPU-b", Name = "Intel(R) Arc(TM) A770", MemoryTotalGiB = 16 },
            ],
        };
        var memory = new NodeMemorySnapshot
        {
            Model = MemoryModel.Discrete,
            HostTotalGiB = 64,
            HostAvailableGiB = 40,
            Gpus = [new GpuMemorySnapshot(0, "GPU-a", 16, 4, 12), new GpuMemorySnapshot(1, "GPU-b", 16, null, null)],
        };
        _cache.Set(Live("amd-1", NodeState.Online) with { Capabilities = caps, Memory = memory });
        Navigate("nodes/amd-1?tab=gpus");

        var detail = RenderDetail("amd-1");

        string note = detail.Find("[data-testid=node-gpus-vulkan]").TextContent;
        Assert.Contains("Vulkan (experimental): not yet verified on AMD or Intel hardware.", note, StringComparison.Ordinal);
        Assert.Contains("A start is refused while a GPU's free VRAM cannot be read.", note, StringComparison.Ordinal);

        var known = detail.Find("[data-testid=node-gpu-0]");
        Assert.Equal("16.0", known.QuerySelector("[data-label='VRAM total']")!.TextContent.Trim());
        Assert.Equal("4.0", known.QuerySelector("[data-label=Used]")!.TextContent.Trim());
        Assert.Equal("12.0", known.QuerySelector("[data-label=Free]")!.TextContent.Trim());
        Assert.Equal("—", Text(detail, "node-gpu-0-util"));

        var unread = detail.Find("[data-testid=node-gpu-1]");
        Assert.Equal("16.0", unread.QuerySelector("[data-label='VRAM total']")!.TextContent.Trim());
        Assert.Equal("—", unread.QuerySelector("[data-label=Used]")!.TextContent.Trim());
        Assert.Equal("—", unread.QuerySelector("[data-label=Free]")!.TextContent.Trim());
        Assert.Equal("—", Text(detail, "node-gpu-1-util"));

        Assert.Equal(
            "1 × AMD Radeon RX 7800 XT 16.0 GiB, 1 × Intel(R) Arc(TM) A770 16.0 GiB (Vulkan, experimental)",
            MirbadLLM.Web.Components.Pages.Nodes.GpuText(caps));
        // An NVIDIA node shows no such note.
        Assert.Equal("2 × NVIDIA GeForce RTX 4060 Ti 16.0 GiB", MirbadLLM.Web.Components.Pages.Nodes.GpuText(PcCaps()));
    }

    [Fact]
    public async Task Detail_GpusTab_OnAMacWithoutTelemetryYet_SaysItHasNoGpuReading()
    {
        Setup();
        await Nodes.UpsertAsync(Approved("mac-1"));
        _cache.Set(Live("mac-1", NodeState.Online) with
        {
            Capabilities = PcCaps() with { Os = new NodeOsInfo("macos", "macOS 27.0.1"), Memory = new NodeMemoryInfo(MemoryModel.Unified, 8), Gpus = [] },
        });
        Navigate("nodes/mac-1?tab=gpus");

        var cut = RenderDetail("mac-1");

        Assert.NotNull(cut.Find("[data-testid=node-gpus-empty]"));
        Assert.Empty(cut.FindAll("[data-testid=node-gpu-0]"));
    }

    [Fact]
    public async Task Detail_AnOldModelsLink_OpensOverview_WhichListsThePlacedModelsWithStateBudgetAndGpus()
    {
        Setup();
        await Nodes.UpsertAsync(Approved("pc-office"));
        await Models.UpsertAsync(Placed("qwen", "pc-office") with { Placement = new ModelPlacement("pc-office", GpuUuids: ["GPU-b"]) });
        await Models.UpsertAsync(Placed("gemma", "pc-office"));
        await Models.UpsertAsync(Placed("other", "dgx"));
        _cache.Set(Live("pc-office", NodeState.Online) with
        {
            Capabilities = PcCaps(),
            Runtimes = [new NodeModelRuntime { ModelId = "qwen", NodeId = "pc-office", State = ModelState.Ready }],
        });
        Navigate("nodes/pc-office?tab=models");

        var cut = RenderDetail("pc-office");

        Assert.Equal(["node-model-gemma", "node-model-qwen"], cut.FindAll("[data-testid=node-models-table] tbody tr").Select(r => r.GetAttribute("data-testid")).ToArray());
        Assert.Equal("ready", cut.Find("[data-testid=node-model-state-qwen]").GetAttribute("data-state"));
        Assert.Equal("—", Text(cut, "node-model-state-gemma"));
        var qwen = cut.Find("[data-testid=node-model-qwen]");
        Assert.Equal("20.0", qwen.QuerySelector("[data-label=Budget]")!.TextContent.Trim());
        Assert.Equal("GPU 1", qwen.QuerySelector("[data-label=GPUs]")!.TextContent.Trim());
        Assert.Equal("models/qwen/overview", cut.Find("[data-testid=node-model-open-qwen]").GetAttribute("href"));
        Assert.Equal("true", cut.Find("[data-testid=node-tabs-tab-overview]").GetAttribute("aria-selected"));
    }

    [Fact]
    public async Task Detail_RecentCommands_ReadTheAuditLogForThisNode_NewestFirst()
    {
        Setup();
        await Nodes.UpsertAsync(Approved("pc-office"));
        await Nodes.UpsertAsync(Approved("pc-lab"));
        await Admin.SetDrainingAsync("pc-office", true, TestCaller);
        _time.Advance(TimeSpan.FromMinutes(2));
        await Admin.SetDrainingAsync("pc-office", false, new NodeApiCaller("admin:0123456789ab", "x"));
        await Admin.SetDrainingAsync("pc-lab", true, TestCaller);
        _time.Advance(TimeSpan.FromMinutes(1));

        var cut = RenderDetail("pc-office");

        // Operations holds them, under what runs now; Overview no longer repeats them.
        Assert.Empty(cut.FindAll("[data-testid=node-audit-table]"));
        cut.ClickAt("[data-testid=node-tabs-tab-operations]");

        var rows = cut.FindAll("[data-testid=node-audit-table] tbody tr");
        Assert.Equal(2, rows.Count);
        Assert.Contains("Undrain", rows[0].TextContent, StringComparison.Ordinal);
        Assert.Contains("Succeeded", rows[0].TextContent, StringComparison.Ordinal);
        Assert.Contains("Admin (session 012345)", rows[0].TextContent, StringComparison.Ordinal);
        // The exact time and the actor are visible, not in tooltips (changes.md 6.18): "9 Dec 21:40:05".
        Assert.Matches(@"^\d{1,2} [A-Z][a-z]{2}( \d{4})? \d{2}:\d{2}:\d{2}$", rows[0].QuerySelector("td")!.TextContent.Trim());
        Assert.Contains("not draining", rows[0].TextContent, StringComparison.Ordinal);
        Assert.Contains("Drain", rows[1].TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Detail_SettingsTab_ShowsRawErrorsStoredBeforeXc05_InPlainWords()
    {
        // Owner answer 2 on phase 6: records saved with an exception's message are not rewritten; the page reads them through FailureText.
        Setup();
        await Nodes.UpsertAsync(Approved("pc-office", Pin()) with
        {
            CertNotAfter = _time.GetUtcNow().AddDays(60),
            Rotation = new CertificateRotationRecord
            {
                RotationId = "rot-1", NodeUid = "pc-office-uid", Stage = CertificateRotationStage.CertIssued, UpdatedAt = _time.GetUtcNow(),
                Error = "The agent of node pc-office is unreachable: Connection refused (127.0.0.1:9447)",
            },
        });
        string pkiDir = Path.Combine(_root, "pki");
        Directory.CreateDirectory(pkiDir);
        var trust = MasterTrustStore.Load(pkiDir, _ca.Certificate, _time);
        await trust.UpdateAsync(d => d with
        {
            Rotation = new CaRotationRecord
            {
                RotationId = "ca-1", OldCaSpkiSha256 = _ca.SpkiSha256, NewCaSpkiSha256 = _ca.SpkiSha256, Stage = CaRotationStage.AgentsRotating, StartedAt = _time.GetUtcNow(),
                Nodes = [new CaRotationNodeProgress { NodeId = "pc-office", NodeUid = "pc-office-uid", Error = "adding the new CA: The request was canceled due to the configured HttpClient.Timeout of 100 seconds elapsing." }],
            },
        });
        _ctx.Services.AddSingleton(trust);
        Navigate("nodes/pc-office?tab=settings");

        var cut = RenderDetail("pc-office");

        Assert.Equal(
            "The certificate rotation stopped. The agent at 127.0.0.1:9447 refused the connection. Check that the agent runs on the node, then try again.",
            Text(cut, "node-certs-error"));
        Assert.Equal(
            "The CA rotation stopped on this node. No answer came in time. Check that the node is on and its network works, then try again.",
            Text(cut, "node-ca-error"));
        Assert.DoesNotContain("Connection refused", cut.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("HttpClient.Timeout", cut.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Detail_SettingsTab_ShowsTheAgentCertificateAndThisNodesCaRotationProgress_FromAnOldCertificatesLink()
    {
        Setup();
        string pin = Pin();
        await Nodes.UpsertAsync(Approved("pc-office", pin) with
        {
            CertNotAfter = _time.GetUtcNow().AddDays(60),
            Rotation = new CertificateRotationRecord { RotationId = "rot-1", NodeUid = "pc-office-uid", Stage = CertificateRotationStage.CertIssued, Error = "agent busy", UpdatedAt = _time.GetUtcNow() },
        });
        string pkiDir = Path.Combine(_root, "pki");
        Directory.CreateDirectory(pkiDir);
        var trust = MasterTrustStore.Load(pkiDir, _ca.Certificate, _time);
        await trust.UpdateAsync(d => d with
        {
            Rotation = new CaRotationRecord
            {
                RotationId = "ca-1",
                OldCaSpkiSha256 = _ca.SpkiSha256,
                NewCaSpkiSha256 = _ca.SpkiSha256,
                Stage = CaRotationStage.AgentsRotating,
                StartedAt = _time.GetUtcNow(),
                Nodes = [new CaRotationNodeProgress { NodeId = "pc-office", NodeUid = "pc-office-uid", TrustAdded = true, Error = "timed out" }],
            },
        });
        _ctx.Services.AddSingleton(trust);
        Navigate("nodes/pc-office?tab=certificates");

        var cut = RenderDetail("pc-office");

        Assert.Contains("(in 60 days)", Text(cut, "node-certs-expiry"), StringComparison.Ordinal);
        Assert.Equal(Spki.ToDisplayFingerprint(pin), Text(cut, "node-certs-pin"));
        Assert.Equal("Rotating: certificate issued", Text(cut, "node-certs-rotation"));
        Assert.Equal("agent busy", Text(cut, "node-certs-error"));
        // Settings is one window: the CA rotation card sits beside the certificate (changes.md 6.14).
        Assert.Equal("Rotating the agent certificates", Text(cut, "node-ca-stage"));
        Assert.Equal("Trusts the new CA; certificate not rotated yet", Text(cut, "node-ca-progress"));
        Assert.Equal("timed out", Text(cut, "node-ca-error"));
        Assert.Contains("delete them once it closes", Text(cut, "node-ca-backups"), StringComparison.Ordinal);
        Assert.Equal("CA rotation", cut.Find("[data-testid=node-tabs-tab-settings-badge]").TextContent.Trim());
        Assert.Equal("true", cut.Find("[data-testid=node-tabs-tab-settings]").GetAttribute("aria-selected"));
        // Re-pair and Rotate are in the bar and on the certificate card (changes.md 6.14, FL-14). No rotation service is
        // registered, so Rotate stays with its reason.
        Assert.NotNull(cut.Find("[data-testid=node-rekey-pc-office]"));
        Assert.NotNull(cut.Find("[data-testid=node-cert-rekey-pc-office]"));
        Assert.Contains("rotation does not run", Text(cut, "node-cert-rotate-pc-office-why"), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(PendingNodeFacts.Fingerprint(pin), cut.Find("[data-testid=node-fact-key]").GetAttribute("title"));
        Assert.EndsWith("· 60 d", Text(cut, "node-fact-cert"), StringComparison.Ordinal);
        trust.Dispose();
    }

    [Fact]
    public async Task Detail_SettingsTab_PatchesOnlyTheChangedFields_AndShowsRefusalsInPlace()
    {
        Setup();
        await Nodes.UpsertAsync(Approved("pc-office") with { DisplayName = "Office PC", Labels = ["x64"], MemoryReserveGiB = 4 });
        _cache.Set(Live("pc-office", NodeState.Online) with { Capabilities = PcCaps() });
        Navigate("nodes/pc-office?tab=settings");
        var cut = RenderDetail("pc-office");

        Assert.Equal("Office PC", cut.Find("[data-testid=node-settings-name]").GetAttribute("value"));
        Assert.Empty(cut.FindAll("[data-testid=node-settings-save]"));
        Assert.Equal("4", cut.Find("[data-testid=node-settings-reserve]").GetAttribute("value"));

        // An invalid digest is said under its field as it is typed (changes.md 6.22); Save stays off and nothing is written.
        InputAt(cut, "[data-testid=node-settings-vllm-digest]", "sha256:nope");
        Assert.Contains("Not a digest", Text(cut, "node-settings-vllm-digest-error"), StringComparison.Ordinal);
        Assert.NotNull(cut.Find("[data-testid=node-settings-save]").GetAttribute("disabled"));
        Assert.Equal("1 field needs fixing", Text(cut, "node-settings-save-why"));
        Submit(cut);
        Assert.Contains("needs fixing", Text(cut, "node-settings-result"), StringComparison.Ordinal);
        Assert.Null((await Nodes.GetAsync("pc-office"))!.DefaultVllmImageDigest);

        // What the page does not check, the master refuses; its sentence shows beside the form, nothing is written.
        InputAt(cut, "[data-testid=node-settings-vllm-digest]", "");
        InputAt(cut, "[data-testid=node-settings-address]", "not an address");
        Submit(cut);
        cut.WaitForAssertion(() => Assert.Contains("is not an agent address", Text(cut, "node-settings-result"), StringComparison.Ordinal), Wait);
        Assert.Equal("https://pc-office.lan:9443", (await Nodes.GetAsync("pc-office"))!.Address);
        InputAt(cut, "[data-testid=node-settings-address]", "https://pc-office.lan:9443");

        InputAt(cut, "[data-testid=node-settings-vllm-digest]", "");
        InputAt(cut, "[data-testid=node-settings-name]", "Office workstation");
        InputAt(cut, "[data-testid=node-settings-reserve]", "6.5");
        InputAt(cut, "[data-testid=node-settings-gpu-0]", "1.5");
        InputAt(cut, "[data-testid=node-settings-labels]", "x64 office");
        // The card footer says what changed before it is saved (changes.md 6.23).
        Assert.Contains("Display name Office PC → Office workstation", Text(cut, "node-settings-changes"), StringComparison.Ordinal);
        Assert.Contains("Memory reserve 4 → 6.5 GiB", Text(cut, "node-settings-changes"), StringComparison.Ordinal);
        Assert.Contains("GPU 0 reserve none → 1.5 GiB", Text(cut, "node-settings-changes"), StringComparison.Ordinal);
        Assert.Equal("Save 4 changes", Text(cut, "node-settings-save"));
        Submit(cut);

        // The saved message appears beside the form, not at the top of the page.
        cut.WaitForAssertion(() => Assert.Contains("Saved the settings", Text(cut, "node-settings-result"), StringComparison.Ordinal), Wait);
        Assert.Empty(cut.FindAll("[data-testid=node-status]"));
        NodeRecord record = (await Nodes.GetAsync("pc-office"))!;
        Assert.Equal("Office workstation", record.DisplayName);
        Assert.Empty(cut.FindAll("[data-testid=node-settings-save]"));
        Assert.Equal(6.5, record.MemoryReserveGiB);
        Assert.Equal(1.5, record.GpuReserveGiB["GPU-a"]);
        Assert.False(record.GpuReserveGiB.ContainsKey("GPU-b"));
        Assert.Equal(["x64", "office"], record.Labels);
        var update = (await Audit.ReadAsync(new AuditQuery { NodeId = "pc-office" })).First(l => l.Action == AuditActions.NodeUpdate && l.Result == AuditResults.Succeeded);
        Assert.Equal("changed displayName, memoryReserveGiB, gpuReserveGiB, labels", update.Detail);

        // Saving again without a change writes nothing.
        int lines = (await Audit.ReadAsync(new AuditQuery { NodeId = "pc-office" })).Count;
        Submit(cut);
        Assert.Contains("Nothing to save", Text(cut, "node-settings-result"), StringComparison.Ordinal);
        Assert.Equal(lines, (await Audit.ReadAsync(new AuditQuery { NodeId = "pc-office" })).Count);
    }

    [Fact]
    public async Task Detail_PendingNode_HeaderOffersApprove_AndTheOverviewSaysNothingIsSentYet()
    {
        Setup();
        string pin = await PendingAsync("pc-office");
        var cut = RenderDetail("pc-office");

        Assert.Contains("waits for approval", Text(cut, "node-pending-note"), StringComparison.Ordinal);
        cut.ClickAt("[data-testid=node-approve-open]");
        Assert.Equal(Spki.ToDisplayFingerprint(pin), Text(cut, "node-approve-facts-fingerprint"));
        cut.ClickAt("[data-testid=node-approve-confirm]");

        cut.WaitForAssertion(() => Assert.Contains("is approved", Text(cut, "node-status"), StringComparison.Ordinal), Wait);
        Assert.True((await Nodes.GetAsync("pc-office"))!.Approved);
        Assert.Empty(cut.FindAll("[data-testid=node-approve-open]"));
    }

    [Fact]
    public async Task Detail_FencingState_IsExplained_AndCurrentSaysNothing()
    {
        Setup();
        await Nodes.UpsertAsync(Approved("pc-office"));
        await Nodes.UpsertAsync(Approved("dgx"));
        _ctx.Services.AddSingleton<IFencingCoordinator>(new FakeFencing(
            new NodeFencingStatus("pc-office", NodeFencingState.NeedsContinuation, 9),
            new NodeFencingStatus("dgx", NodeFencingState.Current, 3)));

        var pc = RenderDetail("pc-office");
        var dgx = RenderDetail("dgx");

        Assert.Contains("returned holding epoch 9", Text(pc, "node-fencing"), StringComparison.Ordinal);
        Assert.Empty(dgx.FindAll("[data-testid=node-fencing]"));
    }

    [Fact]
    public async Task Detail_OperationsTab_ListsOpenOperations_WithoutAJobPanelWhenNoJobRuns()
    {
        Setup();
        await Nodes.UpsertAsync(Approved("pc-office"));
        _cache.Set(Live("pc-office", NodeState.Online) with
        {
            OpenOperations = [new NodeOperationSummary("op-7", "files.download", "Qwen3-8B", OperationState.Running, "downloading", _time.GetUtcNow().AddSeconds(-90))],
        });
        Navigate("nodes/pc-office?tab=operations");

        var cut = RenderDetail("pc-office");

        Assert.Empty(cut.FindAll("[data-testid=node-job-panel]")); // no benchmark or tuning job here
        Assert.Contains("1m 30s", cut.Find("[data-testid=node-op-op-7]").TextContent, StringComparison.Ordinal);
        Assert.Equal("1", cut.Find("[data-testid=node-tabs-tab-operations-count]").TextContent);
    }

    [Fact]
    public void AddNode_WithAgentBundles_TheCommandDownloadsAndChecksTheAgent_AndThePromptHasNoToken()
    {
        Setup();
        string bundles = Path.Combine(_root, "bundles");
        string x64 = AgentBundleFixtures.Write(bundles, "linux-x64", version: "0123456789ab");
        string arm = AgentBundleFixtures.Write(bundles, "linux-arm64", version: "0123456789ab");
        _ctx.Services.Configure<NodeApiOptions>(o => o.AgentBundleDirectory = bundles);
        var cut = RenderAddNode();

        InputAt(cut, "[data-testid=add-node-id]", "pc-office");
        cut.ClickAt("[data-testid=add-node-confirm]");

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=add-node-command]")), Wait);
        string token = Text(cut, "add-node-command-token");
        string prompt = Text(cut, "add-node-command-linux-prompt");
        // The page's own address (bUnit: http://localhost/) is where the PC downloads from; each architecture's hash is in.
        Assert.StartsWith("(set -e; ", prompt, StringComparison.Ordinal);
        Assert.Contains($"x86_64|amd64) u='http://localhost/agent/bundles/linux-x64.tar.gz' h={x64} ;;", prompt, StringComparison.Ordinal);
        Assert.Contains($"aarch64|arm64) u='http://localhost/agent/bundles/linux-arm64.tar.gz' h={arm} ;;", prompt, StringComparison.Ordinal);
        Assert.Contains("sudo --preserve-env=MIRBADLLM_JOIN_TOKEN ./mirbadllm-agent-*/install-agent.sh install --node-id pc-office --enroll-url https://", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain(token, prompt, StringComparison.Ordinal);
        Assert.Contains("downloads the agent", Text(cut, "add-node-command-prompt-note"), StringComparison.Ordinal);
        Assert.DoesNotContain("in the folder with", Text(cut, "add-node-command-prompt-note"), StringComparison.Ordinal);
        Assert.Contains(x64, Text(cut, "add-node-command-agent"), StringComparison.Ordinal);
        Assert.Contains("0123456789ab", Text(cut, "add-node-command-agent"), StringComparison.Ordinal);
        // Option C: the bundles in one line (the version once, every system), their SHA-256 in a list that opens on demand.
        string summary = Text(cut, "add-node-command-agent-summary");
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(summary, "0123456789ab"));
        Assert.Contains("linux-x64", summary, StringComparison.Ordinal);
        Assert.Contains("linux-arm64", summary, StringComparison.Ordinal);
        Assert.DoesNotContain(x64, summary, StringComparison.Ordinal);
        var hashes = cut.Find("[data-testid=add-node-command-agent-hashes]");
        Assert.Equal("details", hashes.TagName, ignoreCase: true);
        Assert.False(hashes.HasAttribute("open"));
        Assert.Contains("SHA-256 of the 2 bundles", hashes.TextContent, StringComparison.Ordinal);
        Assert.Contains(x64, hashes.TextContent, StringComparison.Ordinal);
        Assert.Contains(arm, hashes.TextContent, StringComparison.Ordinal);
        Assert.Equal("v1 for linux-x64 · win-x64; v2 for osx-arm64", JoinCommandView.BundleSummary(
            [new AgentBundleLink("linux-x64", "u", "h1", "v1"), new AgentBundleLink("osx-arm64", "u", "h2", "v2"), new AgentBundleLink("win-x64", "u", "h3", "v1")]));

        cut.ClickAt("[data-testid=add-node-command-mode-inline]");
        string inline = Text(cut, "add-node-command-linux");
        Assert.Equal(prompt.Replace("sudo --preserve-env=MIRBADLLM_JOIN_TOKEN ", $"sudo MIRBADLLM_JOIN_TOKEN='{token}' ", StringComparison.Ordinal), inline);
        Assert.Contains("downloads the agent", Text(cut, "add-node-command-inline-note"), StringComparison.Ordinal);
    }

    [Fact]
    public void AddNode_WithoutAgentBundles_KeepsTheRunInTheFolderText()
    {
        Setup();
        var cut = RenderAddNode();

        InputAt(cut, "[data-testid=add-node-id]", "pc-office");
        cut.ClickAt("[data-testid=add-node-confirm]");

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("[data-testid=add-node-command]")), Wait);
        Assert.Contains("in the folder with install-agent.sh", Text(cut, "add-node-command-prompt-note"), StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=add-node-command-agent]"));
    }

    // ---------- Pieces ----------

    [Fact]
    public void PromptVariant_IsBuiltFromTheTokensParts_ForAJoinAndARekey()
    {
        // W8 review (MN-128): both forms come from one builder (LinuxInstallerLine), not from cutting the token out.
        var join = Issued(JoinTokenPurpose.Join, LinuxInstallerLine.Join("pc-1", "https://m:8443", "sha256:x").WithToken("abc_DEF-123"));
        Assert.Equal("sudo MIRBADLLM_JOIN_TOKEN='abc_DEF-123' ./install-agent.sh --node-id pc-1 --enroll-url https://m:8443 --ca-hash sha256:x",
            join.Commands.Linux);
        Assert.Equal("sudo ./install-agent.sh --node-id pc-1 --enroll-url https://m:8443 --ca-hash sha256:x", JoinCommandView.PromptVariant(join, null));

        var rekey = Issued(JoinTokenPurpose.Rekey, LinuxInstallerLine.Rekey("pc-1", "u1", "https://m:8443", "sha256:x").WithToken("abc_DEF-123"));
        Assert.Equal("sudo ./install-agent.sh --rekey --node-id pc-1 --node-uid u1 --enroll-url https://m:8443 --ca-hash sha256:x",
            JoinCommandView.PromptVariant(rekey, "u1"));
        Assert.DoesNotContain("abc_DEF-123", JoinCommandView.PromptVariant(rekey, "u1"), StringComparison.Ordinal);

        // A line this page cannot rebuild exactly gets no prompt form (only the master's own line is shown).
        Assert.Null(JoinCommandView.PromptVariant(rekey, null));
        Assert.Null(JoinCommandView.PromptVariant(rekey, "another-uid"));
        Assert.Null(JoinCommandView.PromptVariant(join with { Commands = new JoinCommands("./install-agent.sh --node-id pc-1") }, null));
        Assert.Null(JoinCommandView.PromptVariant(join with { CaHash = "sha256:y" }, null));

        static JoinTokenCreateResponse Issued(JoinTokenPurpose purpose, string linux) => new()
        {
            NodeId = "pc-1",
            Token = "abc_DEF-123",
            CaHash = "sha256:x",
            EnrollUrl = "https://m:8443",
            ExpiresAt = DateTimeOffset.UnixEpoch,
            Purpose = purpose,
            Commands = new JoinCommands(linux),
        };
    }

    [Fact]
    public async Task Caller_FromTheSignedInCircuitUser_UsesTheSessionHashOfItsSid()
    {
        Setup();
        var auth = _auth!;
        auth.SetAuthorized("admin");
        auth.SetClaims(new Claim(ClaimTypes.Sid, "sid-123"));

        NodeApiCaller caller = await NodeActionDialogs.ResolveCallerAsync(_ctx.Services, "spark.lan");

        Assert.Equal(AuditActors.Admin(AuditActorResolver.SessionHash("sid-123")), caller.Actor);
        Assert.Equal("spark.lan", caller.RequestHost);
    }

    [Fact]
    public async Task AgentUpdate_ViewOperationsSelectsTheTabAndPersistsItsUrl()
    {
        Setup();
        await Nodes.UpsertAsync(Approved("pc-office"));
        _cache.Set(Live("pc-office", NodeState.Degraded) with
        {
            AgentVersion = "1.0.0+111111111111",
            OpenOperations = [new NodeOperationSummary("update-1", OperationKinds.AgentUpdate, "target-build",
                OperationState.Running, OperationStages.Downloading, _time.GetUtcNow())],
        });
        Navigate("/nodes/pc-office");
        var cut = RenderDetail("pc-office");

        cut.ClickAt("[data-testid=agent-update-operations]");

        cut.WaitForAssertion(() => Assert.Equal("true", cut.Find("[data-testid=node-tabs-tab-operations]").GetAttribute("aria-selected")), Wait);
        Assert.Contains("tab=operations", _ctx.Services.GetRequiredService<NavigationManager>().Uri, StringComparison.Ordinal);
    }

    // ---------- Harness ----------

    private void Setup(bool loginEnabled = true)
    {
        _ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        _auth = _ctx.AddAuthorization();
        _auth.SetAuthorized("admin");
        _auth.SetClaims(TestAdmin.User.Claims.ToArray()); // a circuit without a signed-in user unless a test signs one in
        _module = _ctx.JSInterop.SetupModule("./interop.js");
        _module.Setup<bool>("copyText", _ => true).SetResult(true);
        var services = _ctx.Services;
        services.AddLogging();
        services.AddOptions();
        services.Configure<MirbadLLMOptions>(o => o.DataPath = DataDir);
        services.AddSingleton<TimeProvider>(_time);
        services.AddSingleton<INodeRegistry>(_ => (INodeRegistry?)_gatedNodes ?? Nodes);
        services.AddSingleton<IModelRegistry>(_ => Models);
        services.AddSingleton<IAuditLog>(_ => Audit);
        services.AddSingleton(_ca);
        services.AddSingleton<INodeStatusCache>(_cache);
        services.AddSingleton<IMetricsHistory>(_history);
        services.AddOptions<AuthOptions>().Configure(o => o.AdminPassword = loginEnabled ? Password : null);
        services.AddMirbadLLMAdminReauth();
        services.AddMirbadLLMNodeApi(new ConfigurationBuilder().Build());
    }

    /// <summary>Renders the list and waits for its first read (the real registries read files asynchronously).</summary>
    private IRenderedComponent<Nodes> RenderList()
    {
        var cut = _ctx.Render<Nodes>();
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=nodes-loading]")), Wait);
        return cut;
    }

    /// <summary>Renders the Add node page and waits for its read of the registered nodes (the id check needs it).</summary>
    private IRenderedComponent<AddNode> RenderAddNode()
    {
        var cut = _ctx.Render<AddNode>();
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=add-node-id-checking]")), Wait);
        return cut;
    }

    /// <summary>Renders a node's detail page and waits for its first read.</summary>
    private IRenderedComponent<NodeDetail> RenderDetail(string id)
    {
        var cut = _ctx.Render<NodeDetail>(p => p.Add(x => x.Id, id));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=node-loading]")), Wait);
        return cut;
    }

    private void Navigate(string uri) => _ctx.Services.GetRequiredService<NavigationManager>().NavigateTo(uri);

    /// <summary>Mints a join token through the service and enrolls through the real enrollment service; returns the pending pin.</summary>
    private async Task<string> PendingAsync(string nodeId)
    {
        var issued = await Admin.CreateJoinTokenAsync(new JoinTokenCreateRequest { NodeId = nodeId, Password = Password }, TestCaller);
        return await EnrollAsync(issued.Token, nodeId);
    }

    private async Task<string> EnrollAsync(string token, string nodeId)
    {
        using var service = new EnrollmentService(
            Nodes,
            _ca,
            Options.Create(new EnrollmentOptions()),
            Options.Create(new RegistryMigrationOptions()),
            _time,
            NullLogger<EnrollmentService>.Instance);
        using ECDsa key = PkiDefaults.CreateKey();
        EnrollmentResult result = await service.EnrollAsync(new EnrollRequest
        {
            Token = token,
            NodeId = nodeId,
            CsrPem = CertificateSigningRequests.CreatePem(key, nodeId),
            Addresses = [$"https://{AgentIp}:9443"],
            Capabilities = PcCaps() with { Gpus = [PcCaps().Gpus[0]], Os = new NodeOsInfo("linux", "Ubuntu 24.04 LTS") },
        }, IPAddress.Parse(AgentIp));
        Assert.Equal(EnrollmentStatus.Enrolled, result.Status);
        return Spki.Sha256(key);
    }

    private static NodeRecord Approved(string id, string? pin = null) => new()
    {
        Id = id,
        Uid = id + "-uid",
        Address = $"https://{id}.lan:9443",
        Approved = true,
        CertSpkiSha256 = pin ?? Pin(),
        MemoryReserveGiB = 4,
    };

    private static string Pin()
    {
        using ECDsa key = PkiDefaults.CreateKey();
        return Spki.Sha256(key);
    }

    private static ModelDefinition Placed(string id, string node) =>
        new() { Id = id, ServedName = id, ModelPath = id, MemoryBudgetGiB = 20, Placement = new ModelPlacement(node) };

    private static NodeCapabilities PcCaps() => new()
    {
        Protocol = new ProtocolRange(1, 1),
        AgentVersion = "1.1.0",
        Os = new NodeOsInfo("windows", "Windows 11 Pro"),
        Arch = "amd64",
        Memory = new NodeMemoryInfo(MemoryModel.Discrete, 64),
        Gpus =
        [
            new GpuCapability { Index = 0, Uuid = "GPU-a", Name = "NVIDIA GeForce RTX 4060 Ti", MemoryTotalGiB = 16 },
            new GpuCapability { Index = 1, Uuid = "GPU-b", Name = "NVIDIA GeForce RTX 4060 Ti", MemoryTotalGiB = 16 },
        ],
    };

    private NodeLiveStatus Live(string id, NodeState state) => new()
    {
        NodeId = id,
        NodeUid = id + "-uid",
        Address = $"https://{id}.lan:9443",
        State = state,
        LastContact = _time.GetUtcNow().AddSeconds(-3),
        Capabilities = PcCaps(),
    };

    private NodeLiveStatus Dgx() => new()
    {
        NodeId = "dgx",
        NodeUid = "dgx-uid",
        DisplayName = "DGX Spark",
        Address = "https://127.0.0.1:9443",
        State = NodeState.Online,
        LastContact = _time.GetUtcNow().AddSeconds(-2),
        AgentVersion = "1.0.0",
        AgentProtocol = new ProtocolRange(1, 1),
        SelectedProtocol = 1,
        Capabilities = new NodeCapabilities
        {
            Protocol = new ProtocolRange(1, 1),
            AgentVersion = "1.0.0",
            Os = new NodeOsInfo("linux", "Ubuntu 24.04 LTS", "6.11.0-nvidia"),
            Arch = "arm64",
            Cpu = new NodeCpuInfo(20, "Cortex-X925"),
            Memory = new NodeMemoryInfo(MemoryModel.Unified, 119.7),
            Gpus = [new GpuCapability { Index = 0, Uuid = "GPU-gb10", Name = "NVIDIA GB10", SharesHostMemory = true, ComputeCapability = "12.1" }],
            Runtimes = [new RuntimeCapability { Kind = RuntimeKind.Vllm, Delivery = LaunchDelivery.Container, Available = true }],
        },
        Memory = new NodeMemorySnapshot { Model = MemoryModel.Unified, HostTotalGiB = 119.7, HostAvailableGiB = 70 },
        Runtimes = [new NodeModelRuntime { ModelId = "qwen", NodeId = "dgx", State = ModelState.Ready }],
        CertNotAfter = _time.GetUtcNow().AddDays(80),
    };

    private static string Text<T>(IRenderedComponent<T> cut, string testId)
        where T : IComponent => cut.Find($"[data-testid={testId}]").TextContent.Trim();

    private static void InputAt<T>(IRenderedComponent<T> cut, string selector, string value)
        where T : IComponent =>
        cut.InvokeAsync(() => cut.Find(selector).InputAsync(new ChangeEventArgs { Value = value })).GetAwaiter().GetResult();

    private static void Submit<T>(IRenderedComponent<T> cut)
        where T : IComponent =>
        cut.InvokeAsync(() => cut.Find("[data-testid=node-settings-form]").SubmitAsync()).GetAwaiter().GetResult();

    private sealed class FakeCache : INodeStatusCache
    {
        private readonly Lock _gate = new();
        private List<NodeLiveStatus> _nodes = [];
        private long _version;

        public long Version => Interlocked.Read(ref _version);

        public void Set(params NodeLiveStatus[] nodes)
        {
            lock (_gate)
            {
                _nodes = [.. nodes];
            }

            Interlocked.Increment(ref _version);
        }

        public IReadOnlyList<NodeLiveStatus> ListNodes()
        {
            lock (_gate)
            {
                return [.. _nodes];
            }
        }

        public NodeLiveStatus? GetNode(string nodeId) => ListNodes().FirstOrDefault(n => n.NodeId == nodeId);

        public NodeModelRuntime? GetRuntime(string modelId) => ListRuntimes().FirstOrDefault(r => r.ModelId == modelId);

        public IReadOnlyList<NodeModelRuntime> ListRuntimes(string? nodeId = null) =>
            [.. ListNodes().Where(n => nodeId is null || n.NodeId == nodeId).SelectMany(n => n.Runtimes)];

        public ServedModelRoute? ResolveServedName(string servedName) => null;

        public Task RefreshModelAsync(string modelId, CancellationToken ct = default) => Task.CompletedTask;

        public Task RefreshNodeAsync(string nodeId, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class FakeFencing(params NodeFencingStatus[] nodes) : IFencingCoordinator
    {
        public long Version => 1;

        public FencingStatus GetStatus() => new() { InstanceId = "master-1", Epoch = 5, Nodes = nodes };

        public Task<TakeoverRecord> TakeOverAsync(string actor, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<TakeoverRecord> ContinueAsync(string nodeId, string takeoverId, long agentEpoch, string actor, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }
}

/// <summary>The real registry, whose <c>ListAsync</c> can be held until released (an Add node dialog's read in flight).</summary>
internal sealed class GatedNodeRegistry(JsonNodeRegistry inner) : INodeRegistry
{
    private volatile TaskCompletionSource? _gate;

    public void Hold() => _gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Release() => Interlocked.Exchange(ref _gate, null)?.TrySetResult();

    public async Task<IReadOnlyList<NodeRecord>> ListAsync(CancellationToken ct = default)
    {
        if (_gate is { } gate)
        {
            await gate.Task.WaitAsync(ct);
        }

        return await inner.ListAsync(ct);
    }

    public Task<NodeRecord?> GetAsync(string id, CancellationToken ct = default) => inner.GetAsync(id, ct);

    public Task UpsertAsync(NodeRecord node, CancellationToken ct = default) => inner.UpsertAsync(node, ct);

    public Task<NodeRecord?> UpdateAsync(string id, Func<NodeRecord, NodeRecord> update, CancellationToken ct = default) => inner.UpdateAsync(id, update, ct);

    public Task<bool> RevokeAsync(string id, CancellationToken ct = default) => inner.RevokeAsync(id, ct);

    public Task<bool> DeleteAsync(string id, CancellationToken ct = default) => inner.DeleteAsync(id, ct);

    public Task<JoinTokenIssue> CreateJoinTokenAsync(string nodeId, TimeSpan lifetime, JoinTokenPurpose purpose, CancellationToken ct = default) =>
        inner.CreateJoinTokenAsync(nodeId, lifetime, purpose, ct);

    public Task<JoinTokenConsumption> TryConsumeJoinTokenAsync(string token, string nodeId, CancellationToken ct = default) =>
        inner.TryConsumeJoinTokenAsync(token, nodeId, ct);

    public Task<IReadOnlyList<JoinTokenRecord>> ListJoinTokensAsync(CancellationToken ct = default) => inner.ListJoinTokensAsync(ct);

    public Task<int> ExpireUnusedJoinTokensAsync(string nodeId, CancellationToken ct = default) => inner.ExpireUnusedJoinTokensAsync(nodeId, ct);

    public Task<int> PruneJoinTokensAsync(TimeSpan olderThan, CancellationToken ct = default) => inner.PruneJoinTokensAsync(olderThan, ct);
}
