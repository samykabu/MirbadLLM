using System.Reflection;
using Microsoft.Extensions.Options;
using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Agents;
using MirbadLLM.UnitTests.Web.Fakes;

namespace MirbadLLM.UnitTests.Multinode;

#pragma warning disable CA1707, CA2000 // underscore test names; the stores are disposed at the end of each test.

/// <summary>
/// Owner's answer 1 on phase 6: an agent update that fails without the agent restarting ends its record as Failed, with its
/// cause: the agent reports failure (it sends no event for it), the agent goes quiet past the deadline, the controller
/// restarts mid-update. A success closes as before.
/// </summary>
public sealed class AgentUpdateSettleTests : IDisposable
{
    private const string NodeId = "demo-bad";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ss-update-settle-" + Guid.NewGuid().ToString("N"));
    private readonly Clock _clock = new(new DateTimeOffset(2026, 12, 22, 10, 0, 0, TimeSpan.Zero));
    private readonly FakeNodeRegistry _nodes = new();
    private readonly OperationAgent _agent;
    private readonly IAgentClient _client;

    public AgentUpdateSettleTests()
    {
        _nodes.Records[NodeId] = new NodeRecord { Id = NodeId, Uid = "uid-bad", Address = "https://127.0.0.1:9452", Approved = true };
        _client = DispatchProxy.Create<IAgentClient, OperationAgent>();
        _agent = (OperationAgent)(object)_client;
    }

    [Fact]
    public async Task TheAgentReportsFailure_WithoutRestarting_TheUpdateEndsFailed_WithTheAgentsSentence()
    {
        using var store = Store();
        var runner = Runner(store);
        await store.AddAsync(Reference(), Ct);
        _agent.Answer = Status(OperationState.Failed, "The update helper reported exit code 1: nothing was installed.");

        await runner.SettleAgentUpdatesAsync(_ => _clock.GetUtcNow(), Ct);

        var closed = (await store.GetAsync("op-update", Ct))!;
        Assert.Equal(AgentOperationReferenceStatus.Closed, closed.Status);
        Assert.Equal(AgentOperationOutcome.Failed, closed.Outcome);
        Assert.Equal("The update helper reported exit code 1: nothing was installed.", closed.Error);
    }

    [Fact]
    public async Task TheAgentGoesQuiet_TheUpdateEndsFailed_OnlyPastTheDeadline_WithTheCauseAndTheNextStep()
    {
        using var store = Store();
        var runner = Runner(store);
        await store.AddAsync(Reference(), Ct);
        _agent.Unreachable = true;
        DateTimeOffset lastContact = _clock.GetUtcNow();

        _clock.Advance(AgentOperationRunner.AgentUpdateQuietDeadline - TimeSpan.FromSeconds(1));
        await runner.SettleAgentUpdatesAsync(_ => lastContact, Ct);
        Assert.Equal(AgentOperationReferenceStatus.Open, (await store.GetAsync("op-update", Ct))!.Status);

        // A contact after the update was sent counts from then: the deadline is the silence, not the update's age.
        lastContact = _clock.GetUtcNow();
        _clock.Advance(TimeSpan.FromMinutes(5));
        await runner.SettleAgentUpdatesAsync(_ => lastContact, Ct);
        Assert.Equal(AgentOperationReferenceStatus.Open, (await store.GetAsync("op-update", Ct))!.Status);

        _clock.Advance(TimeSpan.FromMinutes(6));
        await runner.SettleAgentUpdatesAsync(_ => lastContact, Ct);
        var closed = (await store.GetAsync("op-update", Ct))!;
        Assert.Equal(AgentOperationOutcome.Failed, closed.Outcome);
        Assert.Equal(
            "The agent of demo-bad has not answered for more than 10 minutes since the update was sent, so the master ended it. " +
            "The agent at 127.0.0.1:9452 refused the connection. Check that the agent runs on the node, then try again.",
            closed.Error);
    }

