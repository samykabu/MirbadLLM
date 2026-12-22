using MirbadLLM.Core;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary><see cref="FleetNodes.GpuText"/>: a placement's GPUs by index, and a GPU the node no longer reports in a word.</summary>
public sealed class FleetNodesGpuTextTests
{
    private static readonly Nodes.NodeRow Node = new()
    {
        Id = "n1",
        Name = "n1",
        State = NodeState.Online,
        Capabilities = new NodeCapabilities
        {
            Protocol = new ProtocolRange(1, 1),
            AgentVersion = "1.1.0",
            Os = new NodeOsInfo("linux", "Ubuntu"),
            Arch = "amd64",
            Memory = new NodeMemoryInfo(MemoryModel.Discrete, 64),
            Gpus = [new GpuCapability { Index = 0, Uuid = "GPU-a", Name = "RTX", MemoryTotalGiB = 16 }],
        },
    };

    private static ModelDefinition Placed(params string[] uuids) => new()
    {
        Id = "m", ServedName = "m", ModelPath = "m", MemoryBudgetGiB = 10, Placement = new ModelPlacement("n1", uuids),
    };

    [Fact]
    public void AReportedGpu_ReadsItsIndex_AndAReplacedOne_ReadsMissing()
    {
        Assert.Equal("GPU 0", FleetNodes.GpuText(Placed("GPU-a"), Node));
        Assert.Equal("GPU missing", FleetNodes.GpuText(Placed("GPU-00000000-0000-0000-0000-00000000dead"), Node));
        Assert.Equal("GPUs 0, missing", FleetNodes.GpuText(Placed("GPU-a", "GPU-gone"), Node));
        Assert.Null(FleetNodes.GpuText(Placed(), Node));
    }
}
