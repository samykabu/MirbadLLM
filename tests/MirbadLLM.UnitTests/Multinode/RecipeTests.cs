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
    public void ControllerAndStandaloneAgentReadTheSamePinnedRecipes()
    {
        var agent = typeof(PinnedRecipeImage).Assembly.GetManifestResourceNames();
        var pinned = InstallRecipe.Catalog.Where(r => r.BuildScript.Length == 0).ToList();
        Assert.NotEmpty(pinned);
        Assert.Equal(PinnedRecipeImage.Catalog.Count, pinned.Count);
        foreach (var recipe in pinned)
        {
            Assert.Contains($"install-recipe.runtime-{recipe.Id}.json", agent);
            Assert.Equal(PinnedRecipeImage.Catalog[recipe.Id].Digest, PinnedRecipeImage.DigestOf(recipe.Model));
        }
    }

    [Theory]
    [InlineData("qwen38-27b-nvidia-nvfp4")]
    [InlineData("inkling-2-mini-tensorfold")]
    [InlineData("muse-glimmer-15-30b-nvfp4-dflash2")]
    [InlineData("midad-gemma4-12b")]
    [InlineData("midad-bge-m3")]
    [InlineData("nemochonk-nano-95b-basalt-0110")]
    [InlineData("nemochonk-nano-95b-e32-mtp")]
    [InlineData("surogate37-35b-a3b-nvfp4-v0360")]
    [InlineData("daisyrose-27b-nvfp4-v101")]
    [InlineData("qwen4-35b-gsq-iq3-xxs-mtp-v120")]
    [InlineData("qwen4-35b-fp8-tensorfold-v150")]
    public async Task PinnedInstallAndMoveVerifyTheSameImageAndWeights(string id)
    {
        var recipe = InstallRecipe.Find(id);
        var image = PinnedRecipeImage.Catalog[id];
        var model = InstallRecipe.AttachExisting(recipe.Model);
        Assert.Equal(id, model.InstallRecipeId);
        var withoutSources = InstallRecipe.AttachExisting(recipe.Model with { Sources = [] });
        if (id.StartsWith("midad-", StringComparison.Ordinal))
            Assert.Equal(model.Sources, withoutSources.Sources);
        else
            Assert.Null(withoutSources.InstallRecipeId);
        FakeAgentOptions Capable(FakeAgentOptions o) => WithTensorFold(o) with
        {
            Features = [.. o.Features, AgentFeatures.DownloadsHfNative, image.Feature],
            ExtraRuntimes = model.Runtime == RuntimeKind.Vllm ? [] :
                [new RuntimeCapability { Kind = model.Runtime, Delivery = LaunchDelivery.Container, Available = true }],
        };
        await using var cluster = await MoveCluster.StartAsync(Capable, Capable, [], MoveCluster.Model("live", "live-weights"));
        cluster.Pc.ApproveDigest(image.Digest);
        cluster.Dgx.ApproveDigest(image.Digest);
        await using var master = await cluster.StartMasterAsync(withMirror: true);
        var caps = await master.Client(MoveCluster.Target).GetCapabilitiesAsync(Ct);
        var bare = MoveService.CompareRecipe(recipe, model, MoveCluster.Target, caps, [], [], 100);
        if (recipe.MirrorRepository is not null)
        {
            var blocked = MoveService.CompareRecipe(recipe, model, MoveCluster.Target,
                caps with { RecipeRegistryReachable = false, EngineStorage = new ModelRootInfo("engine", 1, 2, 0) }, [], [], 100, true);
            Assert.Contains(blocked.Requirements, item => item.Item == "Private registry" && item.Blocks);
            Assert.Contains(blocked.Requirements, item => item.Item == "Engine storage" && item.Blocks);
        }
        Assert.Equal(recipe.MirrorRepository is not null, bare.Requirements.Any(r => r.State == "Mirror required" && r.Blocks));
        var preview = await master.Moves.PreviewInstallAsync(recipe, MoveCluster.Target, Ct);
        Assert.True(preview.CanPrepare, string.Join(", ", preview.Requirements));
        Assert.Contains(preview.Requirements, r => r.State == "Pull on target");
        Assert.DoesNotContain(AgentRoutes.ImagePull.Name, cluster.Pc.Requests);
        await master.Moves.InstallRecipeAsync(id, MoveCluster.Target, Caller, Ct);
        await master.WaitForMoveEndAsync(id);
        var saved = Assert.IsType<ModelDefinition>(await master.Models.GetAsync(id, Ct));
        Assert.Equal((id, MoveCluster.Target), (saved.InstallRecipeId, saved.Placement?.NodeId));
        await master.Moves.StartMoveAsync(id, new ModelMoveRequest { TargetNodeId = MoveCluster.Source }, Caller, Ct);
        await master.WaitForMoveEndAsync(id);
        Assert.Equal(MoveCluster.Source, (await master.Models.GetAsync(id, Ct))!.Placement?.NodeId);
        foreach (string node in new[] { MoveCluster.Source, MoveCluster.Target })
        {
            var client = master.Client(node);
            Assert.Contains(await client.ListImagesAsync(Ct), i => i.Digest == image.Digest);
            foreach (var source in model.Sources)
                Assert.Equal(source.Revision, (await client.GetDownloadAsync(source.Folder, Ct))?.Revision);
            Assert.Null(await client.GetRuntimeAsync(id, Ct));
        }
    }

    [Fact]
    public async Task NemoChonkInstallAndMoveStageBothCheckpointsAndThePinnedServer()
    {
        var recipe = InstallRecipe.Find(NemoChonkRecipe.Id);
        var model = InstallRecipe.AttachExisting(recipe.Model);
        Assert.Equal(recipe.Id, model.InstallRecipeId);
        Assert.Equal("tensorfold-nemochonk", TensorFoldArgs.Build(model, 8000)[0]);
        Assert.Null(InstallRecipe.AttachExisting(recipe.Model with { Sources = [] }).InstallRecipeId);
        Assert.Equal(NemoChonkRecipe.Digest, model.Container!.ImageDigest);

        static FakeAgentOptions Capable(FakeAgentOptions options) => WithTensorFold(options) with
        {
            Features = [.. options.Features, AgentFeatures.DownloadsHfNative, NemoChonkRecipe.BuilderFeature],
        };
        await using var cluster = await MoveCluster.StartAsync(Capable, Capable, [], MoveCluster.Model("live", "live-weights"));
        cluster.Pc.ApproveDigest(NemoChonkRecipe.Digest);
        cluster.Dgx.ApproveDigest(NemoChonkRecipe.Digest);
        await using var master = await cluster.StartMasterAsync();
        var preview = await master.Moves.PreviewInstallAsync(recipe, MoveCluster.Target, Ct);
        Assert.True(preview.CanPrepare, string.Join(", ", preview.Requirements));
        Assert.Equal(2, preview.Requirements.Count(x => x.State == "Download required"));
        Assert.Contains(preview.Requirements, x => x.Item == "Runtime volume" && x.State == "Build on target");
        Assert.DoesNotContain(AgentRoutes.ImagePull.Name, cluster.Pc.Requests);
        var caps = await master.Client(MoveCluster.Target).GetCapabilitiesAsync(Ct);
        Assert.False(MoveService.CompareRecipe(recipe, model, MoveCluster.Target,
            caps with { Features = [AgentFeatures.DownloadsHfNative] }, [], [], 110).CanPrepare);
        Assert.False(MoveService.CompareRecipe(recipe, model with { Container = model.Container with { ImageDigest = null } },
            MoveCluster.Target, caps, [], [], 110).CanPrepare);

        await master.Moves.InstallRecipeAsync(recipe.Id, MoveCluster.Target, Caller, Ct);
        await master.WaitForMoveEndAsync(model.Id);
        var saved = Assert.IsType<ModelDefinition>(await master.Models.GetAsync(model.Id, Ct));
        Assert.Equal((recipe.Id, MoveCluster.Target), (saved.InstallRecipeId, saved.Placement?.NodeId));
        Assert.Contains(AgentRoutes.ImagePull.Name, cluster.Pc.Requests);
        var next = await master.Moves.PreviewMoveRecipeAsync(saved, MoveCluster.Source, Ct);
        Assert.Equal(preview.Requirements.Select(x => x.Item), next.Requirements.Select(x => x.Item));
        await master.Moves.StartMoveAsync(saved.Id, new ModelMoveRequest { TargetNodeId = MoveCluster.Source }, Caller, Ct);
        await master.WaitForMoveEndAsync(saved.Id);
        Assert.Equal(MoveCluster.Source, (await master.Models.GetAsync(model.Id, Ct))!.Placement?.NodeId);
        Assert.Contains(AgentRoutes.ImagePull.Name, cluster.Dgx.Requests);
        foreach (var nodeId in new[] { MoveCluster.Source, MoveCluster.Target })
        {
            var client = master.Client(nodeId);
            Assert.Contains(await client.ListImagesAsync(Ct), image => image.Digest == NemoChonkRecipe.Digest);
            foreach (var source in model.Sources)
            {
                var status = await client.GetDownloadAsync(source.Folder, Ct);
                Assert.Equal(source.RepoId, status?.RepoId);
                Assert.Equal(source.Revision, status?.Revision);
            }
            Assert.Null(await client.GetRuntimeAsync(model.Id, Ct));
        }
    }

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

    [Fact]
    public void LegacyProfilesKeepTheirLaunchSettingsUntilMoveCommits()
    {
        var gemma = InstallRecipe.Find("midad-gemma4-12b").Model;
        var legacy = gemma with
        {
            AutoStart = true, Sources = [],
            LlamaCpp = gemma.LlamaCpp! with
            {
                ModelFile = "Midad-Gemma4-12B/gemma4-12b-it-qat.gguf",
                ProjectorFile = "Midad-Gemma4-12B/gemma4-12b-mmproj.gguf",
            },
        };
        var attached = InstallRecipe.AttachExisting(legacy);
        Assert.Same(legacy.LlamaCpp, attached.LlamaCpp);
        Assert.True(attached.AutoStart);
        Assert.Equal(gemma.LlamaCpp, InstallRecipe.OnTarget(attached).LlamaCpp);
        Assert.Same(gemma.Sources, attached.Sources);
        var changed = legacy with { LlamaCpp = legacy.LlamaCpp with { ProjectorFile = null } };
        Assert.Same(changed, InstallRecipe.AttachExisting(changed));

        var inkling = InstallRecipe.Find("inkling-2-mini-tensorfold").Model;
        Assert.Equal(TensorFoldArgs.Build(inkling, 8000), TensorFoldArgs.Build(InstallRecipe.AttachExisting(inkling), 8000));
        Assert.Contains("/models/Inkling-2-Mini-DFlash2", TensorFoldArgs.Build(inkling, 8000));
    }

    [Fact]
    public void UpgradeKeepsTheOriginalAndStagesACompatibleManualProfile()
    {
        var recipe = InstallRecipe.Find("muse-glimmer-15-30b-basalt-0110");
        var old = recipe.Model with
        {
            Id = recipe.UpgradeFrom!, ServedName = "original", AutoStart = true, MaxModelLen = 32768,
            Placement = new ModelPlacement("source"), Container = recipe.Model.Container! with { Image = "basalt:0.10.0" },
        };
        var upgraded = recipe.WithSettingsFrom(old).Model;
        Assert.Equal(recipe.LocalImage, upgraded.Container!.Image);
        Assert.Equal(32768, upgraded.MaxModelLen);
        Assert.False(upgraded.AutoStart);
        Assert.Null(upgraded.Placement);
        Assert.NotEqual(old.Id, upgraded.Id);
        Assert.Equal("source", old.Placement.NodeId);
        Assert.Throws<MoveRefusedException>(() => recipe.WithSettingsFrom(old with { Sources = [] }));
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
