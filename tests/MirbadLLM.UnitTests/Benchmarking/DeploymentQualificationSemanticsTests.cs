using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;

namespace MirbadLLM.UnitTests.Benchmarking;

public sealed class DeploymentQualificationSemanticsTests
{
    private static readonly DateTimeOffset CheckedAt = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    private static DeploymentProbeEvidence Evidence(DeploymentProbeTask task, DeploymentProbeState state, DateTimeOffset? checkedAt = null) =>
        new(task, state, state.ToString(), checkedAt, state is DeploymentProbeState.Supported or DeploymentProbeState.Failed ? "current" : null);

    [Fact]
    public void GenericVisionFallsBackToConfigurationUntilAFormatHasApplicableEvidence()
    {
        DeploymentProbeEvidence[] noAttempts =
        [
            Evidence(DeploymentProbeTask.Vision, DeploymentProbeState.Unverified),
            Evidence(DeploymentProbeTask.VisionJpeg, DeploymentProbeState.Unverified),
        ];
        Assert.True(DeploymentProbeEvidence.OffersVision(noAttempts, configured: true));
        Assert.False(DeploymentProbeEvidence.OffersVision(noAttempts, configured: false));

        DeploymentProbeEvidence[] stale =
        [
            Evidence(DeploymentProbeTask.Vision, DeploymentProbeState.Unverified, CheckedAt),
            Evidence(DeploymentProbeTask.VisionJpeg, DeploymentProbeState.Unavailable, CheckedAt) with { LastKnownState = DeploymentProbeState.Supported },
        ];
        Assert.True(DeploymentProbeEvidence.OffersVision(stale, configured: true));
    }

    [Fact]
    public void GenericVisionRequiresBothImageFormatsAfterEvidenceGatheringStarts()
    {
        Assert.False(DeploymentProbeEvidence.OffersVision(
            [Evidence(DeploymentProbeTask.Vision, DeploymentProbeState.Supported, CheckedAt)], configured: true));
        Assert.True(DeploymentProbeEvidence.OffersVision(
            [Evidence(DeploymentProbeTask.Vision, DeploymentProbeState.Supported, CheckedAt), Evidence(DeploymentProbeTask.VisionJpeg, DeploymentProbeState.Supported, CheckedAt)], configured: false));
        Assert.False(DeploymentProbeEvidence.OffersVision(
            [Evidence(DeploymentProbeTask.Vision, DeploymentProbeState.Supported, CheckedAt), Evidence(DeploymentProbeTask.VisionJpeg, DeploymentProbeState.Failed, CheckedAt)], configured: true));
    }

    [Fact]
    public void UploadedScenarioUsesEvidenceForItsExactImageFormat()
    {
        ScenarioInput png = new(Guid.NewGuid(), "invoice.PNG", "image", "");
        ScenarioInput jpeg = new(Guid.NewGuid(), "photo.jpeg", "image", "");
        DeploymentProbeEvidence[] evidence =
        [
            Evidence(DeploymentProbeTask.Vision, DeploymentProbeState.Supported, CheckedAt),
            Evidence(DeploymentProbeTask.VisionJpeg, DeploymentProbeState.Failed, CheckedAt),
        ];

        Assert.True(ScenarioInputs.SupportsVisionInputs([png], evidence, configured: false));
        Assert.False(ScenarioInputs.SupportsVisionInputs([jpeg], evidence, configured: true));
        Assert.Equal(DeploymentProbeTask.Vision, ScenarioInputs.VisionProbe(new(Guid.NewGuid(), "scan.pdf", "pdf-image", "1")));
    }

    [Fact]
    public void EmbeddingBenchmarkIsBlockedByEmbeddingEvidenceRatherThanChatProbe()
    {
        ModelDefinition embedding = new()
        {
            Id = "embedder", ServedName = "Embedder", ModelPath = "embedder", Runtime = RuntimeKind.LlamaCpp,
            LlamaCpp = new LlamaCppSettings { ModelFile = "e.gguf", ContextSize = 8192, Embedding = true },
        };
        DeploymentProbeEvidence[] evidence =
        [
            Evidence(DeploymentProbeTask.Chat, DeploymentProbeState.Failed, CheckedAt),
            Evidence(DeploymentProbeTask.Embedding, DeploymentProbeState.Supported, CheckedAt),
        ];

        Assert.Null(DeploymentProbeEvidence.BlockingReason(embedding, evidence));
        Assert.Contains("Embedding", DeploymentProbeEvidence.BlockingReason(embedding,
            [Evidence(DeploymentProbeTask.Chat, DeploymentProbeState.Failed, CheckedAt), Evidence(DeploymentProbeTask.Embedding, DeploymentProbeState.Failed, CheckedAt)])!, StringComparison.Ordinal);
    }
}
