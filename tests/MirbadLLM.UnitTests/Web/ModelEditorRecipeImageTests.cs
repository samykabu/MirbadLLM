using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.UnitTests.Web.Fakes;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Pages;

#pragma warning disable CA1707 // underscore test names

namespace MirbadLLM.UnitTests.Web;

/// <summary>
/// The recipe's image requirement compares the image of the recipe's own runtime (owner's answer on phase 5, missed 3):
/// before, every recipe that was not vLLM was checked against the node's llama.cpp image. One test per runtime.
/// </summary>
public sealed class ModelEditorRecipeImageTests
{
    private static readonly string Digest = "sha256:" + new string('a', 64);
    private static readonly string Other = "sha256:" + new string('b', 64);

    private static DeploymentRecipe Recipe(RuntimeKind runtime) =>
        new(1, "Gemma", "org/model", new string('b', 40), runtime, Digest, null, 8192, 8, null, "auto", true, null, null, null, null);

    /// <summary>A node that runs <paramref name="runtime"/> by <paramref name="delivery"/>, whose vLLM and llama.cpp default images have the given digests.</summary>
    private static PlacementNode Node(RuntimeKind runtime, LaunchDelivery delivery, string? vllmDigest = null, string? llamaDigest = null) =>
        new(ListOnlyNodeRegistry.Node("box") with
        {
            Approved = true,
            DefaultVllmImage = vllmDigest is null ? null : "vllm/vllm-openai:v1",
            DefaultVllmImageDigest = vllmDigest,
            DefaultLlamaCppImage = llamaDigest is null ? null : "ghcr.io/ggml-org/llama.cpp:server",
            DefaultLlamaCppImageDigest = llamaDigest,
            LastCapabilities = new NodeCapabilities
            {
                Protocol = Protocol.Range,
                AgentVersion = "1.3.0",
                Os = new NodeOsInfo("linux", "Ubuntu 24.04", "6.8"),
                Arch = "arm64",
                Memory = new NodeMemoryInfo(MemoryModel.Unified, 128),
                Gpus = [],
                Runtimes = [new RuntimeCapability { Kind = runtime, Delivery = delivery, Available = true }],
            },
        }, null);

    [Fact]
    public void Vllm_IsCheckedAgainstTheNodesVllmImage_NotItsLlamaCppImage()
    {
        // Owner's answer 3 on phase 6: the controller can't see the node's approved images, so the line says who checks them.
        Assert.Equal((true, "The default image of box has the recipe's digest. The node checks that the image is approved when the model starts."),
            ModelEditor.RecipeImage(Node(RuntimeKind.Vllm, LaunchDelivery.Container, vllmDigest: Digest, llamaDigest: Other), Recipe(RuntimeKind.Vllm)));
        Assert.False(ModelEditor.RecipeImage(Node(RuntimeKind.Vllm, LaunchDelivery.Container, vllmDigest: Other, llamaDigest: Digest), Recipe(RuntimeKind.Vllm)).Met);
        Assert.Equal((false, "box has no default image for vLLM."),
            ModelEditor.RecipeImage(Node(RuntimeKind.Vllm, LaunchDelivery.Container, llamaDigest: Digest), Recipe(RuntimeKind.Vllm)));
    }

    [Fact]
    public void LlamaCpp_InAContainer_IsCheckedAgainstTheNodesLlamaCppImage_NotItsVllmImage()
    {
        Assert.True(ModelEditor.RecipeImage(Node(RuntimeKind.LlamaCpp, LaunchDelivery.Container, vllmDigest: Other, llamaDigest: Digest), Recipe(RuntimeKind.LlamaCpp)).Met);
        var (met, detail) = ModelEditor.RecipeImage(Node(RuntimeKind.LlamaCpp, LaunchDelivery.Container, vllmDigest: Digest, llamaDigest: Other), Recipe(RuntimeKind.LlamaCpp));
        Assert.False(met);
        Assert.Equal("The default image of box does not have the recipe's digest sha256:aaaaaaaaaaaa….", detail);
    }

    [Fact]
    public void LlamaCpp_AsANativeProcess_HasNoImage_SoTheDigestCannotBeChecked()
    {
        // Before, a native llama.cpp node passed when its (unused) default llama.cpp image had the digest.
        var (met, detail) = ModelEditor.RecipeImage(Node(RuntimeKind.LlamaCpp, LaunchDelivery.Process, llamaDigest: Digest), Recipe(RuntimeKind.LlamaCpp));
        Assert.False(met);
        Assert.Equal("box runs llama.cpp as a native process: there is no image to check the recipe's digest sha256:aaaaaaaaaaaa… against.", detail);
    }

    [Fact]
    public void Mlx_IsAlwaysANativeProcess_SoTheDigestCannotBeChecked()
    {
        // Before, an MLX recipe passed when the node's llama.cpp image had the digest.
        var (met, detail) = ModelEditor.RecipeImage(Node(RuntimeKind.Mlx, LaunchDelivery.Process, llamaDigest: Digest), Recipe(RuntimeKind.Mlx));
        Assert.False(met);
        Assert.StartsWith("box runs MLX as a native process", detail, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(RuntimeKind.Sglang, "SGLang")]
    [InlineData(RuntimeKind.Nim, "NIM")]
    [InlineData(RuntimeKind.TensorFold, "TensorFold")]
    public void ContainerRuntimes_WithoutANodeDefaultImage_AreNotMet_EvenWhenTheLlamaCppImageHasTheDigest(RuntimeKind runtime, string name)
    {
        var (met, detail) = ModelEditor.RecipeImage(Node(runtime, LaunchDelivery.Container, vllmDigest: Digest, llamaDigest: Digest), Recipe(runtime));
        Assert.False(met);
        Assert.Equal($"box has no default image for {name}: each {name} model names its own.", detail);
    }

    [Fact]
    public void Basalt_InAContainer_HasNoNodeDefaultImage_AndAsANativeProcess_HasNoImage()
    {
        Assert.Equal((false, "box has no default image for Basalt: each Basalt model names its own."),
            ModelEditor.RecipeImage(Node(RuntimeKind.Basalt, LaunchDelivery.Container, llamaDigest: Digest), Recipe(RuntimeKind.Basalt)));
        var (met, detail) = ModelEditor.RecipeImage(Node(RuntimeKind.Basalt, LaunchDelivery.Process, llamaDigest: Digest), Recipe(RuntimeKind.Basalt));
        Assert.False(met);
        Assert.StartsWith("box runs Basalt as a native process", detail, StringComparison.Ordinal);
    }
}
