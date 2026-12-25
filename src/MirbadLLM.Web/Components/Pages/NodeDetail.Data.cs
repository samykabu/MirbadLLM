using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.Orchestration.Nodes;
using MirbadLLM.Orchestration.Pki;
using MirbadLLM.Web.Api;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.Web.Components.Pages;

/// <summary>
/// A node's page (option C, design "node"; changes.md 6.10 to 6.25): what the page reads and how often, the words it
/// puts on what it read, and the node actions it opens. The markup is in NodeDetail.razor, the Settings form in
/// NodeDetail.Settings.cs.
/// </summary>
public partial class NodeDetail
{
    private const int AuditLines = 200;

    /// <summary>How long the page waits for a node's status snapshot before it shows the page without it.</summary>
    private static readonly TimeSpan AgentStatusTimeout = TimeSpan.FromSeconds(5);

    // Same pacing as the list: the shared 5 s refresh, then a direct read of the node cache and registry.
    private const LiveNeeds Needs = LiveNeeds.Models;

    [Inject]
    private IServiceProvider ServiceProvider { get; set; } = default!;

    [Inject]
    private NavigationManager Nav { get; set; } = default!;

    [Inject]
    private ILogger<NodeDetail> Log { get; set; } = default!;

    private INodeStatusCache? _cache;
    private INodeRegistry? _registry;
    private IAuditLog? _audit;
    private IFencingCoordinator? _fencing;
    private IMetricsHistory? _history;
    private ModelJobService? _jobs;
    private NodeAdminService? _admin;
    private CertificateRotationService? _rotation;
    private CaRotationService? _caRotation;
    private MasterTrustStore? _trust;
    private NodeApiCaller? _caller;
    private IAgentClientFactory? _agents;
    private TimeProvider _time = TimeProvider.System;
    private LiveDataService? _live;
    private bool _ownsLive;
    private IDisposable? _subscription;

    private Nodes.NodeRow? _row;
    private IReadOnlyList<Nodes.NodeRow> _rows = [];
    private IReadOnlyList<ModelDefinition>? _models;
    private bool _loaded;
    private string? _loadedId;

    /// <summary>Why the last reading failed, in plain words; the page keeps the reading before it (D-18).</summary>
    private string? _error;

    /// <summary>When the figures on the page were read. It moves only when a reading succeeds (FL-16, D-18).</summary>
    private DateTimeOffset? _readAt;

    private DateTimeOffset _now;
    private string _tab = "overview";
    private Outcome? _outcome;
    private NodeActionRequest? _action;
    private NodeStorageCleanup? _cleanup;

    private IReadOnlyList<AuditRecord>? _auditLines;
    private string? _auditError;
    private int _auditPage = 1;
    private int? _auditSize;
    private bool _failedOnly;
    private string _from = "all";
    private int _opsPage = 1;
    private int? _opsSize;
    private int _modelsPage = 1;
    private int? _modelsSize;

    /// <summary>How many of the node's managed services are Failed (the Services tab's "1 failed"); null when not read.</summary>
    private int? _failedServices;
    private int _servicesReadVersion;

    private AgentStatusRead? _agentStatus;
    private string? _agentStatusError;
    private int _agentReadVersion;

    /// <summary>The node agent's own status snapshot (health codes, clock, downloads) and when the master read it.</summary>
    private sealed record AgentStatusRead(string NodeId, StatusSnapshot Snapshot, DateTimeOffset ReadAt);

    /// <summary>A line of "Why this node is Degraded": what, why in plain words (optional), and its health code if known.</summary>
    private sealed record ReasonLine(string Text, string? Code);

    private JobSnapshot? JobHere => _jobs?.JobOnNode(Id);

    private bool Pending => _row?.Record is { Approved: false, Revoked: false };

    /// <summary>Unused model files can be offered: the master reaches node folders and an admin session acts.</summary>
    private bool CleanupAvailable => _caller is not null && ServiceProvider.GetService<Orchestration.Multinode.RemoteModelFolders>() is not null;

    private IReadOnlyList<TabItem> TabItems
    {
        get
        {
            var row = _row;
            int? gpus = row?.Capabilities?.Gpus.Count is 0 && row is not null && IsMac(row) && LatestSample(row.Id)?.Gpu is not null
                ? 1
                : row?.Capabilities?.Gpus.Count;
            return
            [
                new("overview", "Overview"),
                new("gpus", "GPUs", Count: gpus, CountNoun: gpus == 1 ? "GPU" : "GPUs"),
                new("services", "Services", BadgeText: _failedServices > 0 ? $"{_failedServices} failed" : null, BadgeIcon: "state-failed", BadgeClass: "failed"),
                new("operations", "Operations", Count: row is null ? null : row.OpenOperations.Count + (JobHere is null ? 0 : 1), CountNoun: "open"),
                new("settings", "Settings", BadgeText: row is not null && CaPending(row.Id) ? "CA rotation" : null, BadgeIcon: "restart", BadgeClass: "starting"),
            ];
        }
    }

    /// <summary>
    /// Tabs of the earlier layout and where their content lives now (Models on Overview, Recent commands under Operations,
    /// Certificates under Settings), so an old link still opens the right place.
    /// </summary>
    public static string TabFor(string? requested) => requested switch
    {
        "models" => "overview",
        "commands" => "operations",
        "certificates" => "settings",
        "gpus" or "services" or "operations" or "settings" => requested,
        _ => "overview",
    };

    protected override async Task OnInitializedAsync()
    {
        _cache = ServiceProvider.GetService<INodeStatusCache>();
        _registry = ServiceProvider.GetService<INodeRegistry>();
        _time = ServiceProvider.GetService<TimeProvider>() ?? TimeProvider.System;
        _now = _time.GetUtcNow();
        if (NodeSelector.FromQuery(Nav, "tab") is { } requestedTab)
        {
            _tab = TabFor(requestedTab);
            if (!string.Equals(_tab, requestedTab, StringComparison.Ordinal))
            {
                UrlQuery.For(Nav).Replace("tab", _tab == "overview" ? null : _tab);
            }
        }

        if (_cache is null && _registry is null)
        {
            return;
        }

        _audit = ServiceProvider.GetService<IAuditLog>();
        _fencing = ServiceProvider.GetService<IFencingCoordinator>();
        _history = ServiceProvider.GetService<IMetricsHistory>();
        _jobs = ServiceProvider.GetService<ModelJobService>();
        _admin = ServiceProvider.GetService<NodeAdminService>();
        _rotation = ServiceProvider.GetService<CertificateRotationService>();
        _caRotation = ServiceProvider.GetService<CaRotationService>();
        _trust = ServiceProvider.GetService<MasterTrustStore>();
        _agents = ServiceProvider.GetService<IAgentClientFactory>();
        if (_admin is not null)
        {
            _caller = await NodeActionDialogs.ResolveCallerAsync(ServiceProvider, Nodes.PageHost(Nav), Nav.BaseUri);
        }

        _live = LiveDataService.Resolve(ServiceProvider, out _ownsLive);
        await LoadAsync(await _live.GetAsync(Needs));
        _subscription = _live.Subscribe(Needs, snapshot => InvokeAsync(async () =>
        {
            await LoadAsync(snapshot);
            StateHasChanged();
        }));
    }

