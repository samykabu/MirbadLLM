using MirbadLLM.Web.Components.Pages;

namespace MirbadLLM.Web.Components.Ui;

/// <summary>The node actions behind the Nodes page's "⋯" menu and the node detail header (design §12.1).</summary>
public enum NodeAction
{
    /// <summary>Approve a node that enrolled (pins its pending key).</summary>
    Approve,

    /// <summary>Reject a node that is not approved (deletes its record and pending key).</summary>
    Reject,

    /// <summary>Set the draining flag.</summary>
    Drain,

    /// <summary>Clear the draining flag.</summary>
    Undrain,

    /// <summary>Rotate the agent certificate (design §10.2).</summary>
    RotateCertificate,

    /// <summary>Re-pair: mint a one-time re-pair (rekey) token and show the re-pair command (MN-114).</summary>
    Rekey,

    /// <summary>Revoke the node (typed id + signed-in session).</summary>
    Revoke,

    /// <summary>Withdraw the unused join tokens of a node that has not enrolled (Add node, changes.md 6.28).</summary>
    WithdrawToken,
}

/// <summary>An action the operator picked for a node; <see cref="NodeActionDialogs"/> confirms and runs it.</summary>
/// <param name="Action">What to do.</param>
/// <param name="Row">The node as the page showed it.</param>
public sealed record NodeActionRequest(NodeAction Action, Nodes.NodeRow Row)
{
    /// <summary>Withdraw the join token of <paramref name="nodeId"/> (Add node: the node has no row yet).</summary>
    public static NodeActionRequest WithdrawToken(string nodeId, string? displayName = null) =>
        new(NodeAction.WithdrawToken, new Nodes.NodeRow
        {
            Id = nodeId,
            Name = string.IsNullOrWhiteSpace(displayName) ? nodeId : displayName.Trim(),
            State = MirbadLLM.Core.NodeState.PendingApproval,
        });
}

/// <summary>A finished node action.</summary>
/// <param name="Action">What was done.</param>
/// <param name="NodeId">The node.</param>
/// <param name="Message">One sentence for the page's status line.</param>
/// <param name="Removed">True when the node is gone from the list (rejected or revoked).</param>
/// <param name="Tone">The tone of the message (changes.md 6.6): Ready when done, Busy when done with a caveat.</param>
public sealed record NodeActionResult(NodeAction Action, string NodeId, string? Message, bool Removed, Tone Tone = Tone.Ready)
{
    /// <summary>The message as an outcome in its tone (for <c>ResultLine</c>, <c>Callout</c> or <c>Toasts.Show</c>); null without a message.</summary>
    public Outcome? Outcome => Message is null ? null : new Outcome(Tone, Message);
}

/// <summary>Which actions a node offers, from its record and state (one rule for the row menu and the detail header).</summary>
public static class NodeActionRules
{
    /// <summary>True when the node enrolled and waits for approval.</summary>
    public static bool CanApprove(Nodes.NodeRow row) =>
        row.Record is { Approved: false, Revoked: false, PendingCertSpkiSha256: not null };

    /// <summary>True for a node that is not approved (pending, or only a join token was made for it).</summary>
    public static bool CanReject(Nodes.NodeRow row) => row.Record is { Approved: false, Revoked: false };

    /// <summary>Drain and undrain need an approved node.</summary>
    public static bool CanDrain(Nodes.NodeRow row) => row.Record is { Approved: true, Revoked: false };

    /// <summary>A rotation needs an approved node the master can reach.</summary>
    public static bool CanRotate(Nodes.NodeRow row) =>
        row.Record is { Approved: true, Revoked: false, CertSpkiSha256: not null } && row.IsServing;

    /// <summary>
    /// Option C offers Rotate certificate on every approved node and says why it cannot run (changes.md 6.9, missed 13):
    /// null when it can, else the reason in a few words. <paramref name="serviceRuns"/>: the rotation service runs on this master.
    /// </summary>
    public static string? RotateRefusal(Nodes.NodeRow row, bool serviceRuns)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (!serviceRuns)
        {
            return "certificate rotation does not run on this master";
        }

        if (row.Record is not { CertSpkiSha256: not null })
        {
            return "the node has no agent certificate yet";
        }

        return row.IsServing ? null : "the node must be reachable";
    }

    /// <summary>Approve needs the key the node enrolled with: "Not enrolled" for a pending node that sent none (missed 11), else null.</summary>
    public static string? ApproveRefusal(Nodes.NodeRow row) =>
        row.Record is { Approved: false, Revoked: false, PendingCertSpkiSha256: null } ? "Not enrolled" : null;

    /// <summary>The ids of the models placed on the node, in order (what a revoke unplaces).</summary>
    public static IReadOnlyList<string> PlacedIds(string nodeId, IReadOnlyList<MirbadLLM.Core.ModelDefinition>? models) =>
        [.. (models ?? []).Where(m => string.Equals(m.Placement?.NodeId, nodeId, StringComparison.Ordinal)).Select(m => m.Id).Order(StringComparer.Ordinal)];

    /// <summary>What a revoke also does, said beside the Revoke button (changes.md 6.11): "also unplaces its 2 models", or null.</summary>
    public static string? RevokeCondition(Nodes.NodeRow row, IReadOnlyList<MirbadLLM.Core.ModelDefinition>? models)
    {
        ArgumentNullException.ThrowIfNull(row);
        int placed = PlacedIds(row.Id, models).Count;
        return placed switch
        {
            0 => null,
            1 => "also unplaces its 1 model",
            _ => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"also unplaces its {placed} models"),
        };
    }

    /// <summary>Re-pair: the registry's own eligibility rule (an enrolled, non-revoked node, approved or still pending).</summary>
    public static bool CanRekey(Nodes.NodeRow row) =>
        row.Record is { } record && MirbadLLM.Orchestration.Nodes.JsonNodeRegistry.RekeyRefusal(record) is null;

    /// <summary>Revoke: any approved node (a pending one is rejected instead).</summary>
    public static bool CanRevoke(Nodes.NodeRow row) => row.Record is { Approved: true, Revoked: false };
}
