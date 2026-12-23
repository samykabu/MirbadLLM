using System.Text.Json;
using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Agents;
using MirbadLLM.Orchestration.Audit;
using MirbadLLM.Orchestration.Multinode;
using MirbadLLM.UnitTests.Multinode.Fakes;

namespace MirbadLLM.UnitTests.Multinode;

public sealed class RecipeTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly MoveCaller Caller = new("api:test", "test");
    private const string Operator = "mcp:test-key";

    [Fact]
    public async Task RecipeInstallAndMoveUseTargetInventoryAndKeepOtherModelsRunning()
    {
        var recipe = InstallRecipe.Find("qwen4-35b-fp8-tensorfold-v1");
        Assert.EndsWith("/" + MirbadLLM.Agent.Storage.MiaQwen4Engine.Revision, recipe.Source, StringComparison.Ordinal);
        var command = TensorFoldArgs.Build(recipe.Model with { InstallRecipeId = recipe.Id }, 8000);
        Assert.Equal("serve", command[0]);
        Assert.Equal("/models/Qwen4-35B-A3B-FP8", command[1]);
        Assert.DoesNotContain(TensorFoldArgs.Binary, command);
        Assert.Equal("dflash2", recipe.Model.Speculative!.Method);
        Assert.Equal(2, recipe.Model.Sources.Count);
        Assert.All(recipe.Model.Sources, source => Assert.Matches("^[a-f0-9]{40}$", source.Revision!));

        await using var cluster = await MoveCluster.StartAsync(o => WithTensorFold(o), o => WithTensorFold(o), [], MoveCluster.Model("live", "live-weights"));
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
        // An agent that builds the recipe without the libjpeg-turbo layer cannot stage it.
        var unfixed = MoveService.CompareRecipe(recipe, recipe.Model, MoveCluster.Target,
            caps with { Features = [AgentFeatures.MiaQwen4Build] }, [], [], 100);
        Assert.Contains(unfixed.Requirements, item => item.Item == "Engine image" && item.State == "Agent upgrade required" && item.Blocks);
        Assert.False(unfixed.CanPrepare);
        // An agent with the first libjpeg-turbo layer leaves TensorFold's loader on Mia's distro path, so it is outdated too.
        var unpinned = MoveService.CompareRecipe(recipe, recipe.Model, MoveCluster.Target,
            caps with { Features = [AgentFeatures.MiaQwen4Build, AgentFeatures.MiaQwen4BuildJpeg] }, [], [], 100);
        Assert.Contains(unpinned.Requirements, item => item.Item == "Engine image" && item.State == "Agent upgrade required" && item.Blocks);
        Assert.False(unpinned.CanPrepare);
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

    [Fact]
    public async Task RecipeImageRefreshRebuildsOnTheCurrentPlacementWithoutChangingTheModel()
    {
        var recipe = InstallRecipe.Find("qwen4-35b-fp8-tensorfold-v1");
        var placed = recipe.Model with { InstallRecipeId = recipe.Id, Placement = new ModelPlacement(MoveCluster.Target) };
        var onOldAgent = placed with { Id = "qwen4-old-agent", ServedName = "qwen4-old-agent", Placement = new ModelPlacement(MoveCluster.Source) };
        var unplaced = placed with { Id = "qwen4-unplaced", ServedName = "qwen4-unplaced", Placement = null };

        // The DGX still builds the previous JPEG overlay.
        await using var cluster = await MoveCluster.StartAsync(o => WithTensorFold(o, upstreamVision: false), o => WithTensorFold(o), [],
            MoveCluster.Model("live", "live-weights"), placed, onOldAgent, unplaced);
        cluster.Dgx.AddFolder("live-weights");
        await using var master = await cluster.StartMasterAsync();
        await master.StartModelAsync("live");
        string before = JsonSerializer.Serialize(await master.Models.GetAsync(placed.Id, Ct));

        var refresh = await master.Moves.RefreshRecipeImageAsync(placed.Id, Operator, Ct);
        Assert.True(refresh.Submitted);
        Assert.Equal((placed.Id, MoveCluster.Target, "tensorfold:source"), (refresh.ModelId, refresh.NodeId, refresh.Image));
        // The durable reference names the operator, so its close line is attributed to them, not to the system.
        var reference = await master.Get<AgentOperationRunner>().GetReferenceAsync(refresh.OperationId, Ct);
        Assert.Equal(AuditOwners.RecipeRefresh(placed.Id, Operator), reference?.Owner);
        Assert.Equal(Operator, AuditOwners.ActorOf(reference?.Owner));
        var status = refresh;
        for (int i = 0; i < 300 && status.Reference == AgentOperationReferenceStatus.Open; i++)
        {
            await Task.Delay(100, Ct);
            status = await master.Moves.GetRecipeImageRefreshAsync(placed.Id, refresh.OperationId, Ct);
        }
        Assert.Equal(AgentOperationOutcome.Succeeded, status.Outcome);
        Assert.False((await master.Moves.GetRecipeImageRefreshAsync(placed.Id, refresh.OperationId, Ct)).Submitted);
        var operation = await master.Client(MoveCluster.Target).GetOperationAsync(refresh.OperationId, Ct);
        Assert.Equal(OperationKinds.ImagePull, operation?.Kind);

        // Placement, settings and checkpoints are untouched (only the built image is pinned), nothing was started and the
        // other model keeps running.
        var refreshed = (await master.Models.GetAsync(placed.Id, Ct))!;
        Assert.Equal(operation!.ReadResult<ImageInfo>()!.Id, refreshed.Container!.PinnedImageId);
        Assert.Equal(before, JsonSerializer.Serialize(refreshed with { Container = refreshed.Container with { PinnedImageId = null } }));
        Assert.Null(await master.Moves.GetAsync(placed.Id, Ct));
        Assert.Null(await master.Client(MoveCluster.Target).GetRuntimeAsync(placed.Id, Ct));
        Assert.Equal(ModelState.Ready, (await master.Client(MoveCluster.Source).GetRuntimeAsync("live", Ct))?.State);

        // Status is only readable through the model that owns the refresh.
        await Assert.ThrowsAsync<MoveRefusedException>(() => master.Moves.GetRecipeImageRefreshAsync("live", refresh.OperationId, Ct));
        await Assert.ThrowsAsync<MoveRefusedException>(() => master.Moves.GetRecipeImageRefreshAsync(onOldAgent.Id, refresh.OperationId, Ct));
        await Assert.ThrowsAsync<MoveRefusedException>(() => master.Moves.GetRecipeImageRefreshAsync(placed.Id, "op-unknown", Ct));

        var outdated = await Assert.ThrowsAsync<MoveRefusedException>(() => master.Moves.RefreshRecipeImageAsync(onOldAgent.Id, Operator, Ct));
        Assert.Contains("Update the target's agent", outdated.Message, StringComparison.Ordinal);
        await Assert.ThrowsAsync<MoveRefusedException>(() => master.Moves.RefreshRecipeImageAsync(unplaced.Id, Operator, Ct));
        await Assert.ThrowsAsync<MoveRefusedException>(() => master.Moves.RefreshRecipeImageAsync("live", Operator, Ct));
        await Assert.ThrowsAsync<MoveRefusedException>(() => master.Moves.RefreshRecipeImageAsync("missing-model", Operator, Ct));

        // A repeated refresh after the first one finished sends a new operation on the same placement.
        var again = await master.Moves.RefreshRecipeImageAsync(placed.Id, Operator, Ct);
        Assert.NotEqual(refresh.OperationId, again.OperationId);
        Assert.Equal(MoveCluster.Target, again.NodeId);
    }

    [Fact]
    public async Task RecipeImageRefreshPinsTheBuiltImageAndAMovedTagSaysImageChangedAndRefusesTheStart()
    {
        var recipe = InstallRecipe.Find("qwen4-35b-fp8-tensorfold-v1");
        var placed = recipe.Model with { InstallRecipeId = recipe.Id, Placement = new ModelPlacement(MoveCluster.Target) };
        await using var cluster = await MoveCluster.StartAsync(o => WithTensorFold(o), o => WithTensorFold(o), [], placed);
        cluster.Pc.AddImage(recipe.LocalImage); // the image the tag named before the refresh, in the node's report
        await using var master = await cluster.StartMasterAsync();
        var runtime = master.Get<IModelRuntime>();
        var cache = master.Get<MirbadLLM.Orchestration.Nodes.NodeStatusCache>();
        cache.UpdateCapabilities(MoveCluster.Target, await master.Client(MoveCluster.Target).GetCapabilitiesAsync(Ct));

        var refresh = await master.Moves.RefreshRecipeImageAsync(placed.Id, Operator, Ct);
        for (int i = 0; i < 300 && refresh.Reference == AgentOperationReferenceStatus.Open; i++)
        {
            await Task.Delay(100, Ct);
            refresh = await master.Moves.GetRecipeImageRefreshAsync(placed.Id, refresh.OperationId, Ct);
        }
        Assert.Equal(AgentOperationOutcome.Succeeded, refresh.Outcome);
        string pinned = (await master.Models.GetAsync(placed.Id, Ct))!.Container!.PinnedImageId!;
        var tag = (await master.Client(MoveCluster.Target).ListImagesAsync(Ct)).Single(i => i.Ref == recipe.LocalImage);
        Assert.Equal(tag.Id, pinned);

        // Unchanged tag: the refresh reread the node's report, so the image it built is not taken for a change.
        Assert.Null((await runtime.GetStatusAsync(placed.Id, Ct)).ImageChanged);

        // The tag moves to another image on the node.
        cluster.Pc.AddImage(recipe.LocalImage);
        cache.UpdateCapabilities(MoveCluster.Target, await master.Client(MoveCluster.Target).GetCapabilitiesAsync(Ct));
        string moved = (await master.Client(MoveCluster.Target).ListImagesAsync(Ct)).Single(i => i.Ref == recipe.LocalImage).Id!;
        var expected = new ImageChange(pinned, moved);
        Assert.Equal(expected, (await runtime.GetStatusAsync(placed.Id, Ct)).ImageChanged);
        Assert.Equal(expected, (await runtime.ListStatusAsync(Ct)).Single(s => s.Id == placed.Id).ImageChanged);
        Assert.Equal("Image changed", expected.Message);

        var refused = await Assert.ThrowsAsync<ArgumentException>(() => runtime.StartAsync(placed.Id, ct: Ct));
        Assert.Contains("Refresh the recipe image, or pin the new one.", refused.Message, StringComparison.Ordinal);
        Assert.Equal(ErrorCodes.SpecRejected, Assert.IsType<AgentException>(refused.InnerException).Code);
        Assert.Null(await master.Client(MoveCluster.Target).GetRuntimeAsync(placed.Id, Ct));

        // A pin names one node's build of the tag: placed on another node, the model drops it and behaves as unpinned.
        var stored = (await master.Models.GetAsync(placed.Id, Ct))!;
        using (ModelWriteScope.ExpectStoredPlacement(stored.Placement))
            await master.Models.UpsertAsync(stored with { Placement = new ModelPlacement(MoveCluster.Source) }, Ct);
        Assert.Null((await master.Models.GetAsync(placed.Id, Ct))!.Container!.PinnedImageId);
        Assert.Null((await runtime.GetStatusAsync(placed.Id, Ct)).ImageChanged);
    }

    [Fact]
    public async Task ASecondRefreshNobodyReadsThroughMcpLeavesNoStalePinAndItsCloseElsewherePinsTheNewBuild()
    {
        var recipe = InstallRecipe.Find("qwen4-35b-fp8-tensorfold-v1");
        var placed = recipe.Model with { InstallRecipeId = recipe.Id, Placement = new ModelPlacement(MoveCluster.Target) };
        await using var cluster = await MoveCluster.StartAsync(o => WithTensorFold(o), o => WithTensorFold(o), [], placed);
        cluster.Pc.AddImage(recipe.LocalImage);
        await using var master = await cluster.StartMasterAsync();
        var runtime = master.Get<IModelRuntime>();
        var runner = master.Get<AgentOperationRunner>();
        var cache = master.Get<MirbadLLM.Orchestration.Nodes.NodeStatusCache>();
        cache.UpdateCapabilities(MoveCluster.Target, await master.Client(MoveCluster.Target).GetCapabilitiesAsync(Ct));

        async Task<AgentOperationReference> RefreshAsync()
        {
            var refresh = await master.Moves.RefreshRecipeImageAsync(placed.Id, Operator, Ct);
            AgentOperationReference reference = (await runner.GetReferenceAsync(refresh.OperationId, Ct))!;
            // Not the MCP read: the runner's own observation, as the node monitor and a master restart use it.
            for (int i = 0; i < 300 && reference.Status == AgentOperationReferenceStatus.Open; i++)
            {
                await Task.Delay(100, Ct);
                reference = (await runner.ObserveAsync(reference, Ct)).Reference;
            }
            Assert.Equal(AgentOperationOutcome.Succeeded, reference.Outcome);
            return reference;
        }

        await RefreshAsync();
        string first = (await master.Models.GetAsync(placed.Id, Ct))!.Container!.PinnedImageId!;
        Assert.NotNull(first);

        // The second refresh drops the first pin when it is submitted, and its close pins the new build.
        var second = await master.Moves.RefreshRecipeImageAsync(placed.Id, Operator, Ct);
        Assert.Null((await master.Models.GetAsync(placed.Id, Ct))!.Container!.PinnedImageId);
        AgentOperationReference reference = (await runner.GetReferenceAsync(second.OperationId, Ct))!;
        for (int i = 0; i < 300 && reference.Status == AgentOperationReferenceStatus.Open; i++)
        {
            await Task.Delay(100, Ct);
            reference = (await runner.ObserveAsync(reference, Ct)).Reference;
        }
        string built = (await master.Client(MoveCluster.Target).ListImagesAsync(Ct)).Single(i => i.Ref == recipe.LocalImage).Id!;
        Assert.NotEqual(first, built);
        Assert.Equal(built, (await master.Models.GetAsync(placed.Id, Ct))!.Container!.PinnedImageId);
        Assert.Null((await runtime.GetStatusAsync(placed.Id, Ct)).ImageChanged);
        LaunchSpecBuilder.RequirePinnedImage((await master.Models.GetAsync(placed.Id, Ct))!, (await master.Get<INodeRegistry>().GetAsync(MoveCluster.Target, Ct))!,
            cache.GetNode(MoveCluster.Target)!.Capabilities!.Images); // a start is not refused
    }

    private static FakeAgentOptions WithTensorFold(FakeAgentOptions o, bool upstreamVision = true)
    {
        string[] recipeBuilds = upstreamVision
            ? [.. AgentFeatures.RecipeBuilds]
            : [AgentFeatures.MiaQwen4Build, AgentFeatures.MiaQwen4BuildJpeg, AgentFeatures.MiaQwen4BuildJpegLoader];
        return o with
        {
            Features = [.. o.Features, AgentFeatures.DownloadsHfNative, .. recipeBuilds],
            ExtraRuntimes = [new RuntimeCapability { Kind = RuntimeKind.TensorFold, Delivery = LaunchDelivery.Container, Available = true }],
        };
    }
}