    [Fact]
    public async Task TheControllerRestartsMidUpdate_TheOpenUpdateIsSettledByTheNextMaster()
    {
        using (var before = Store())
        {
            await before.AddAsync(Reference(), Ct); // sent, then the master stopped
            await before.AddAsync(Reference("op-quiet", "demo-dark"), Ct);
        }

        _nodes.Records["demo-dark"] = new NodeRecord { Id = "demo-dark", Uid = "uid-bad", Address = "https://127.0.0.1:9453", Approved = true };
        _clock.Advance(TimeSpan.FromMinutes(30)); // the master was down for half an hour; demo-dark was last seen before that
        using var store = Store(); // the restarted master reads operations.json again
        var runner = Runner(store);
        _agent.Answer = Status(OperationState.Failed, "The update helper reported exit code 1: nothing was installed.");
        _agent.UnreachableNodes.Add("demo-dark");

        await runner.SettleAgentUpdatesAsync(id => id == "demo-dark" ? Reference().CreatedAt : _clock.GetUtcNow(), Ct);

        var reported = (await store.GetAsync("op-update", Ct))!;
        Assert.Equal(AgentOperationOutcome.Failed, reported.Outcome);
        Assert.Equal("The update helper reported exit code 1: nothing was installed.", reported.Error);

        // Its last contact on disk is stale (the master was down): the silence counts from this master's start, not from then.
        Assert.Equal(AgentOperationReferenceStatus.Open, (await store.GetAsync("op-quiet", Ct))!.Status);
        _clock.Advance(AgentOperationRunner.AgentUpdateQuietDeadline - TimeSpan.FromSeconds(1));
        await runner.SettleAgentUpdatesAsync(id => id == "demo-dark" ? Reference().CreatedAt : _clock.GetUtcNow(), Ct);
        Assert.Equal(AgentOperationReferenceStatus.Open, (await store.GetAsync("op-quiet", Ct))!.Status);

        _clock.Advance(TimeSpan.FromSeconds(2));
        await runner.SettleAgentUpdatesAsync(id => id == "demo-dark" ? Reference().CreatedAt : _clock.GetUtcNow(), Ct);
        var quiet = (await store.GetAsync("op-quiet", Ct))!;
        Assert.Equal(AgentOperationOutcome.Failed, quiet.Outcome);
        Assert.StartsWith("The agent of demo-dark has not answered for more than 10 minutes", quiet.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AQuietEnd_IsReplacedByTheAgentsLaterTerminalStatus_ButAFailureTheAgentReportedStays()
    {
        using var store = Store();
        var runner = Runner(store);
        await store.AddAsync(Reference(), Ct);
        _agent.Unreachable = true;
        DateTimeOffset lastContact = _clock.GetUtcNow();
        _clock.Advance(AgentOperationRunner.AgentUpdateQuietDeadline + TimeSpan.FromSeconds(1));
        await runner.SettleAgentUpdatesAsync(_ => lastContact, Ct);
        Assert.Equal(AgentOperationOutcome.Failed, (await store.GetAsync("op-update", Ct))!.Outcome); // the page shows Failed after 10 min

        // The installer waited longer; the node comes back and its agent says the update succeeded.
        _agent.Unreachable = false;
        _agent.Answer = Status(OperationState.Succeeded, null);
        _clock.Advance(TimeSpan.FromMinutes(2));
        lastContact = _clock.GetUtcNow();
        await runner.SettleAgentUpdatesAsync(_ => lastContact, Ct);
        var replaced = (await store.GetAsync("op-update", Ct))!;
        Assert.Equal(AgentOperationOutcome.Succeeded, replaced.Outcome);
        Assert.Null(replaced.Error);

        // A failure the agent reported is final: a later status (event or settle) does not replace it.
        await store.AddAsync(Reference("op-reported"), Ct);
        _agent.Answer = Status(OperationState.Failed, "The update helper reported exit code 1: nothing was installed.") with { Id = "op-reported" };
        await runner.SettleAgentUpdatesAsync(_ => lastContact, Ct);
        Assert.Equal(AgentOperationOutcome.Failed, (await store.GetAsync("op-reported", Ct))!.Outcome);
        _agent.Answer = Status(OperationState.Succeeded, null) with { Id = "op-reported" };
        _clock.Advance(TimeSpan.FromMinutes(1));
        lastContact = _clock.GetUtcNow();
        await runner.SettleAgentUpdatesAsync(_ => lastContact, Ct);
        Assert.False(await runner.CloseFromStatusAsync(_agent.Answer, Ct));
        Assert.Equal(AgentOperationOutcome.Failed, (await store.GetAsync("op-reported", Ct))!.Outcome);
    }

    [Fact]
    public async Task AQuietEnd_IsAskedAboutOncePerNewContact_AndNotAgainOnceTheAgentDoesNotKnowIt()
    {
        using var store = Store();
        var runner = Runner(store);
        await store.AddAsync(Reference(), Ct);
        _agent.Unreachable = true;
        DateTimeOffset lastContact = _clock.GetUtcNow();
        _clock.Advance(AgentOperationRunner.AgentUpdateQuietDeadline + TimeSpan.FromSeconds(1));
        await runner.SettleAgentUpdatesAsync(_ => lastContact, Ct);
        Assert.Equal(ErrorCodes.NodeUnreachable, (await store.GetAsync("op-update", Ct))!.ErrorCode);
        int calls = _agent.Calls;

        // A new contact: asked once (the node still does not answer); the next pass with no newer contact does not ask.
        _clock.Advance(TimeSpan.FromMinutes(1));
        lastContact = _clock.GetUtcNow();
        await runner.SettleAgentUpdatesAsync(_ => lastContact, Ct);
        Assert.Equal(calls + 1, _agent.Calls);
        await runner.SettleAgentUpdatesAsync(_ => lastContact, Ct);
        Assert.Equal(calls + 1, _agent.Calls);

        // The agent answers that it does not know the operation: the record stays Failed and is not asked about again.
        _agent.Unreachable = false;
        _agent.Answer = null;
        _clock.Advance(TimeSpan.FromMinutes(1));
        lastContact = _clock.GetUtcNow();
        await runner.SettleAgentUpdatesAsync(_ => lastContact, Ct);
        Assert.Equal(calls + 2, _agent.Calls);
        _clock.Advance(TimeSpan.FromMinutes(1));
        lastContact = _clock.GetUtcNow();
        await runner.SettleAgentUpdatesAsync(_ => lastContact, Ct);
        Assert.Equal(calls + 2, _agent.Calls);
        Assert.Equal(AgentOperationOutcome.Failed, (await store.GetAsync("op-update", Ct))!.Outcome);
    }

    [Fact]
    public async Task AnOperationsFileFromBeforeTheFixRound_ReadsUnchanged_AndItsFailedUpdateIsNotAskedAgain()
    {
        // Written before ErrorCode and TokenName existed: a Failed update (the master's sentence, no code) and a download.
        Directory.CreateDirectory(_root);
        string old = $$"""
            {"schemaVersion":1,"references":[
             {"operationId":"op-update","nodeId":"{{NodeId}}","nodeUid":"uid-bad","action":"{{OperationKinds.AgentUpdate}}","target":"aaaaaaaaaaaa",
              "payloadDigest":"digest","issuedAt":"2026-12-22T10:00:00+00:00","expiresAt":"2026-12-23T10:00:00+00:00",
              "createdAt":"2026-12-22T10:00:00+00:00","status":"closed","outcome":"failed",
              "error":"The agent of demo-bad has not answered for more than 10 minutes since the update was sent, so the master ended it.",
              "closedAt":"2026-12-22T10:11:00+00:00"},
             {"operationId":"op-download","nodeId":"{{NodeId}}","nodeUid":"uid-bad","action":"{{OperationKinds.Download}}","target":"folder",
              "payloadDigest":"digest","issuedAt":"2026-12-22T10:00:00+00:00","expiresAt":"2026-12-23T10:00:00+00:00",
              "createdAt":"2026-12-22T10:00:00+00:00","status":"open"}]}
            """;
        await File.WriteAllTextAsync(Path.Combine(_root, AgentOperationReferenceDocument.FileName), old, Ct);
        using var store = Store();

        var update = (await store.GetAsync("op-update", Ct))!;
        var download = (await store.GetAsync("op-download", Ct))!;
        Assert.Equal(AgentOperationOutcome.Failed, update.Outcome);
        Assert.StartsWith("The agent of demo-bad has not answered", update.Error, StringComparison.Ordinal);
        Assert.Null(update.ErrorCode);
        Assert.False(update.EndedByMasterTimeout());
        Assert.Null(download.TokenName);
        Assert.Equal(AgentOperationReferenceStatus.Open, download.Status);

        _agent.Answer = Status(OperationState.Succeeded, null);
        _clock.Advance(TimeSpan.FromMinutes(20));
        await Runner(store).SettleAgentUpdatesAsync(_ => _clock.GetUtcNow(), Ct);
        Assert.Equal(0, _agent.Calls);
        Assert.Equal(AgentOperationOutcome.Failed, (await store.GetAsync("op-update", Ct))!.Outcome);
    }

    [Fact]
    public async Task AQuietEnd_IsAlsoReplacedByTheAgentsEvent()
    {
        using var store = Store();
        var runner = Runner(store);
        await store.AddAsync(Reference(), Ct);
        _agent.Unreachable = true;
        _clock.Advance(AgentOperationRunner.AgentUpdateQuietDeadline + TimeSpan.FromSeconds(1));
        await runner.SettleAgentUpdatesAsync(_ => null, Ct);
        Assert.Equal(AgentOperationOutcome.Failed, (await store.GetAsync("op-update", Ct))!.Outcome);

        Assert.True(await runner.CloseFromStatusAsync(Status(OperationState.Succeeded, null), Ct));
        Assert.Equal(AgentOperationOutcome.Succeeded, (await store.GetAsync("op-update", Ct))!.Outcome);
    }

    [Fact]
    public async Task OneBadRecord_DoesNotStopThePass()
    {
        using var store = Store();
        var runner = Runner(store);
        await store.AddAsync(Reference("op-broken"), Ct); // older: settled first
        await store.AddAsync(Reference(), Ct);
        _agent.Broken.Add("op-broken");
        _agent.Answer = Status(OperationState.Failed, "The update helper reported exit code 1: nothing was installed.");

        await runner.SettleAgentUpdatesAsync(_ => _clock.GetUtcNow(), Ct);

        Assert.Equal(AgentOperationReferenceStatus.Open, (await store.GetAsync("op-broken", Ct))!.Status);
        Assert.Equal(AgentOperationOutcome.Failed, (await store.GetAsync("op-update", Ct))!.Outcome);
    }

    [Fact]
    public async Task TheAuditLine_KeepsTheErrorCode_BesideTheAgentsSentence()
    {
        using var inner = Store();
        using var log = new MirbadLLM.Orchestration.Audit.JsonlAuditLog(Path.Combine(_root, "audit"), _clock);
        var store = new MirbadLLM.Orchestration.Audit.AuditingOperationReferenceStore(inner, log, _clock);
        var runner = Runner(store);
        await store.AddAsync(Reference(), Ct);
        await store.AddAsync(Reference("op-quiet", "demo-dark"), Ct);
        _nodes.Records["demo-dark"] = new NodeRecord { Id = "demo-dark", Uid = "uid-bad", Address = "https://127.0.0.1:9453", Approved = true };
        _agent.UnreachableNodes.Add("demo-dark");
        _agent.Answer = Status(OperationState.Failed, "The update helper reported exit code 1: nothing was installed.");
        _clock.Advance(AgentOperationRunner.AgentUpdateQuietDeadline + TimeSpan.FromSeconds(1));

        await runner.SettleAgentUpdatesAsync(_ => null, Ct);

        var lines = await log.ReadAsync(new AuditQuery(), Ct);
        AuditRecord reported = Assert.Single(lines, l => l.OperationId == "op-update");
        Assert.Equal(ErrorCodes.InternalError, reported.ErrorCode);
        Assert.Equal("The update helper reported exit code 1: nothing was installed.", reported.Detail);
        AuditRecord quiet = Assert.Single(lines, l => l.OperationId == "op-quiet");
        Assert.Equal(ErrorCodes.NodeUnreachable, quiet.ErrorCode);
        Assert.StartsWith("The agent of demo-dark has not answered", quiet.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASuccess_AndAnUpdateTheAgentStillRuns_BehaveAsBefore()
    {
        using var store = Store();
        var runner = Runner(store);
        await store.AddAsync(Reference(), Ct);

        // Reachable and still running: left to the agent, even long after the deadline.
        _agent.Answer = Status(OperationState.Running, null);
        _clock.Advance(TimeSpan.FromHours(1));
        await runner.SettleAgentUpdatesAsync(_ => null, Ct);
        Assert.Equal(AgentOperationReferenceStatus.Open, (await store.GetAsync("op-update", Ct))!.Status);

        // The new agent reports the update done: Succeeded, no error, as the event and the reconnect close it today.
        _agent.Answer = Status(OperationState.Succeeded, null);
        await runner.SettleAgentUpdatesAsync(_ => null, Ct);
        var closed = (await store.GetAsync("op-update", Ct))!;
        Assert.Equal(AgentOperationOutcome.Succeeded, closed.Outcome);
        Assert.Null(closed.Error);

        // Other operations are not touched by the settle, and keep their error code when an event closes them.
        await store.AddAsync(Reference("op-stop") with { Action = OperationKinds.Stop }, Ct);
        _agent.Answer = Status(OperationState.Failed, "The runtime did not stop.") with { Id = "op-stop", Kind = OperationKinds.Stop };
        await runner.SettleAgentUpdatesAsync(_ => null, Ct);
        Assert.Equal(AgentOperationReferenceStatus.Open, (await store.GetAsync("op-stop", Ct))!.Status);
        Assert.True(await runner.CloseFromStatusAsync(_agent.Answer, Ct));
        Assert.Equal(ErrorCodes.InternalError, (await store.GetAsync("op-stop", Ct))!.Error);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private JsonAgentOperationReferenceStore Store() =>
        new(Options.Create(new MirbadLLMOptions { DataPath = _root }), _clock);

    private AgentOperationRunner Runner(IAgentOperationReferenceStore store) =>
        new(new LocalFoldersAgentClients(_client), store, _nodes, _clock);

    private static AgentOperationReference Reference(string id = "op-update", string node = NodeId) => new()
    {
        OperationId = id, NodeId = node, NodeUid = "uid-bad", Action = OperationKinds.AgentUpdate, Target = "aaaaaaaaaaaa",
        PayloadDigest = "digest", IssuedAt = new DateTimeOffset(2026, 12, 22, 10, 0, 0, TimeSpan.Zero),
        ExpiresAt = new DateTimeOffset(2026, 12, 23, 10, 0, 0, TimeSpan.Zero), CreatedAt = new DateTimeOffset(2026, 12, 22, 10, 0, 0, TimeSpan.Zero),
    };

    private OperationStatus Status(OperationState state, string? message) => new()
    {
        Id = "op-update", Kind = OperationKinds.AgentUpdate, Target = "aaaaaaaaaaaa", PayloadDigest = "digest", State = state,
        StartedAt = _clock.GetUtcNow(), Error = message is null ? null : new AgentError { Code = ErrorCodes.InternalError, Message = message },
    };

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }

    /// <summary>An agent that answers <c>GET /operations/{id}</c> only: with <see cref="Answer"/>, or unreachable.</summary>
    public class OperationAgent : DispatchProxy
    {
        internal OperationStatus? Answer { get; set; }

        internal bool Unreachable { get; set; }

        internal HashSet<string> UnreachableNodes { get; } = [];

        internal HashSet<string> Broken { get; } = [];

        internal int Calls { get; private set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name != nameof(IAgentClient.GetOperationAsync)) throw new NotSupportedException(targetMethod?.Name);
            Calls++;
            string id = (string)args![0]!;
            if (Broken.Contains(id))
            {
                return Task.FromException<OperationStatus?>(new InvalidOperationException("A record the master cannot read."));
            }

            if (Unreachable || (id == "op-quiet" && UnreachableNodes.Count > 0))
            {
                string port = id == "op-quiet" ? "9453" : "9452";
                return Task.FromException<OperationStatus?>(new AgentUnreachableException($"Connection refused (127.0.0.1:{port})"));
            }

            return Task.FromResult(Answer is { } answer && answer.Id == id ? answer : null);
        }
    }
}
