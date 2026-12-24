using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;

namespace MirbadLLM.Orchestration.Agents;

/// <summary>What observing an open operation reference found.</summary>
/// <param name="Reference">The reference after observation (closed when the outcome became known).</param>
/// <param name="Status">The agent's status, when it answered with one.</param>
/// <param name="Failure">Why the agent could not be asked (node unreachable, no client); the reference stays open.</param>
public sealed record AgentOperationObservation(AgentOperationReference Reference, OperationStatus? Status, Exception? Failure);

/// <summary>
/// Master-side operation lifecycle (design §4.3 envelope, §4.4 "Master side", §4.6): creates envelopes, writes the
/// operation reference <b>before</b> sending, closes it on a terminal status or an HTTP refusal, and resumes observing open
/// references after a master restart (<c>GET /operations/{id}</c>, never a replacement).
/// <para>Callers (MN-028, MN-032, MN-033, MN-036 …):</para>
/// <code>
/// var envelope = runner.CreateEnvelope();
/// var request = new StopRequest { OperationId = envelope.OperationId, IssuedAt = envelope.IssuedAt, ExpiresAt = envelope.ExpiresAt };
/// OperationStatus status = await runner.SubmitAsync(nodeId, AgentRoutes.RuntimeStop, modelId, request,
///     (client, r, ct) =&gt; client.StopAsync(modelId, r, ct), owner: null, ct);
/// </code>
/// <para>A transport failure (<see cref="AgentUnreachableException"/>) leaves the reference open: the agent may have
/// accepted the operation. The client already retried it with the same body; later observation (events, or
/// <see cref="ObserveAsync"/>) settles it. Terminal operation events can close it through <see cref="CloseFromStatusAsync"/>.</para>
/// </summary>
public sealed class AgentOperationRunner
{
    /// <summary>
    /// An unknown id with a valid envelope is closed as <see cref="AgentOperationOutcome.NotAccepted"/> only when the
    /// reference is older than this (a submission may still be in flight).
    /// </summary>
    public static readonly TimeSpan NotAcceptedGrace = TimeSpan.FromMinutes(2);

    private readonly IAgentClientFactory _clients;
    private readonly IAgentOperationReferenceStore _store;
    private readonly INodeRegistry _nodes;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;
    private readonly HuggingFaceOptions? _hub;

    // A node's silence counts from no earlier than this: a last contact read back from disk after a restart is stale.
    private readonly DateTimeOffset _startedAt;

    // Per update the master ended on its timeout: the node contact its agent was last asked at (MaxValue: the agent does not know it).
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, DateTimeOffset> _replayTried = new(StringComparer.Ordinal);

    public AgentOperationRunner(
        IAgentClientFactory clients,
        IAgentOperationReferenceStore store,
        INodeRegistry nodes,
        TimeProvider timeProvider,
        ILogger<AgentOperationRunner>? logger = null,
        HuggingFaceOptions? hub = null)
    {
        ArgumentNullException.ThrowIfNull(clients);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(nodes);
        ArgumentNullException.ThrowIfNull(timeProvider);
        _clients = clients;
        _store = store;
        _nodes = nodes;
        _time = timeProvider;
        _startedAt = timeProvider.GetUtcNow();
        _hub = hub;
        _logger = (ILogger?)logger ?? NullLogger.Instance;
    }

    /// <summary>
    /// Called with every agent error answered to a submitted mutation (before it is rethrown). The node monitor sets it
    /// to <c>NodeStatusCache.ReportAgentError</c>, so a <c>stale_master</c>/<c>competing_master</c>/<c>protocol_mismatch</c>
    /// answer to any caller (MN-028, MN-032, …) reaches the node state (W3 review MN-094). Must not throw.
    /// </summary>
    public Action<string, AgentException>? AgentErrorObserver { get; set; }

    /// <summary>
    /// Called after a reference closes, by whichever path closed it (a read, an operation event, a resync). Its failures
    /// are logged and never fail the close.
    /// </summary>
    public Func<AgentOperationReference, Task>? ClosedObserver { get; set; }

