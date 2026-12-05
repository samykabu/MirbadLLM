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

    public static string? BlockingReason(ModelDefinition model, IReadOnlyList<DeploymentProbeEvidence> evidence)
    {
        var task = ModelCapabilities.Task(model).Task switch
        {
            ModelTask.Embedding => DeploymentProbeTask.Embedding,
            ModelTask.Reranking => DeploymentProbeTask.Reranking,
            _ => DeploymentProbeTask.Chat,
        };
        return evidence.FirstOrDefault(e => e.Task == task) is { State: DeploymentProbeState.Failed } failure
            ? $"The latest {task} probe failed for this configuration. {failure.Reason} Check the deployment and retry from Overview."
            : null;
    }
}

public interface IDeploymentQualification
{
    Task<IReadOnlyList<DeploymentProbeEvidence>> ReadAsync(string modelId, CancellationToken ct = default);
    Task<IReadOnlyList<DeploymentProbeEvidence>> ReadForConfigurationAsync(ModelDefinition model, CancellationToken ct = default) => ReadAsync(model.Id, ct);
}
