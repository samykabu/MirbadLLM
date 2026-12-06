using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Multinode;
using MirbadLLM.UnitTests.Multinode.Fakes;

namespace MirbadLLM.UnitTests.Multinode;

public sealed class RecipeTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly MoveCaller Caller = new("api:test", "test");

    [Fact]
    public async Task RecipeInstallAndMoveUseTargetInventoryAndKeepOtherModelsRunning()
    {
        var recipe = InstallRecipe.Find("qwen4-35b-fp8-tensorfold-v1");
        var command = TensorFoldArgs.Build(recipe.Model with { InstallRecipeId = recipe.Id }, 8000);
        Assert.Equal("serve", command[0]);
        Assert.Equal("/models/Qwen4-35B-A3B-FP8", command[1]);
        Assert.DoesNotContain(TensorFoldArgs.Binary, command);
        Assert.Equal("dflash2", recipe.Model.Speculative!.Method);
        Assert.Equal(2, recipe.Model.Sources.Count);
        Assert.All(recipe.Model.Sources, source => Assert.Matches("^[a-f0-9]{40}$", source.Revision!));

        static FakeAgentOptions WithTensorFold(FakeAgentOptions o) => o with
        {
            Features = [.. o.Features, AgentFeatures.DownloadsHfNative, AgentFeatures.MiaQwen4Build],
            ExtraRuntimes = [new RuntimeCapability { Kind = RuntimeKind.TensorFold, Delivery = LaunchDelivery.Container, Available = true }],
        };
        await using var cluster = await MoveCluster.StartAsync(WithTensorFold, WithTensorFold, [], MoveCluster.Model("live", "live-weights"));
        cluster.Dgx.AddFolder("live-weights");
        await using var master = await cluster.StartMasterAsync();
        await master.StartModelAsync("live");
        var preview = await master.Moves.PreviewRecipeAsync(recipe, recipe.Model, MoveCluster.Target, Ct);
        Assert.Contains(preview.Requirements, item => item.Item == "Engine image" && item.State == "Build on target");
        Assert.True(preview.CanPrepare, string.Join(", ", preview.Requirements));
        Assert.Equal(2, preview.Requirements.Count(item => item.State == "Download required"));
        var caps = await master.Client(MoveCluster.Target).GetCapabilitiesAsync(Ct);
        var partial = new ModelFolderEntry { Folder = recipe.Model.ModelPath, Partial = true, SizeBytes = 4096 };
        var tight = MoveService.CompareRecipe(recipe, recipe.Model, MoveCluster.Target,
            caps with { Arch = "amd64", ModelRoots = [new ModelRootInfo("models", 0, 1024, 1)] }, [partial], [], 1);
        Assert.Contains(tight.Requirements, x => x.Item == partial.Folder && x.State == "Incomplete");
        Assert.Contains(tight.Requirements, x => x.Item == "Platform" && x.Blocks);
        Assert.Contains(tight.Requirements, x => x.Item == "Model storage" && x.Blocks);
        Assert.Contains(tight.Requirements, x => x.Item == "Serving memory" && x.State == "Busy" && !x.Blocks);
        Assert.False((await master.Moves.PreviewRecipeAsync(recipe, recipe.Model with { Sources = [] }, MoveCluster.Target, Ct)).CanPrepare);
        var oldNode = MoveService.CompareRecipe(recipe, recipe.Model, MoveCluster.Target,
            caps with { Features = [] }, [], [], 100);
        Assert.Contains(oldNode.Requirements, item => item.Item == "Engine image" && item.Blocks);
        await master.Moves.InstallRecipeAsync(recipe.Id, MoveCluster.Target, Caller, Ct);
        await master.WaitForMoveEndAsync(recipe.Model.Id);
        var saved = Assert.IsType<ModelDefinition>(await master.Models.GetAsync(recipe.Model.Id, Ct));
        Assert.Equal(recipe.Id, saved.InstallRecipeId);
        Assert.Equal(MoveCluster.Target, saved.Placement?.NodeId);
        var folders = await master.Client(MoveCluster.Target).ListModelFoldersAsync(Ct);
        Assert.All(saved.Sources, source => Assert.Contains(folders, f => f.Folder == source.Folder && !f.Partial));
        Assert.Null(await master.Client(MoveCluster.Target).GetRuntimeAsync(saved.Id, Ct));

        await master.Moves.StartMoveAsync(saved.Id, new ModelMoveRequest { TargetNodeId = MoveCluster.Source }, Caller, Ct);
        await master.WaitForMoveEndAsync(saved.Id);
        var moved = Assert.IsType<ModelDefinition>(await master.Models.GetAsync(saved.Id, Ct));
        Assert.Equal((recipe.Id, MoveCluster.Source), (moved.InstallRecipeId, moved.Placement?.NodeId));
        var movedFolders = await master.Client(MoveCluster.Source).ListModelFoldersAsync(Ct);
        Assert.All(moved.Sources, source => Assert.Contains(movedFolders, f => f.Folder == source.Folder && !f.Partial));
        Assert.Null(await master.Client(MoveCluster.Source).GetRuntimeAsync(moved.Id, Ct));
        Assert.Equal(ModelState.Ready, (await master.Client(MoveCluster.Source).GetRuntimeAsync("live", Ct))?.State);
    }
}
