using MirbadLLM.Core;
using MirbadLLM.Orchestration.Multinode;

#pragma warning disable CA1707 // underscore test names

namespace MirbadLLM.UnitTests.Multinode;

/// <summary>Access › Tokens "Used by" (changes.md 7.37, AC-04): which models a start would read a saved token for.</summary>
public sealed class SavedTokenUsesTests
{
    private static ModelDefinition Model(string id, RuntimeKind runtime, ContainerRuntimeSettings? container) => new()
    {
        Id = id,
        ServedName = id,
        ModelPath = "repo/model",
        Runtime = runtime,
        MemoryBudgetGiB = 16,
        Container = container,
    };

    [Fact]
    public void UsesOf_ListsSecretVariablesAndRegistryLogins_ByNameIgnoringCase()
    {
        ModelDefinition[] models =
        [
            Model("fake-nim", RuntimeKind.Nim, new ContainerRuntimeSettings
            {
                Image = "nvcr.io/nim/a:1",
                SecretEnv = new Dictionary<string, string> { ["NGC_API_KEY"] = "NGC" },
                RegistryLogin = new ContainerRegistryLogin("nvcr.io", "$oauthtoken", "ngc"),
            }),
            Model("fake-gated", RuntimeKind.Sglang, new ContainerRuntimeSettings
            {
                Image = "lmsysorg/sglang:latest",
                SecretEnv = new Dictionary<string, string> { ["HF_TOKEN"] = "huggingface" },
            }),
        ];

        var ngc = ContainerCredentials.UsesOf(models, "ngc");
        Assert.Equal(
            [new SavedTokenUse("fake-nim", "secret variable NGC_API_KEY"), new SavedTokenUse("fake-nim", "registry login for nvcr.io")],
            ngc);
        Assert.Equal([new SavedTokenUse("fake-gated", "secret variable HF_TOKEN")], ContainerCredentials.UsesOf(models, "HuggingFace"));
        Assert.Empty(ContainerCredentials.UsesOf(models, "old-hf"));
    }

    [Fact]
    public void UsesOf_LeavesOutAModelWhoseStartDoesNotReadTokens()
    {
        // A start reads saved tokens only for SGLang, NIM, TensorFold and Basalt (ResolveAsync); settings left on a
        // model of another runtime are not read, so they do not make the token "used".
        var settings = new ContainerRuntimeSettings { Image = "img:1", SecretEnv = new Dictionary<string, string> { ["HF_TOKEN"] = "hf" } };

        Assert.Empty(ContainerCredentials.UsesOf([Model("vllm-model", RuntimeKind.Vllm, settings)], "hf"));
        Assert.Single(ContainerCredentials.UsesOf([Model("tf-model", RuntimeKind.TensorFold, settings)], "hf"));
    }
}