    internal async Task<(DownloadStartRequest Request, string? Notice)> WithHubEndpointAsync(
        string nodeId, DownloadStartRequest request, CancellationToken ct)
    {
        if (_hub?.Endpoint is null || !string.IsNullOrEmpty(request.Token))
        {
            return (request, null);
        }

        var origin = _hub.Resolve();
        var capabilities = await _clients.GetClient(nodeId).GetCapabilitiesAsync(ct).ConfigureAwait(false);
        if (!capabilities.Features.Contains(AgentFeatures.DownloadsHfEndpoint, StringComparer.Ordinal))
        {
            const string notice = "This agent version uses the official Hugging Face Hub and cannot select the fleet endpoint.";
            return (request, notice);
        }

        return (request with { FleetHubEndpoint = origin.Endpoint.AbsoluteUri, FleetHubTrust = origin.Trust }, null);
    }

    /// <summary>The stored reference with this id, or null (read-only; nothing is sent).</summary>
    public Task<AgentOperationReference?> GetReferenceAsync(string operationId, CancellationToken ct = default) =>
        _store.GetAsync(operationId, ct);

    /// <summary>Open references, oldest first (read-only; nothing is sent).</summary>
    public Task<IReadOnlyList<AgentOperationReference>> ListOpenReferencesAsync(CancellationToken ct = default) =>
        _store.ListOpenAsync(ct);

    /// <summary>A new envelope (id, <c>issuedAt</c> now, <c>expiresAt</c> = +24 h).</summary>
    public AgentEnvelope CreateEnvelope() => AgentEnvelope.Create(_time);

    /// <summary>Submits a mutation that answers an <see cref="OperationStatus"/> (see the class remarks).</summary>
    public Task<OperationStatus> SubmitAsync<TRequest>(
        string nodeId,
        AgentRoute route,
        string target,
        TRequest request,
        Func<IAgentClient, TRequest, CancellationToken, Task<OperationStatus>> send,
        string? owner = null,
        CancellationToken ct = default)
        where TRequest : AgentMutation =>
        SubmitAsync(nodeId, route, target, request, send, status => status.State, status => status.Error?.Code, owner, ct: ct);

    /// <summary>
    /// Submits a mutation with any response type (e.g. <c>POST /downloads</c> answers a download status):
    /// <paramref name="stateOf"/> extracts the operation state when the response carries one.
    /// </summary>
    public async Task<TResult> SubmitAsync<TRequest, TResult>(
        string nodeId,
        AgentRoute route,
        string target,
        TRequest request,
        Func<IAgentClient, TRequest, CancellationToken, Task<TResult>> send,
        Func<TResult, OperationState?> stateOf,
        Func<TResult, string?>? errorOf = null,
        string? owner = null,
        string? tokenName = null,
        CancellationToken ct = default)
        where TRequest : AgentMutation
    {
        RoleGate.Demand(UserRole.Operator);
        ArgumentException.ThrowIfNullOrEmpty(nodeId);
        ArgumentNullException.ThrowIfNull(route);
        ArgumentException.ThrowIfNullOrEmpty(target);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(send);
        ArgumentNullException.ThrowIfNull(stateOf);
        if (!route.IsMutation)
        {
            throw new ArgumentException($"Route {route.Name} is not a mutation.", nameof(route));
        }

        if (request.ExpiresAt <= request.IssuedAt || string.IsNullOrEmpty(request.OperationId))
        {
            throw new ArgumentException("The request carries no valid envelope (operation id, issuedAt < expiresAt).", nameof(request));
        }

        NodeRecord node = await _nodes.GetAsync(nodeId, ct).ConfigureAwait(false)
            ?? throw new KeyNotFoundException($"Node '{nodeId}' is not in the registry.");
        IAgentClient client = _clients.GetClient(nodeId);

        var reference = new AgentOperationReference
        {
            OperationId = request.OperationId,
            NodeId = nodeId,
            NodeUid = node.Uid,
            Action = route.OperationKind!,
            Target = target,
            PayloadDigest = AgentPayloadDigest.Compute(request, route.RequestType),
            IssuedAt = request.IssuedAt,
            ExpiresAt = request.ExpiresAt,
            Owner = owner,
            TokenName = tokenName,
            CreatedAt = _time.GetUtcNow(),
        };
        await _store.AddAsync(reference, ct).ConfigureAwait(false);

        TResult result;
        try
        {
            result = await send(client, request, ct).ConfigureAwait(false);
        }
        catch (AgentException ex) when (Observe(nodeId, request.OperationId, ex))
        {
            throw; // Not reached: Observe returns false.
        }
        catch (AgentException ex) when (ex.StatusCode is >= 400 and < 500 || ex.Code == ErrorCodes.StateUnavailable)
        {
            // A refusal (4xx), or 503 state_unavailable ("nothing ran"): the operation will not run; never retried
            // automatically (§4.4).
            await CloseAsync(reference, AgentOperationOutcome.Refused, ex.Code).ConfigureAwait(false);
            throw;
        }

        // Any other agent error (a 5xx after the durable accept, 504 outcome_unknown, an unreadable 2xx body) may belong to
        // an operation that was accepted and runs or ran: the reference stays open and ObserveAsync settles it from the
        // agent's stored status (W2 review MN-092). Still never retried automatically.


        if (stateOf(result) is { } state && state.IsTerminal())
        {
            await CloseAsync(reference, ToOutcome(state), errorOf?.Invoke(result)).ConfigureAwait(false);
        }

        return result;
    }