    protected override async Task OnParametersSetAsync()
    {
        // The router reuses this component for another /nodes/{id} (the switcher): show that node at once.
        if (_live?.Current is { } current && _loadedId is not null && !string.Equals(_loadedId, Id, StringComparison.Ordinal))
        {
            _outcome = null;
            _form = null;
            _saveOutcome = null;
            _row = null;
            _readAt = null;
            _auditLines = null;
            _failedServices = null;
            await LoadAsync(current);
        }
    }

    private async Task LoadAsync(LiveSnapshot snapshot)
    {
        _now = _time.GetUtcNow();
        try
        {
            var record = _registry is null ? null : await _registry.GetAsync(Id);
            var live = _cache?.GetNode(Id);
            _models = snapshot.Models;
            var row = (record is null || record.Revoked) && live is null ? null : Nodes.Merge(record, live, _models);
            _row = row?.State == NodeState.Revoked ? null : row;
            _rows = await Nodes.BuildRowsAsync(_cache, _registry, _models);
            _error = null;
            _readAt = _now;
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            // The figures on the page stay those of the last good reading, and the stamp keeps its time (D-18).
            LogReadFailed(Log, ex, Id);
            _error = $"{Id} was not read: the master could not read its node registry.";
        }

        if (_row is not null && _tab == "operations")
        {
            await LoadAuditAsync();
        }

        // Overview (reason help), Operations (downloads) and GPUs (clock) all read it; it never holds the page back.
        BeginAgentStatusRead(_row);
        BeginServicesRead(_row);

        _loaded = true;
        _loadedId = Id;
    }

    private async Task ReloadAsync()
    {
        if (_live is not null)
        {
            await LoadAsync(await _live.RefreshAsync());
        }
    }

