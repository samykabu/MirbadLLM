namespace MirbadLLM.Core;

/// <summary>
/// A live check against a Ready deployment. <see cref="Vision"/> sends a PNG and <see cref="VisionJpeg"/> a JPEG, so each
/// image format has its own evidence. <see cref="Coding"/> asks for the results of a fixed function on three inputs and
/// compares them with known answers; nothing the model returns is executed. New values go at the end: stored evidence is
/// keyed by the name.
/// </summary>
public enum DeploymentProbeTask { Chat, Vision, ToolCalling, Embedding, Reranking, VisionJpeg, Coding }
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

    /// <summary>
    /// Generic image input for clients. Once a format probe is recorded, both PNG and JPEG must be supported; with no
    /// applicable probe evidence the configured capability remains the fallback.
    /// </summary>
    public static bool OffersVision(IReadOnlyList<DeploymentProbeEvidence> evidence, bool configured)
    {
        bool png = HasApplicableVisionEvidence(evidence, DeploymentProbeTask.Vision);
        bool jpeg = HasApplicableVisionEvidence(evidence, DeploymentProbeTask.VisionJpeg);
        if (!png && !jpeg) return configured;
        return png && jpeg && VisionState(evidence, DeploymentProbeTask.Vision) == DeploymentProbeState.Supported &&
            VisionState(evidence, DeploymentProbeTask.VisionJpeg) == DeploymentProbeState.Supported;
    }

    /// <summary>Whether an input using one known image format is supported, independent of the other format's probe.</summary>
    public static bool OffersVisionFormat(IReadOnlyList<DeploymentProbeEvidence> evidence, DeploymentProbeTask task, bool configured)
    {
        if (task is not (DeploymentProbeTask.Vision or DeploymentProbeTask.VisionJpeg)) throw new ArgumentOutOfRangeException(nameof(task));
        return VisionState(evidence, task) switch
        {
            DeploymentProbeState.Supported => true,
            DeploymentProbeState.Failed => false,
            _ => configured,
        };
    }

    private static bool HasApplicableVisionEvidence(IReadOnlyList<DeploymentProbeEvidence> evidence, DeploymentProbeTask task) =>
        VisionState(evidence, task) is DeploymentProbeState.Supported or DeploymentProbeState.Failed;

    private static DeploymentProbeState? VisionState(IReadOnlyList<DeploymentProbeEvidence> evidence, DeploymentProbeTask task) =>
        evidence.FirstOrDefault(e => e.Task == task && e.CheckedAt is not null && e.State is DeploymentProbeState.Supported or DeploymentProbeState.Failed)?.State;

    /// <summary>The vision probe that failed, the PNG one first; null when neither format failed.</summary>
    public static DeploymentProbeEvidence? FailedVision(IReadOnlyList<DeploymentProbeEvidence> evidence) =>
        evidence.Where(e => e.Task is DeploymentProbeTask.Vision or DeploymentProbeTask.VisionJpeg && e.State == DeploymentProbeState.Failed)
            .OrderBy(e => e.Task).FirstOrDefault();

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