    /// <summary>Exception-filter helper: hands the error to <see cref="AgentErrorObserver"/> and never catches.</summary>
    private bool Observe(string nodeId, string operationId, AgentException error)
    {
        try
        {
            AgentErrorObserver?.Invoke(nodeId, error);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            AgentClientLog.ObserveFailed(_logger, operationId, nodeId, "the agent-error observer failed: " + ex.Message);
        }

        return false;
    }

    /// <summary>Closes the reference of a terminal status (e.g. from an <see cref="OperationEvent"/>). False when there is none or it is not terminal.</summary>
    public async Task<bool> CloseFromStatusAsync(OperationStatus status, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(status);
        if (!status.State.IsTerminal())
        {
            return false;
        }

        AgentOperationReference? reference = await _store.GetAsync(status.Id, ct).ConfigureAwait(false);
        if (reference is null || (reference.Status != AgentOperationReferenceStatus.Open && !reference.EndedByMasterTimeout()))
        {
            return false;
        }

        await CloseAsync(reference, ToOutcome(status.State), status).ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Asks the agent about one reference and closes it when the outcome is known: a terminal status; an unknown id with
    /// an expired envelope (<see cref="AgentOperationOutcome.Expired"/>); an unknown id with a valid envelope older than
    /// <see cref="NotAcceptedGrace"/> (<see cref="AgentOperationOutcome.NotAccepted"/>); a node whose uid changed or that is
    /// gone (<see cref="AgentOperationOutcome.Lost"/>). An unreachable node leaves it open.
    /// </summary>
    public async Task<AgentOperationObservation> ObserveAsync(AgentOperationReference reference, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(reference);
        if (reference.Status == AgentOperationReferenceStatus.Closed)
        {
            return new AgentOperationObservation(reference, null, null);
        }

        NodeRecord? node = await _nodes.GetAsync(reference.NodeId, ct).ConfigureAwait(false);
        if (node is null || node.Revoked || !string.Equals(node.Uid, reference.NodeUid, StringComparison.Ordinal))
        {
            string reason = node is null ? "node deleted" : node.Revoked ? "node revoked" : "node re-enrolled (uid changed)";
            return new AgentOperationObservation(await CloseAsync(reference, AgentOperationOutcome.Lost, reason).ConfigureAwait(false), null, null);
        }

        OperationStatus? status;
        try
        {
            status = await _clients.GetClient(reference.NodeId).GetOperationAsync(reference.OperationId, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is AgentUnreachableException or AgentException or KeyNotFoundException)
        {
            AgentClientLog.ObserveFailed(_logger, reference.OperationId, reference.NodeId, ex.Message);
            return new AgentOperationObservation(reference, null, ex);
        }

        DateTimeOffset now = _time.GetUtcNow();
        if (status is null)
        {
            if (now > reference.ExpiresAt)
            {
                return new AgentOperationObservation(
                    await CloseAsync(reference, AgentOperationOutcome.Expired, ErrorCodes.OperationExpired).ConfigureAwait(false), null, null);
            }

            if (now - reference.CreatedAt > NotAcceptedGrace)
            {
                return new AgentOperationObservation(
                    await CloseAsync(reference, AgentOperationOutcome.NotAccepted, "unknown to the agent").ConfigureAwait(false), null, null);
            }

            return new AgentOperationObservation(reference, null, null);
        }

        if (status.State.IsTerminal())
        {
            return new AgentOperationObservation(
                await CloseAsync(reference, ToOutcome(status.State), status).ConfigureAwait(false), status, null);
        }

        return new AgentOperationObservation(reference, status, null);
    }

    /// <summary>
    /// Master boot (design §4.6): observes every open reference once, closing those whose outcome is known. Returns one
    /// observation per open reference; still-open ones are followed by the node monitor's operation events.
    /// </summary>
    public async Task<IReadOnlyList<AgentOperationObservation>> ResumeOpenAsync(CancellationToken ct = default)
    {
        IReadOnlyList<AgentOperationReference> open = await _store.ListOpenAsync(ct).ConfigureAwait(false);
        List<AgentOperationObservation> results = [];
        foreach (AgentOperationReference reference in open)
        {
            results.Add(await ObserveAsync(reference, ct).ConfigureAwait(false));
        }

        return results;
    }

    /// <summary>
    /// How long a node may stay silent during an agent update before the master ends the update as Failed. The installer's
    /// two health waits (the new agent, then the rolled-back one: 180 s each by default) fit well inside it.
    /// </summary>
    public static readonly TimeSpan AgentUpdateQuietDeadline = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Settles the open agent updates (owner's answer 1 on phase 6). An agent that fails an update without restarting sends
    /// no event for it, so each open update is asked for (<see cref="ObserveAsync"/>) and closed when the agent says how it
    /// ended, with the agent's sentence. One whose node has not answered for <see cref="AgentUpdateQuietDeadline"/> since the
    /// update was sent (or since its last contact or this master's start, if later) ends as Failed with the cause; when the
    /// node is heard from again, the agent's own terminal status replaces that end. An update the agent still runs is left to
    /// the agent, which ends it itself (docs/multinode/agent-updates.md U7). A success closes as before. A record that fails
    /// is logged and the pass goes on.
    /// </summary>
    /// <param name="lastContact">When the master last heard from a node; null when unknown.</param>
    public async Task SettleAgentUpdatesAsync(Func<string, DateTimeOffset?> lastContact, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(lastContact);
        foreach (AgentOperationReference reference in await _store.ListAsync(ct).ConfigureAwait(false))
        {
            if (reference.Action != OperationKinds.AgentUpdate)
            {
                continue;
            }

            try
            {
                DateTimeOffset? seen = lastContact(reference.NodeId);
                if (reference.Status == AgentOperationReferenceStatus.Open)
                {
                    await SettleOpenAgentUpdateAsync(reference, seen, ct).ConfigureAwait(false);
                }
                else if (reference.EndedByMasterTimeout() && seen is { } contact && contact > reference.ClosedAt
                    && !(_replayTried.TryGetValue(reference.OperationId, out DateTimeOffset tried) && tried >= contact))
                {
                    await ReplayMasterTimeoutAsync(reference, contact, ct).ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                AgentClientLog.SettleFailed(_logger, ex, reference.OperationId, reference.NodeId);
            }
        }
    }

    /// <summary>
    /// Asks the agent once per new contact how an update the master ended on its timeout really ended; an agent that does not
    /// know the operation is not asked again. An unreachable node is only a debug line: it is asked again at its next contact.
    /// </summary>
    private async Task ReplayMasterTimeoutAsync(AgentOperationReference reference, DateTimeOffset contact, CancellationToken ct)
    {
        _replayTried[reference.OperationId] = contact;
        OperationStatus? status;
        try
        {
            status = await _clients.GetClient(reference.NodeId).GetOperationAsync(reference.OperationId, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            AgentClientLog.ReplayUnanswered(_logger, reference.OperationId, reference.NodeId, ex.Message);
            return;
        }

        if (status is null)
        {
            // shortcut: "do not ask again" is kept in memory, so a restarted master asks once more; persist it if that ever matters.
            _replayTried[reference.OperationId] = DateTimeOffset.MaxValue;
            return;
        }

        await CloseFromStatusAsync(status, ct).ConfigureAwait(false);
    }

    private async Task SettleOpenAgentUpdateAsync(AgentOperationReference reference, DateTimeOffset? seen, CancellationToken ct)
    {
        AgentOperationObservation observed = await ObserveAsync(reference, ct).ConfigureAwait(false);
        if (observed.Reference.Status != AgentOperationReferenceStatus.Open || observed.Failure is not { } failure)
        {
            return;
        }

        DateTimeOffset since = new[] { reference.CreatedAt, seen ?? reference.CreatedAt, _startedAt }.Max();
        if (_time.GetUtcNow() - since < AgentUpdateQuietDeadline)
        {
            return;
        }

        string minutes = AgentUpdateQuietDeadline.TotalMinutes.ToString("0", System.Globalization.CultureInfo.InvariantCulture);
        await CloseAsync(reference, AgentOperationOutcome.Failed,
            $"The agent of {reference.NodeId} has not answered for more than {minutes} minutes since the update was sent, so the master ended it. {FailureText.Of(failure)}",
            ErrorCodes.NodeUnreachable).ConfigureAwait(false);
    }

    /// <summary>Closes from an agent status: an agent update keeps the agent's sentence (the node page prints it) and its code; other kinds keep the code.</summary>
    private Task<AgentOperationReference> CloseAsync(AgentOperationReference reference, AgentOperationOutcome outcome, OperationStatus status) =>
        reference.Action == OperationKinds.AgentUpdate
            ? CloseAsync(reference, outcome, status.Error?.Message ?? status.Error?.Code, status.Error?.Code)
            : CloseAsync(reference, outcome, status.Error?.Code);

    /// <summary>The reference outcome of a terminal agent state.</summary>
    public static AgentOperationOutcome ToOutcome(OperationState state) => state switch
    {
        OperationState.Succeeded => AgentOperationOutcome.Succeeded,
        OperationState.Failed => AgentOperationOutcome.Failed,
        OperationState.Cancelled => AgentOperationOutcome.Cancelled,
        OperationState.Unknown => AgentOperationOutcome.Unknown,
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, "Not a terminal state."),
    };

    private async Task<AgentOperationReference> CloseAsync(AgentOperationReference reference, AgentOperationOutcome outcome, string? error, string? errorCode = null)
    {
        // Closing is bookkeeping after the agent acted: not cancelled with the caller's token.
        AgentOperationReference closed = await _store.CloseAsync(reference.OperationId, outcome, error, errorCode, CancellationToken.None).ConfigureAwait(false) ?? reference;
        AgentClientLog.ReferenceClosed(_logger, reference.OperationId, reference.NodeId, outcome);
        if (ClosedObserver is { } observer && closed.Status == AgentOperationReferenceStatus.Closed)
        {
            try
            {
                await observer(closed).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                AgentClientLog.ObserveFailed(_logger, reference.OperationId, reference.NodeId, ex.Message);
            }
        }
        return closed;
    }
}