    /// <summary>Recent audit lines about this node (design §12.1 "Recent commands", MN-116), newest first.</summary>
    private async Task LoadAuditAsync()
    {
        if (_audit is null)
        {
            _auditLines = null;
            return;
        }

        try
        {
            var lines = await _audit.ReadAsync(new AuditQuery { NodeId = Id, Max = AuditLines });
            // A "Clear history" of the earlier page hid older lines from every admin; the filter of this page is the
            // viewer's own (changes.md 6.19), so those markers hide nothing any more and are not actions on the node.
            _auditLines = [.. lines.Where(line => line.Action != HistoryClearMarker)];
            _auditError = null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            LogAuditFailed(Log, ex, Id);
            _auditError = $"The history of {Id} was not read: the master could not read its audit log.";
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Node page: reading node {NodeId} failed")]
    private static partial void LogReadFailed(ILogger logger, Exception exception, string nodeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Node page: the services of {NodeId} were not read for the Services tab's count")]
    private static partial void LogServicesNotRead(ILogger logger, Exception exception, string nodeId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Node page: reading the audit log for {NodeId} failed")]
    private static partial void LogAuditFailed(ILogger logger, Exception exception, string nodeId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Node page: saving the settings of {NodeId} failed")]
    private static partial void LogSaveFailed(ILogger logger, Exception exception, string nodeId);

    /// <summary>The marker the earlier page wrote for "Clear history".</summary>
    internal const string HistoryClearMarker = "node.history.clear";

    private async Task OnTabChangedAsync(string tab)
    {
        _tab = tab;
        if (tab == "operations")
        {
            await LoadAuditAsync();
        }

        if (tab is "overview" or "operations" or "gpus")
        {
            await LoadAgentStatusAsync(_row);
        }
    }

    private async Task ViewUpdateOperationsAsync()
    {
        UrlQuery.For(Nav).Replace("tab", "operations");
        await OnTabChangedAsync("operations");
    }

    private Task OpenTabAsync(string tab)
    {
        UrlQuery.For(Nav).Replace("tab", tab == "overview" ? null : tab);
        return OnTabChangedAsync(tab);
    }

    // ---- Node actions ----------------------------------------------------------------------------------------------

    private void Pick(NodeActionRequest request)
    {
        _outcome = null;
        _action = request;
    }

    private async Task OnActionDoneAsync(NodeActionResult result)
    {
        _outcome = result.Outcome;
        _approved = result.Action == NodeAction.Approve ? result.NodeId : null;
        // The record changed: the Settings form starts from the stored values again, unless it holds an unsaved edit
        // (missed 22: a drain or a rotation no longer throws an edit away).
        if (_row is null || !SettingsDirty(_row))
        {
            _form = null;
        }

        await ReloadAsync();
    }

    /// <summary>The node just approved here: its result links to Add model on it, as on the Nodes page.</summary>
    private string? _approved;

    // ---- The agent's own status (downloads, clock, health codes) ---------------------------------------------------

    /// <summary>
    /// True for a node whose detail page reads its agent's status snapshot (health codes, clock, downloads): a serving
    /// Windows/native details, and structured health reasons for any reachable Degraded node.
    /// </summary>
    public static bool UsesAgentDetails(Nodes.NodeRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (!row.IsServing || row.Capabilities is not { } caps)
        {
            return false;
        }

        return row.State == NodeState.Degraded || IsWindows(row)
            || caps.Features.Contains(AgentFeatures.DownloadsHfNative, StringComparer.Ordinal)
            || caps.Features.Contains(AgentFeatures.RuntimeLlamaCppProcess, StringComparer.Ordinal);
    }

    /// <summary>
    /// Starts the agent-status read without waiting for it (MN-239 item 6, D131): the page renders at once and fills in
    /// when the read lands. <see cref="LoadAgentStatusAsync"/>'s version guard drops an answer a newer read has overtaken.
    /// </summary>
    private void BeginAgentStatusRead(Nodes.NodeRow? row) => _ = InvokeAsync(async () =>
    {
        await LoadAgentStatusAsync(row);
        try
        {
            StateHasChanged();
        }
        catch (ObjectDisposedException)
        {
            // The page was left while the read was still out; nothing to render.
        }
    });

    /// <summary>
    /// Reads the node's managed services for the Services tab's count of failed ones (cov 64, the design's "1 failed"), with
    /// each refresh and without holding the page back, as the Services page reads them. A failed read shows no count: the
    /// tab itself says why.
    /// </summary>
    private void BeginServicesRead(Nodes.NodeRow? row)
    {
        int version = ++_servicesReadVersion;
        var hostServices = ServiceProvider.GetService<INodeHostServices>();
        if (row is null || hostServices is null || !NodeServices.SupportsServices(row.Capabilities))
        {
            _failedServices = null;
            return;
        }

        string nodeId = row.Id;
        _ = InvokeAsync(async () =>
        {
            int? failed = null;
            try
            {
                using var timeout = new CancellationTokenSource(AgentStatusTimeout);
                if (await hostServices.ForNodeAsync(nodeId, timeout.Token) is { } manager)
                {
                    var snapshot = await manager.ListAsync(timeout.Token);
                    failed = snapshot.Services.Count(s => s.State == HostServiceState.Failed);
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                LogServicesNotRead(Log, ex, nodeId);
            }

            if (version != _servicesReadVersion)
            {
                return; // a newer read (or another node) owns the count
            }

            _failedServices = failed;
            try
            {
                StateHasChanged();
            }
            catch (ObjectDisposedException)
            {
                // The page was left while the read was out.
            }
        });
    }

    /// <summary>Reads the node agent's status snapshot (one read per refresh, bounded); a failure only says so, in words.</summary>
    private async Task LoadAgentStatusAsync(Nodes.NodeRow? row)
    {
        int version = ++_agentReadVersion;
        if (row is null || _agents is null || !UsesAgentDetails(row))
        {
            _agentStatus = null;
            _agentStatusError = null;
            return;
        }

        string nodeId = row.Id;
        try
        {
            using var timeout = new CancellationTokenSource(AgentStatusTimeout);
            StatusSnapshot snapshot = await _agents.GetClient(nodeId).GetStatusAsync(timeout.Token);
            if (version == _agentReadVersion)
            {
                _agentStatus = new AgentStatusRead(nodeId, snapshot, _time.GetUtcNow());
                _agentStatusError = null;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (version == _agentReadVersion)
            {
                _agentStatus = null;
                _agentStatusError = AgentStatusFailure(nodeId, ex);
            }
        }
    }

    /// <summary>"node-b's own status (downloads, clock) was not read: the agent did not answer within 5 s." Never the exception's text (XC-05).</summary>
    public static string AgentStatusFailure(string nodeId, Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        string cause = exception switch
        {
            OperationCanceledException or TimeoutException => "the agent did not answer within 5 s",
            HttpRequestException or AgentUnreachableException => "the agent could not be reached",
            _ => "the agent's answer could not be read",
        };
        return $"{nodeId}'s own status (downloads, clock) was not read: {cause}.";
    }

    private AgentStatusRead? StatusOf(Nodes.NodeRow row) => _agentStatus is { } status && status.NodeId == row.Id ? status : null;

    // ---- Why this node needs you -----------------------------------------------------------------------------------

    /// <summary>The health codes the agent reported (and a clock skew the master measured), with their message.</summary>
    private Dictionary<string, string> HealthCodes(Nodes.NodeRow row)
    {
        var codes = new Dictionary<string, string>(StringComparer.Ordinal);
        if (StatusOf(row) is not { } status)
        {
            return codes;
        }

        foreach (var reason in status.Snapshot.Health.Reasons)
        {
            codes.TryAdd(reason.Code, reason.Message);
        }

        if ((status.Snapshot.Time - status.ReadAt).Duration() > Protocol.DegradedClockSkew)
        {
            codes.TryAdd(HealthReasonCodes.ClockSkew, "");
        }

        return codes;
    }

    /// <summary>Each reason the master gives for the node's state, with the health code it came from when it is known.</summary>
    private List<ReasonLine> ReasonLines(Nodes.NodeRow row)
    {
        var codes = HealthCodes(row);
        return [.. row.Reasons.Select(reason => new ReasonLine(ReasonText(reason), CodeOf(reason, codes)))];
    }

    private static string? CodeOf(string reason, Dictionary<string, string> codes)
    {
        if (CodePrefix().Match(reason) is { Success: true } prefix)
        {
            return prefix.Groups[1].Value;
        }

        if (reason.StartsWith("Clock skew", StringComparison.Ordinal))
        {
            return HealthReasonCodes.ClockSkew;
        }

        return codes.FirstOrDefault(c => c.Value.Length > 0 && string.Equals(c.Value.Trim(), reason.Trim(), StringComparison.Ordinal)).Key;
    }

    /// <summary>
    /// A reason as the page says it: without the health code the master puts in front of some ("placed_gpu_missing: …",
    /// KIT rule 11), and with a model's id unquoted. A time the master writes as "2026-12-23 14:27:35Z" (its reasons keep
    /// main's text for the API and MCP) reads in the console's date form, "23 Dec 14:27" (XC-09).
    /// </summary>
    public static string ReasonText(string reason)
    {
        ArgumentNullException.ThrowIfNull(reason);
        string text = CodePrefix().Replace(reason, "").Trim();
        // Only a reason that lost its code starts in lower case mid-sentence; "hostd unavailable." keeps its program name.
        text = text.Length > 0 && text.Length < reason.Trim().Length && char.IsLower(text[0]) ? char.ToUpperInvariant(text[0]) + text[1..] : text;
        return UtcStamp().Replace(text, m =>
            UiFormat.ShortDate(DateTimeOffset.ParseExact(m.Value, "yyyy-MM-dd HH:mm:ss'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal)));
    }

    /// <summary>
    /// The short form of a reason for the object bar (changes.md 6.10): its first clause, without the code, the figures in
    /// brackets or what follows. "The models volume has 3.3 % free (below 5 %)." reads "The models volume has 3.3 % free".
    /// </summary>
    public static string ShortReason(string reason)
    {
        string text = ReasonText(reason);
        if (PlacedGpuModel().Match(reason) is { Success: true } placed)
        {
            return $"{placed.Groups[1].Value} is placed on a GPU the node no longer reports";
        }

        int cut = text.Length;
        foreach (string stop in new[] { " (", "; ", ". " })
        {
            int at = text.IndexOf(stop, StringComparison.Ordinal);
            if (at > 0 && at < cut)
            {
                cut = at;
            }
        }

        return text[..cut].TrimEnd('.', ' ');
    }

    /// <summary>The model a "placed_gpu_missing" reason names.</summary>
    private static string? PlacedModel(string reason) => PlacedGpuModel().Match(reason) is { Success: true } m ? m.Groups[1].Value : null;

    [GeneratedRegex(@"^([a-z]+_[a-z0-9_]+):\s+", RegexOptions.CultureInvariant)]
    private static partial Regex CodePrefix();

    [GeneratedRegex(@"\b\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}Z", RegexOptions.CultureInvariant)]
    private static partial Regex UtcStamp();

    [GeneratedRegex(@"model '([^']+)' is placed on GPU", RegexOptions.CultureInvariant)]
    private static partial Regex PlacedGpuModel();

    /// <summary>What needs the operator besides the state's reasons: the certificate, a failed rotation, the agent's build.</summary>
    private List<Nodes.NodeAlert> AlertsOf(Nodes.NodeRow row) =>
        // Open operations have their tab, and failed models are listed with their cause on Overview: not repeated here.
        [.. Nodes.Alerts(row, _now).Where(a => a.Key is not ("ops" or "models"))];

    /// <summary>Every reason and alert in short form, for the object bar on every tab.</summary>
    private List<string> BarReasons(Nodes.NodeRow row)
    {
        var lines = row.State == NodeState.Online ? [] : row.Reasons.Select(ShortReason).ToList();
        lines.AddRange(AlertsOf(row).Select(a => a.Text));
        if (FencingText(row.Id) is not null)
        {
            lines.Add("fenced");
        }

        return lines;
    }

    /// <summary>The help line for a Degraded reason code, or null for a code without one.</summary>
    public static string? ReasonHelpText(string code, bool windows) => code switch
    {
        HealthReasonCodes.ModelRootLow =>
            "Low disk space can prevent model downloads and agent state writes. Free space on the disk containing each affected volume until it meets the threshold in the warning. " +
            "If models and cache share a disk, freeing space on that disk addresses both warnings.",
        HealthReasonCodes.GpuExternalUseHigh =>
            "Another program on this machine (a game, a 3D or video app, a browser) uses more GPU memory than the GPU's reserve. " +
            "Models keep running, but new starts on that GPU may be refused. Close the program, or raise the GPU's reserve under Settings.",
        HealthReasonCodes.ExecutableUnverified => windows
            ? "An installed llama.cpp version no longer matches its install manifest, so launches that use it are refused; other versions keep working. " +
              "Install it again on the PC: in Windows PowerShell run as administrator, run .\\install-agent.ps1 -LlamaCpp from the agent's folder."
            : "An installed llama.cpp version no longer matches its install manifest, so launches that use it are refused; other versions keep working. " +
              "Install it again on the node.",
        HealthReasonCodes.ClockSkew => windows
            ? "The PC's clock is off the master's. Above 5 minutes the agent refuses every change. Check the Windows Time service: w32tm /query /status, then w32tm /resync."
            : "The node's clock is off the master's. Above 5 minutes the agent refuses every change. Check its time synchronization.",
        _ => null,
    };

    private static readonly string[] HelpOrder =
        [HealthReasonCodes.ModelRootLow, HealthReasonCodes.GpuExternalUseHigh, HealthReasonCodes.ExecutableUnverified, HealthReasonCodes.ClockSkew];

    /// <summary>Help lines for codes the agent reported that match none of the master's reasons (they still need saying).</summary>
    private List<(string Code, string Text)> UnmatchedHelp(Nodes.NodeRow row, List<ReasonLine> reasons)
    {
        var codes = HealthCodes(row);
        return [.. HelpOrder.Where(code => codes.ContainsKey(code) && reasons.All(r => r.Code != code))
            .Select(code => (code, ReasonHelpText(code, IsWindows(row))))
            .Where(h => h.Item2 is not null)
            .Select(h => (h.code, h.Item2!))];
    }

    /// <summary>"In step with the master (under 1 s apart)", "12 s ahead of the master", "45 s behind the master (Degraded above 30 s; …)".</summary>
    public static string ClockText(TimeSpan agentMinusMaster)
    {
        double seconds = Math.Abs(agentMinusMaster.TotalSeconds);
        if (seconds < 1)
        {
            return "In step with the master (under 1 s apart)";
        }

        string side = agentMinusMaster > TimeSpan.Zero ? "ahead of" : "behind";
        string amount = seconds < 120
            ? string.Create(CultureInfo.InvariantCulture, $"{seconds:0} s")
            : string.Create(CultureInfo.InvariantCulture, $"{seconds / 60:0.#} min");
        string text = $"{amount} {side} the master";
        if (seconds > Protocol.DegradedClockSkew.TotalSeconds)
        {
            text += string.Create(CultureInfo.InvariantCulture,
                $" (Degraded above {Protocol.DegradedClockSkew.TotalSeconds:0} s; above 5 min the agent refuses changes)");
        }

        return text;
    }

    /// <summary>The alert line with its detail where the list's short form needs one.</summary>
    private string AlertDetail(Nodes.NodeRow row, Nodes.NodeAlert alert) => alert.Key switch
    {
        "cert" => $"The certificate expires {Nodes.CertExpiryText(row.CertNotAfter, _now)}. The master renews it on its own; re-pair the node if it has expired.",
        "rotation" => row.RotationError ?? alert.Text, // names the rotation, the cause and the next step (FailureText)
        "agent" => $"It speaks {Nodes.ProtocolText(row)}; this master speaks protocol {Protocol.CurrentVersion}.",
        "build" => $"The agent is {ProductVersion.Display(row.AgentVersion)}, MirbadLLM is {ProductVersion.Display(ProductVersion.Controller)}.",
        _ => alert.Text,
    };

    private string? FencingText(string nodeId)
    {
        if (_fencing?.GetStatus().Nodes.FirstOrDefault(n => string.Equals(n.NodeId, nodeId, StringComparison.Ordinal)) is not { } node)
        {
            return null;
        }

        string epoch = node.AgentEpoch is { } e ? e.ToString(CultureInfo.InvariantCulture) : UiFormat.Missing;
        return node.State switch
        {
            NodeFencingState.Stale => $"Fencing: this agent follows another master with a higher epoch ({epoch}); it refuses this master's commands until a takeover.",
            NodeFencingState.Competing => $"Fencing: another master drives this agent at the same epoch ({epoch}); it refuses this master's commands.",
            NodeFencingState.PendingTakeover => "Fencing: unreachable during the last takeover; it accepts this master's epoch on its next command.",
            NodeFencingState.NeedsContinuation => $"Fencing: returned holding epoch {epoch}, not below this master's; continue the takeover for this node from the banner.",
            _ => null,
        };
    }

    // ---- The node switcher -----------------------------------------------------------------------------------------

    /// <summary>A node that needs the operator: not Online, draining, waiting for approval, or with an alert.</summary>
    private bool NeedsYou(Nodes.NodeRow row) =>
        row.State != NodeState.Online || row.Draining || AlertsOf(row).Count > 0;

    /// <summary>"2 × RTX 4060 Ti 16.0 GiB · Windows 11 Pro · agent from another build" for a line of the switcher.</summary>
    private string SwitchLine(Nodes.NodeRow row) => string.Join(" · ", new[]
    {
        row.Capabilities is null ? null : Nodes.GpuText(row.Capabilities),
        row.Capabilities?.Os.Description,
        row.State == NodeState.PendingApproval && row.Record?.EnrolledAt is { } at ? $"enrolled {UiFormat.Elapsed(at, _now)} ago" : null,
        BarReasons(row).FirstOrDefault(),
    }.Where(p => !string.IsNullOrWhiteSpace(p)));

    // ---- GPUs and memory -------------------------------------------------------------------------------------------

    private sealed record GpuRow(int Index, string Uuid, string? Name, double? TotalGiB, double? UsedGiB, double? FreeGiB,
        double? ReserveGiB, double? UtilizationPercent, string Details, bool SharesHostMemory);

    private List<GpuRow> GpuRows(Nodes.NodeRow row)
    {
        var caps = (row.Capabilities?.Gpus ?? []).ToDictionary(g => g.Uuid, StringComparer.Ordinal);
        var memory = (row.Memory?.Gpus ?? []).ToDictionary(g => g.Uuid, StringComparer.Ordinal);
        HostSample? latest = LatestSample(row.Id);
        var util = (latest?.Gpus ?? []).GroupBy(g => g.Uuid, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Last(), StringComparer.Ordinal);
        var reserves = row.Record?.GpuReserveGiB ?? new Dictionary<string, double>();
        var result = new List<GpuRow>();
        foreach (string uuid in caps.Keys.Concat(memory.Keys).Distinct(StringComparer.Ordinal))
        {
            caps.TryGetValue(uuid, out var cap);
            memory.TryGetValue(uuid, out var mem);
            util.TryGetValue(uuid, out var sample);
            bool shares = cap?.SharesHostMemory ?? false;
            double? utilization = sample?.UtilizationPercent
                ?? (caps.Count == 1 && latest?.Gpus is null ? latest?.Gpu?.UtilizationPercent : null);
            double? total = mem?.TotalGiB ?? sample?.MemoryTotalGiB ?? cap?.MemoryTotalGiB;
            double? used = mem?.UsedGiB ?? sample?.MemoryUsedGiB;
            double? free = mem?.FreeGiB ?? (total is { } t && used is { } u ? t - u : null);
            result.Add(new GpuRow(
                cap?.Index ?? mem?.Index ?? sample?.Index ?? -1,
                uuid,
                cap?.Name,
                total,
                used,
                free,
                shares ? null : reserves.TryGetValue(uuid, out double reserve) ? reserve : 0,
                utilization,
                cap is null ? "" : GpuDetails(cap).TrimStart(' ', '·'),
                shares));
        }

        // An Apple Silicon Mac reports no GPU in its capabilities (Metal needs no GPU choice, so placement must not offer
        // one) but samples its GPU's utilisation from IOKit (Phase 4, M8): one row from the telemetry, sharing host memory.
        if (result.Count == 0 && latest?.Gpu is { } apple && IsMac(row))
        {
            string? chip = row.Capabilities?.Cpu?.Model;
            result.Add(new GpuRow(0, "", string.IsNullOrWhiteSpace(chip) ? "Apple GPU" : $"{chip} GPU", null, null, null, null,
                apple.UtilizationPercent, "Metal · utilisation from IOKit; power and temperature are not reported", SharesHostMemory: true));
        }

        return [.. result.OrderBy(g => g.Index)];
    }

    private HostSample? LatestSample(string nodeId)
    {
        try
        {
            var samples = _history?.GetHost(nodeId, TimeSpan.FromMinutes(1));
            return samples is { Count: > 0 } ? samples[^1] : null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>Per-GPU headroom: the models segment from the collector's per-GPU model memory, else each running model's budget split over its GPUs.</summary>
    private List<GpuHeadroom> GpuHeadrooms(Nodes.NodeRow row, List<GpuRow> gpus)
    {
        var measured = (LatestSample(row.Id)?.Gpus ?? []).Where(g => g.ModelMemoryGiB is not null)
            .GroupBy(g => g.Uuid, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Last().ModelMemoryGiB!.Values.Sum(), StringComparer.Ordinal);
        var active = ActiveModels(row);
        return [.. gpus.Select(g => new GpuHeadroom(
            g.Index,
            g.Uuid,
            g.Name,
            g.TotalGiB,
            g.FreeGiB,
            measured.TryGetValue(g.Uuid, out double m) ? m : active.Sum(model => BudgetShare(model, g.Uuid, gpus.Count)),
            g.ReserveGiB ?? 0))];
    }

    private static double BudgetShare(ModelDefinition model, string uuid, int nodeGpuCount)
    {
        var uuids = model.Placement?.GpuUuids;
        if (uuids is not { Count: > 0 })
        {
            return nodeGpuCount > 0 ? model.MemoryBudgetGiB / nodeGpuCount : 0;
        }

        return uuids.Contains(uuid, StringComparer.Ordinal) ? model.MemoryBudgetGiB / uuids.Count : 0;
    }

    /// <summary>The GiB a new model can get on a GPU (changes.md 6.16): free minus the reserve, never below zero.</summary>
    public static double? ForNewModel(double? freeGiB, double? reserveGiB) =>
        freeGiB is { } free ? Math.Max(0, free - (reserveGiB ?? 0)) : null;

    /// <summary>The models placed on one GPU (its UUID or index named in the placement), for the GPU table (changes.md 6.16).</summary>
    private List<ModelDefinition> ModelsOnGpu(Nodes.NodeRow row, GpuRow gpu)
    {
        var here = ModelsHere(row);
        if (gpu.SharesHostMemory)
        {
            return here;
        }

        return [.. here.Where(m =>
            (m.Placement?.GpuUuids?.Contains(gpu.Uuid, StringComparer.Ordinal) ?? false)
            || (m.Placement?.GpuUuids is not { Count: > 0 } && (m.Placement?.GpuIndices?.Contains(gpu.Index) ?? false)))];
    }

    // ---- Models ----------------------------------------------------------------------------------------------------

    /// <summary>Models placed on this node, plus models without a placement that this node runs (the bootstrap DGX).</summary>
    private List<ModelDefinition> ModelsHere(Nodes.NodeRow row)
    {
        var running = row.Runtimes.Select(r => r.ModelId).ToHashSet(StringComparer.Ordinal);
        return [.. (_models ?? [])
            .Where(m => string.Equals(m.Placement?.NodeId, row.Id, StringComparison.Ordinal) || (m.Placement is null && running.Contains(m.Id)))
            .OrderBy(m => m.ServedName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(m => m.Id, StringComparer.Ordinal)];
    }

    private List<ModelDefinition> ActiveModels(Nodes.NodeRow row)
    {
        var active = row.Runtimes
            .Where(r => r.State is ModelState.Starting or ModelState.Ready or ModelState.Stopping)
            .Select(r => r.ModelId)
            .ToHashSet(StringComparer.Ordinal);
        return [.. (_models ?? []).Where(m => active.Contains(m.Id))];
    }

    /// <summary>Budgets of the models placed here whose instance is Starting, Ready or Stopping (as the Dashboard counts them).</summary>
    private double ModelsGiB(Nodes.NodeRow row) => ActiveModels(row).Sum(m => m.MemoryBudgetGiB);

    private static string ModelGpusText(Nodes.NodeRow row, ModelDefinition model)
    {
        if (model.Placement?.GpuUuids is { Count: > 0 } uuids)
        {
            var index = (row.Capabilities?.Gpus ?? []).ToDictionary(g => g.Uuid, g => g.Index, StringComparer.Ordinal);
            // A UUID the node no longer reports reads "GPU missing" (the lead's FleetNodes.GpuText rule).
            return string.Join(", ", uuids.Select(u => index.TryGetValue(u, out int i) ? "GPU " + i.ToString(CultureInfo.InvariantCulture) : "GPU missing").Distinct());
        }

        if (model.Placement?.GpuIndices is { Count: > 0 } indices)
        {
            return string.Join(", ", indices.Select(i => "GPU " + i.ToString(CultureInfo.InvariantCulture)));
        }

        return row.Capabilities?.Memory.Model == MemoryModel.Unified ? "Shared" : "All";
    }

    /// <summary>
    /// A process instance's GPU memory as its agent measured it at start (design-p3p4 §A.4.3, D129 (1): WDDM reports no
    /// per-process memory, so a Windows model is never shown "measured: 0"); null for a container instance or before the
    /// start was measured.
    /// </summary>
    public static double? MeasuredAtStart(Nodes.NodeRow row, ModelDefinition model, NodeModelRuntime? runtime)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(model);
        if (runtime?.MeasuredGpuGiB is not { } measured || !(measured > 0) || !UiFormat.HasValue(measured))
        {
            return null;
        }

        // The model's own delivery decides, exactly as the master's attribution does (MN-230).
        return ModelMemoryAttribution.IsProcessDelivery(model) ? measured : null;
    }

    // ---- Downloads -------------------------------------------------------------------------------------------------

    /// <summary>"3.2 GB of 8.0 GB", or "3.2 GB" when the size is unknown.</summary>
    public static string DownloadProgressText(NodeDownloadStatus download)
    {
        ArgumentNullException.ThrowIfNull(download);
        return download.TotalBytes > 0
            ? $"{UiFormat.Bytes(download.BytesDownloaded)} of {UiFormat.Bytes(download.TotalBytes)}"
            : UiFormat.Bytes(download.BytesDownloaded);
    }

    /// <summary>The model here whose checkpoint folder is <paramref name="folder"/> (case-insensitive on Windows, D125).</summary>
    private ModelDefinition? ModelForFolder(Nodes.NodeRow row, string folder)
    {
        var comparison = IsWindows(row) ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return ModelsHere(row).FirstOrDefault(m => string.Equals(m.ModelPath?.Trim('/', '\\'), folder, comparison));
    }

    private static (string Label, string Icon, Tone Tone) DownloadLook(NodeDownloadStatus download) => download.State switch
    {
        _ when download.NeedsToken => ("Paused", "pause", Tone.Busy),
        DownloadState.Completed => ("Completed", "state-ready", Tone.Ready),
        DownloadState.Failed => ("Failed", "state-failed", Tone.Failed),
        DownloadState.Cancelled => ("Cancelled", "close", Tone.Idle),
        DownloadState.Queued => ("Queued", "clock", Tone.Busy),
        _ => ("Downloading", "download", Tone.Busy),
    };

    // ---- Operations and history in words (changes.md 6.18) --------------------------------------------------------

    /// <summary>An operation's kind in words: "launch" → "Model start", "folderDelete" → "Folder delete"; unknown kinds as recorded.</summary>
    public static string OperationText(string kind) => kind switch
    {
        OperationKinds.Launch => "Model start",
        OperationKinds.Stop => "Model stop",
        OperationKinds.ImagePull => "Image download",
        OperationKinds.ImageDelete => "Image delete",
        OperationKinds.Download => "Download",
        OperationKinds.DownloadCancel => "Download cancel",
        OperationKinds.MoveTransferOpen or OperationKinds.MoveTransferLease or OperationKinds.MoveTransferFinish => "Model move",
        OperationKinds.MoveTransferCancel => "Model move cancel",
        OperationKinds.FolderDelete => "Folder delete",
        OperationKinds.OperationCancel => "Cancel",
        OperationKinds.ServiceStart => "Service start",
        OperationKinds.ServiceStop => "Service stop",
        OperationKinds.ServiceRestart => "Service restart",
        OperationKinds.ServiceAutostart => "Service start at boot",
        OperationKinds.WhitelistAdd => "Service managed",
        OperationKinds.WhitelistUpdate => "Service protection",
        OperationKinds.WhitelistRemove => "Service no longer managed",
        OperationKinds.ContainerStart => "Container start",
        OperationKinds.ContainerStop => "Container stop",
        OperationKinds.ContainerRestart => "Container restart",
        OperationKinds.ContainerAutostart => "Container start at boot",
        OperationKinds.AgentUpdate => "Agent update",
        _ => kind,
    };

    /// <summary>A stage in words: "started" → "Started", "keyPending" → "Key pending"; unknown stages as recorded.</summary>
    public static string StageText(string? stage) => stage switch
    {
        null or "" => "",
        OperationStages.Accepted => "Accepted",
        OperationStages.Admitted => "Admitted",
        OperationStages.Pulling => "Pulling the image",
        OperationStages.Pulled => "Image pulled",
        OperationStages.Stopping => "Stopping",
        OperationStages.Removed => "Removed",
        OperationStages.Created => "Created",
        OperationStages.Started => "Started",
        OperationStages.Ready => "Ready",
        OperationStages.Downloading => "Downloading",
        OperationStages.Deleting => "Deleting",
        OperationStages.Dispatched => "Sent to the node",
        OperationStages.KeyPending => "Key pending",
        OperationStages.CertInstalled => "Certificate installed",
        OperationStages.Committed => "Committed",
        OperationStages.Aborted => "Aborted",
        OperationStages.Completed => "Completed",
        _ => stage,
    };

    private static (string Label, string Icon, Tone Tone) OperationLook(OperationState state) => state switch
    {
        OperationState.Accepted => ("Accepted", "clock", Tone.Busy),
        OperationState.Running => ("Running", "refresh", Tone.Busy),
        OperationState.Succeeded => ("Succeeded", "state-ready", Tone.Ready),
        OperationState.Failed => ("Failed", "state-failed", Tone.Failed),
        OperationState.Cancelled => ("Cancelled", "close", Tone.Idle),
        _ => ("Unknown", "help", Tone.Idle),
    };

    private static (string Label, string Icon, Tone Tone) ResultLook(string result) => result switch
    {
        AuditResults.Succeeded => ("Succeeded", "state-ready", Tone.Ready),
        AuditResults.Refused => ("Refused", "close", Tone.Failed),
        AuditResults.Failed => ("Failed", "state-failed", Tone.Failed),
        AuditResults.Accepted => ("Accepted", "clock", Tone.Busy),
        _ => ("Unknown", "info", Tone.Idle),
    };

    /// <summary>"node.drain" → "Drain", "model.start" → "Model start"; unknown actions as recorded.</summary>
    public static string ActionText(string action) => action switch
    {
        AuditActions.NodeJoinToken => "Join token",
        AuditActions.NodeEnroll => "Enroll",
        AuditActions.NodeApprove => "Approve",
        AuditActions.NodeReject => "Reject",
        AuditActions.NodeDrain => "Drain",
        AuditActions.NodeUndrain => "Undrain",
        AuditActions.NodeUpdate => "Settings change",
        AuditActions.NodeRevoke => "Revoke",
        AuditActions.NodeRotateCert => "Certificate rotation",
        AuditActions.NodeAgentUpdate => "Agent update",
        AuditActions.AgentUpdateSettings => "Automatic agent updates",
        AuditActions.ModelCreate => "Model added",
        AuditActions.ModelUpdate => "Model settings change",
        AuditActions.ModelDelete => "Model delete",
        AuditActions.ModelMoveForceCommit => "Model move, forced",
        AuditActions.Restore => "Restore",
        AuditActions.ModelStart => "Model start",
        AuditActions.ModelStop => "Model stop",
        AuditActions.ModelRestart => "Model restart",
        AuditActions.ModelUnplace => "Model unplace",
        AuditActions.ModelMove => "Model move",
        AuditActions.FencingTakeover => "Takeover",
        AuditActions.FencingContinue => "Takeover continued",
        AuditActions.PkiCaRotation => "CA rotation",
        AuditActions.Download => "Download",
        AuditActions.FolderDelete => "Folder delete",
        AuditActions.HostService => "Host service",
        AuditActions.Job => "Benchmark or tuning job",
        _ => action,
    };

    /// <summary>The user's name, "System (pki)", "API 192.0.2.10", "Configuration"; "Admin (session 1a2b3c)" on a line from before there were users.</summary>
    public static string ActorText(string actor, UserAccounts? users = null)
    {
        ArgumentNullException.ThrowIfNull(actor);
        if (actor.StartsWith(AuditActors.UserPrefix, StringComparison.Ordinal))
        {
            return users?.NameOf(actor[AuditActors.UserPrefix.Length..]) ?? "A former user";
        }

        if (actor.StartsWith("admin:", StringComparison.Ordinal))
        {
            string hash = actor["admin:".Length..];
            return $"Admin (session {hash[..Math.Min(6, hash.Length)]})";
        }

        if (actor.StartsWith("system:", StringComparison.Ordinal))
        {
            return $"System ({actor["system:".Length..]})";
        }

        if (actor.StartsWith("api:", StringComparison.Ordinal))
        {
            return $"API {actor["api:".Length..]}";
        }

        return actor == AuditActors.Config ? "Configuration" : actor;
    }

    /// <summary>The detail and the error code under a line's target: "changed memoryReserveGiB · node_draining".</summary>
    private static string? DetailText(AuditRecord line) =>
        string.Join(" · ", new[] { line.Target is { Length: > 0 } t && line.ModelId is { Length: > 0 } ? t : null, line.Detail, line.ErrorCode, line.OperationId }
            .Where(v => !string.IsNullOrEmpty(v))) is { Length: > 0 } text ? text : null;

    /// <summary>The exact time of a history line, visible (changes.md 6.18): "9 Dec 21:40:05".</summary>
    private string ExactTime(DateTimeOffset at) =>
        UiFormat.ShortDate(at, _now) + at.ToLocalTime().ToString(":ss", CultureInfo.InvariantCulture);

    /// <summary>The history after the viewer's own filter (changes.md 6.19): result and start date. Nothing is deleted.</summary>
    private List<AuditRecord> FilteredHistory(IReadOnlyList<AuditRecord> lines)
    {
        DateTimeOffset? from = _from switch
        {
            "today" => new DateTimeOffset(_now.ToLocalTime().Date, _now.ToLocalTime().Offset),
            "week" => _now.AddDays(-7),
            _ => null,
        };
        return [.. lines.Where(l => (!_failedOnly || l.Result is AuditResults.Failed or AuditResults.Refused) && (from is null || l.Time >= from))];
    }

    private void ShowAllHistory()
    {
        _failedOnly = false;
        _from = "all";
        _auditPage = 1;
    }

    // ---- Certificates ----------------------------------------------------------------------------------------------

    private CaRotationRecord? CaRotation => _caRotation?.Rotation ?? _trust?.Document.Rotation;

    private bool CaPending(string nodeId) => MasterTrustStore.IsPending(CaRotation, nodeId);

    private static string CaStageText(CaRotationStage stage) => stage switch
    {
        CaRotationStage.Started => "Started: the master trusts both CAs",
        CaRotationStage.AgentsTrusting => "Adding the new CA to the agents",
        CaRotationStage.MasterReissued => "Master certificates re-issued under the new CA",
        CaRotationStage.AgentsRotating => "Rotating the agent certificates",
        CaRotationStage.Closing => "Closing: removing the old CA",
        CaRotationStage.Closed => "Closed",
        CaRotationStage.ClosedEarly => "Closed early",
        _ => stage.ToString(),
    };

    private static string CaProgressText(CaRotationRecord ca, CaRotationNodeProgress? progress, string nodeId)
    {
        if (progress is null)
        {
            return MasterTrustStore.IsPending(ca, nodeId) ? "Not reached yet" : "Not part of this rotation";
        }

        if (progress.OldTrustRemoved)
        {
            return "Done: certificate under the new CA, old CA removed";
        }

        if (progress.CertificateRotated)
        {
            return "Certificate rotated under the new CA";
        }

        if (ca.Stage == CaRotationStage.ClosedEarly)
        {
            return "Not rotated before the rotation was closed early: re-pair it";
        }

        return progress.TrustAdded ? "Trusts the new CA; certificate not rotated yet" : "Waiting to trust the new CA";
    }

    /// <summary>"10 Jan 2027 · 31 d", the certificate's expiry for the bar; "expired" once it has.</summary>
    private string CertChip(DateTimeOffset notAfter)
    {
        var left = notAfter - _now;
        string date = UiFormat.ShortDate(notAfter, _now);
        date = date[..date.LastIndexOf(' ')]; // the date without its time of day
        return left <= TimeSpan.Zero ? $"{date} · expired" : string.Create(CultureInfo.InvariantCulture, $"{date} · {(int)Math.Floor(left.TotalDays)} d");
    }

    /// <summary>"5B:1E:07:…:1A:C3": the head and tail of a key fingerprint, for the bar (the card has it whole).</summary>
    public static string ShortFingerprint(string? pin)
    {
        string full = PendingNodeFacts.Fingerprint(pin);
        string[] parts = full.Split(':');
        return parts.Length > 6 ? $"{string.Join(':', parts[..3])}:…:{string.Join(':', parts[^2..])}" : full;
    }

    // ---- Hardware --------------------------------------------------------------------------------------------------

    private static bool IsWindows(Nodes.NodeRow row) =>
        string.Equals(row.Capabilities?.Os.Family?.Trim(), "windows", StringComparison.OrdinalIgnoreCase);

    private static bool IsMac(Nodes.NodeRow row) =>
        string.Equals(row.Capabilities?.Os.Family, "macos", StringComparison.Ordinal);

    private static string RuntimeSlug(RuntimeCapability runtime) =>
        $"{runtime.Kind.ToString().ToLowerInvariant()}-{runtime.Delivery.ToString().ToLowerInvariant()}";

    /// <summary>"CUDA 13.4 · default", "CUDA 13.4", "default", or "".</summary>
    public static string VersionDetails(RuntimeVersion version)
    {
        ArgumentNullException.ThrowIfNull(version);
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(version.Cuda))
        {
            parts.Add($"CUDA {version.Cuda}");
        }

        if (version.Default)
        {
            parts.Add("default");
        }

        return string.Join(" · ", parts);
    }

    private static string GpuDetails(GpuCapability gpu)
    {
        var parts = new List<string>();
        if (gpu.ComputeCapability is { } cc)
        {
            parts.Add($"compute {cc}");
        }

        if (gpu.Driver is { } driver)
        {
            parts.Add($"driver {driver}");
        }

        if (gpu.SharesHostMemory)
        {
            parts.Add("shares host memory");
        }

        return parts.Count == 0 ? "" : $" · {string.Join(" · ", parts)}";
    }

    private static string CpuText(NodeCapabilities? capabilities) => capabilities?.Cpu switch
    {
        null => UiFormat.Missing,
        { Model: { } model } cpu => string.Create(CultureInfo.InvariantCulture, $"{model} · {cpu.LogicalCores} logical cores"),
        var cpu => string.Create(CultureInfo.InvariantCulture, $"{cpu.LogicalCores} logical cores"),
    };

    private static string RuntimesText(NodeCapabilities? capabilities)
    {
        if (capabilities is null)
        {
            return UiFormat.Missing;
        }

        if (capabilities.Runtimes.Count == 0)
        {
            return "None";
        }

        return string.Join(", ", capabilities.Runtimes.Select(r =>
            $"{RuntimeName(r.Kind)} ({(r.Delivery == LaunchDelivery.Container ? "container" : "process")}{(r.Available ? "" : ", unavailable")})"));
    }

    /// <summary>The runtimes a node can launch (vLLM, llama.cpp…), once each, in a stable order.</summary>
    public static IReadOnlyList<RuntimeKind> RuntimeKinds(NodeCapabilities? capabilities) =>
        [.. (capabilities?.Runtimes ?? []).Where(r => r.Available).Select(r => r.Kind).Distinct().Order()];

    private static string RuntimeName(RuntimeKind kind) => LlamaCppEditing.RuntimeName(kind);

    public async ValueTask DisposeAsync()
    {
        _subscription?.Dispose();
        if (_ownsLive && _live is not null)
        {
            await _live.DisposeAsync();
        }

        GC.SuppressFinalize(this);
    }
}
