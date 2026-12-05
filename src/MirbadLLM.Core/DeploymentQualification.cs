namespace MirbadLLM.Core;

public enum DeploymentProbeTask { Chat, Vision, ToolCalling, Embedding, Reranking }
public enum DeploymentProbeState { Unverified, Supported, Failed, Unavailable }

public sealed record DeploymentProbeEvidence(
    DeploymentProbeTask Task, DeploymentProbeState State, string Reason,
    DateTimeOffset? CheckedAt = null, string? ConfigurationDigest = null, RuntimeKind? Runtime = null,
    string? RuntimeBuild = null, DeploymentProbeState? LastKnownState = null)
{
    public static bool Offers(IReadOnlyList<DeploymentProbeEvidence> evidence, DeploymentProbeTask task, bool configured) =>
        evidence.FirstOrDefault(e => e.Task == task)?.State switch
        {
            DeploymentProbeState.Supported => true,
            DeploymentProbeState.Failed => false,
            _ => configured,
        };
}

public interface IDeploymentQualification
{
    Task<IReadOnlyList<DeploymentProbeEvidence>> ReadAsync(string modelId, CancellationToken ct = default);
}
