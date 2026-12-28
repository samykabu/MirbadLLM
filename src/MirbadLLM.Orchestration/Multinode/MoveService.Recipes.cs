using System.Collections.Concurrent;
using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Agents;
using MirbadLLM.Orchestration.Audit;

namespace MirbadLLM.Orchestration.Multinode;

/// <summary>
/// One in-place recipe image refresh: the agent image-pull operation the controller sent for it, read from that
/// operation's existing reference. <paramref name="Status"/> is the agent's answer when it was reachable.
/// </summary>
public sealed record RecipeImageRefresh(
    string ModelId,
    string OperationId,
    string NodeId,
    string Image,
    AgentOperationReferenceStatus Reference,
    AgentOperationOutcome? Outcome,
    string? Error,
    OperationStatus? Status)
{
    public bool Submitted { get; init; }
}

public sealed partial class MoveService
{
    private static ModelDefinition ResolveInstallModel(InstallRecipe recipe) => recipe.Model with { InstallRecipeId = recipe.Id };

    public Task<RecipePreview> PreviewInstallAsync(InstallRecipe recipe, string nodeId, CancellationToken ct = default) =>
        PreviewRecipeAsync(recipe, ResolveInstallModel(recipe), nodeId, ct);

    public Task<RecipePreview> PreviewMoveRecipeAsync(ModelDefinition model, string nodeId, CancellationToken ct = default)
    {
        var id = model.InstallRecipeId ?? throw new ArgumentException("The model has no saved install recipe.", nameof(model));
        var recipe = InstallRecipe.Catalog.FirstOrDefault(r => r.Id == id);
        return recipe is null
            ? Task.FromResult(new RecipePreview(id, nodeId, [new("Recipe", "Unavailable", $"Restore recipe '{id}' on the controller before moving this model.", true)]))
            : PreviewRecipeAsync(recipe, model, nodeId, ct);
    }

    /// <summary>Inventory only. Never queues a download, pulls an image, changes placement or starts a model.</summary>
    public async Task<RecipePreview> PreviewRecipeAsync(InstallRecipe recipe, ModelDefinition model, string nodeId, CancellationToken ct = default)
    {
        var node = await _nodes.GetAsync(nodeId, ct).ConfigureAwait(false);
        var live = _cache.GetNode(nodeId);
        if (node is not { Approved: true, Revoked: false, Draining: false } || live?.IsServing != true)
            return new(recipe.Id, nodeId, [new("Target", "Unavailable", "Select an approved, connected node that is not draining.", true)]);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            var client = _clients.GetClient(nodeId);
            var caps = client.GetCapabilitiesAsync(timeout.Token);
            var folders = client.ListModelFoldersAsync(timeout.Token);
            var downloads = client.ListDownloadsAsync(timeout.Token);
            await Task.WhenAll(caps, folders, downloads).ConfigureAwait(false);
            return CompareRecipe(recipe, model, nodeId, await caps.ConfigureAwait(false), await folders.ConfigureAwait(false),
                await downloads.ConfigureAwait(false), live.Memory?.HostAvailableGiB, MirrorConfigured);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested &&
            ex is AgentException or AgentUnreachableException or OperationCanceledException or HttpRequestException)
        {
            return new(recipe.Id, nodeId, [new("Inventory", "Unknown", "The target inventory could not be read. Retry the check.", true)]);
        }
    }

    private bool MirrorConfigured => !string.IsNullOrWhiteSpace(_options.RecipeMirror) &&
        !string.IsNullOrWhiteSpace(_options.RecipeMirrorUser) && !string.IsNullOrWhiteSpace(_options.RecipeMirrorPassword);

    private ImagePullRequest WithMirror(ImagePullRequest request)
    {
        if (!MirrorConfigured || request.RecipeBuildId is not { } id ||
            !PinnedRecipeImage.Catalog.TryGetValue(id, out var pinned) || pinned.MirrorRepository is null ||
            pinned.LocalImage != request.Image || pinned.Digest != request.Digest)
            return request;
        return request with
        {
            RecipeMirror = $"{_options.RecipeMirror!.TrimEnd('/')}/{pinned.MirrorRepository}",
            Registry = new RegistryCredentials { Username = _options.RecipeMirrorUser!, Password = _options.RecipeMirrorPassword! },
        };
    }

    internal static RecipePreview CompareRecipe(InstallRecipe recipe, ModelDefinition model, string nodeId, NodeCapabilities caps,
        IReadOnlyList<ModelFolderEntry> folders, IReadOnlyList<NodeDownloadStatus> downloads, double? availableGiB, bool mirrorConfigured = false)
    {
        var items = new List<RecipeRequirement>();
        if (!recipe.Matches(model))
            items.Add(new("Recipe configuration", "Changed", "Restore the recipe runtime, drafter and pinned checkpoint sources before moving.", true));
        bool platform = caps.Os.Family == "linux" && caps.Arch == recipe.Arch && caps.Memory.Model == recipe.MemoryModel &&
            caps.Gpus.Any(g => g.ComputeCapability == recipe.ComputeCapability);
        items.Add(new("Platform", platform ? "Compatible" : "Incompatible",
            $"Requires Linux {recipe.Arch} with {recipe.MemoryModel} memory and CUDA compute capability {recipe.ComputeCapability}.", !platform));
        bool runtime = caps.Runtimes.Any(r => r.Kind == model.Runtime && r.Available);
        items.Add(new("Runtime", runtime ? "Available" : "Missing", model.Runtime.ToString(), !runtime));

        bool verifiedDownloads = caps.Features.Contains(AgentFeatures.DownloadsHfNative) || caps.Features.Contains(AgentFeatures.MoveTransfer);
        items.Add(new("Checkpoint verification", verifiedDownloads ? "Available" : "Agent upgrade required",
            "The target must support verified checkpoint downloads.", !verifiedDownloads));

        long engineBytes = 0;
        if (recipe.Id == NemoChonkRecipe.Id)
        {
            bool supported = caps.Features.Contains(NemoChonkRecipe.BuilderFeature);
            bool volume = caps.Features.Contains(NemoChonkRecipe.VolumeFeature);
            bool cached = HasImage(caps.Images, NemoChonkRecipe.Image, NemoChonkRecipe.Digest) ||
                HasImage(caps.Images, NemoChonkRecipe.Pinned, NemoChonkRecipe.Digest);
            items.Add(new("Engine image", cached ? "Verify upstream image" : "Pull on target", NemoChonkRecipe.Pinned));
            items.Add(new("Runtime volume", !supported ? "Unavailable" : volume ? "Verify on target" : "Build on target",
                supported ? $"{NemoChonkRecipe.Volume} · Verify the server checksum and build the upstream {recipe.BuildScript} target if needed." :
                "The target needs an agent with TensorFold 1.4.10 SM121 staging and permission for the pinned TensorFold and CUDA build images.", !supported));
        }
        else if (PinnedRecipeImage.Catalog.TryGetValue(recipe.Id, out var pinned))
        {
            bool supported = caps.Features.Contains(pinned.Feature);
            string repository = recipe.LocalImage[..recipe.LocalImage.LastIndexOf(':')];
            bool cached = HasImage(caps.Images, recipe.LocalImage, pinned.Digest) ||
                HasImage(caps.Images, $"{repository}@{pinned.Digest}", pinned.Digest);
            if (!cached) engineBytes = recipe.ImageBytes;
            if (recipe.MirrorRepository is not null && mirrorConfigured)
                items.Add(new("Private registry", caps.RecipeRegistryReachable switch
                {
                    true => "Reachable", false => "Unreachable", _ => "Not checked",
                }, caps.RecipeRegistryReachable switch
                {
                    true => "Registry v2 answered over HTTPS. Pull authorization is verified during staging.",
                    false => "Check DNS, routing and TLS on the target node.",
                    _ => "The agent has no registry probe result. Access will be checked during staging.",
                }, !cached && caps.RecipeRegistryReachable == false));
            bool missingMirror = !cached && recipe.MirrorRepository is not null && !mirrorConfigured;
            items.Add(new("Engine image", !supported ? "Unavailable" : cached ? "Verify on target" :
                missingMirror ? "Mirror required" : "Pull on target",
                !supported ? $"Update the agent or approve {repository}@{pinned.Digest} on this node." :
                missingMirror ? $"Configure the controller's private recipe mirror for {recipe.LocalImage}." :
                $"{recipe.LocalImage} · {pinned.Digest}", !supported || missingMirror));
        }
        else if (model.Container is { } container)
        {
            bool present = HasImage(caps.Images, container.Image, container.ImageDigest);
            bool builder = caps.Features.Contains(AgentFeatures.MiaQwen4BuildVision);
            bool outdated = !builder && AgentFeatures.RecipeBuilds.Any(caps.Features.Contains);
            bool supported = builder && container.Image == recipe.LocalImage && !caps.Features.Contains(AgentFeatures.ImagesDigestPinned);
            items.Add(new("Engine image", outdated ? "Agent upgrade required" : !supported ? "Unsupported" : present ? "Verify upstream image" : "Build on target",
                supported ? $"{container.Image} from {recipe.Source}, using {recipe.BuildScript} with upstream JPEG and WebP support." :
                outdated ? "Update the target's agent. Its recipe builder uses an older TensorFold revision." :
                $"The target needs the upstream recipe builder and must permit {recipe.LocalImage}.", !supported));
        }

        long missingBytes = 0;
        foreach (var source in model.Sources)
        {
            var folder = folders.FirstOrDefault(f => f.Folder == source.Folder);
            var download = downloads.FirstOrDefault(d => d.Folder == source.Folder);
            // Mistral stores params.json and tekken.json instead of a Transformers config.json.
            bool otherLayout = model.Runtime is RuntimeKind.Basalt or RuntimeKind.LlamaCpp ||
                source.Folder != model.ModelPath && model.ModelPath.StartsWith(source.Folder + "/", StringComparison.Ordinal) ||
                source.RepoId == "mistralai/NemoChonk-Nano-95B-A7B-Preview";
            bool incomplete = folder is not null && (folder.Partial || (!folder.HasConfig && !otherLayout) ||
                (otherLayout && folder.SizeBytes < recipe.DownloadBytes[source.Folder]));
            string state = folder is null ? "Download required" : incomplete ? "Incomplete" : "Verify on target";
            if (folder is not null && !incomplete && download is { State: DownloadState.Completed } &&
                source.RepoId == download.RepoId && source.Revision == download.Revision) state = "Downloaded";
            if (recipe.DownloadBytes.TryGetValue(source.Folder, out long bytes))
                missingBytes += Math.Max(0, bytes - (folder?.SizeBytes ?? 0));
            items.Add(new(source.Folder, state, $"{source.RepoId} @ {source.Revision}"));
        }

        var root = caps.ModelRoots.FirstOrDefault(r => r.Name == "models");
        if (engineBytes > 0)
        {
            var engine = caps.EngineStorage;
            bool shared = root is not null && root.TotalBytes == engine?.TotalBytes;
            long estimate = engineBytes + (shared ? missingBytes : 0);
            bool insufficient = engine?.FreeBytes < estimate;
            items.Add(new("Engine storage", engine is null ? "Unknown" : insufficient ? "Insufficient" : "Available",
                $"Allow {engineBytes / 1073741824.0:F1} GiB for the image. " +
                (engine is null ? "Docker storage was not reported." :
                    $"{engine.FreeBytes / 1073741824.0:F1} GiB free on the container filesystem (estimated)." +
                    (shared ? " Includes checkpoint space in the check." : "")), insufficient));
        }
        if (root is not null)
            items.Add(new("Model storage", root.FreeBytes < missingBytes ? "Insufficient" : "Available",
                $"{root.FreeBytes / 1073741824.0:F1} GiB free. At least {missingBytes / 1073741824.0:F1} GiB needed for checkpoint data. Verification may require additional space.",
                root.FreeBytes < missingBytes));
        else items.Add(new("Model storage", "Unknown", "The target did not report free disk space."));
        bool tooSmall = caps.Memory.TotalGiB < model.MemoryBudgetGiB;
        items.Add(new("Serving memory", tooSmall ? "Insufficient capacity" : availableGiB < model.MemoryBudgetGiB ? "Busy" : "Checked at start",
            $"{model.MemoryBudgetGiB} GiB budget, {caps.Memory.TotalGiB:F1} GiB total" +
            (availableGiB is { } free ? $", {free:F1} GiB free." : ". Current free memory is unknown.") +
            " Staging leaves the model stopped.", tooSmall));
        return new(recipe.Id, nodeId, items);
    }

    private static void RequireRecipeTarget(RecipePreview preview)
    {
        if (!preview.CanPrepare)
            throw new MoveRefusedException(string.Join(" ", preview.Requirements.Where(item => item.Blocks).Select(item => item.Detail)));
    }

    /// <summary>Install through the same durable placement operation as Move, from an unplaced, stopped definition.</summary>
    public Task<OwnershipRecord> InstallRecipeAsync(string recipeId, string nodeId, MoveCaller caller, CancellationToken ct = default) =>
        InstallRecipeAsync(recipeId, nodeId, caller, null, ct);

    public async Task<OwnershipRecord> InstallRecipeAsync(string recipeId, string nodeId, MoveCaller caller, string? settingsFrom, CancellationToken ct)
    {
        RoleGate.Demand(UserRole.Operator);
        var recipe = InstallRecipe.Find(recipeId);
        if (settingsFrom is not null)
            recipe = recipe.WithSettingsFrom(await _models.GetAsync(settingsFrom, ct).ConfigureAwait(false)
                ?? throw new MoveRefusedException("The source profile no longer exists."));
        var model = ResolveInstallModel(recipe);
        RequireRecipeTarget(await PreviewRecipeAsync(recipe, model, nodeId, ct).ConfigureAwait(false));
        var stored = await _models.GetAsync(model.Id, ct).ConfigureAwait(false);
        if (stored is null)
        {
            using var create = ModelWriteScope.ExpectNewModel();
            await _models.UpsertAsync(model, ct).ConfigureAwait(false);
        }
        else if (settingsFrom is not null || stored.InstallRecipeId != recipeId || stored.Placement is not null)
        {
            throw new MoveRefusedException($"Model '{model.Id}' already exists. Open its settings to manage its placement.");
        }
        return await StartMoveAsync(model.Id, new ModelMoveRequest { TargetNodeId = nodeId }, caller, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Rebuilds a placed recipe model's known engine image on its current node, through the same durable recipe image
    /// operation Install and Move use. Placement, settings and checkpoints stay as they are (the agent only adds missing
    /// tokenizer compatibility files) and no model is started or stopped: a running model keeps its image until the
    /// operator restarts it. An open refresh of the same model is returned instead of sending another.
    /// </summary>
    public async Task<RecipeImageRefresh> RefreshRecipeImageAsync(string modelId, string actor, CancellationToken ct = default)
    {
        RoleGate.Demand(UserRole.Operator);
        ArgumentException.ThrowIfNullOrEmpty(actor);
        // One submission per model at a time on this controller: the open-reference check and the submit below must not
        // interleave with a second request for the same model. Only one controller is active at a time (fencing).
        if (!_refreshSubmitting.TryAdd(modelId, 0))
            throw new MoveRefusedException($"An image refresh of model '{modelId}' is already being submitted. Read its status, then retry if needed.");
        try
        {
            return await SubmitRecipeRefreshAsync(modelId, actor, ct).ConfigureAwait(false);
        }
        finally
        {
            _refreshSubmitting.TryRemove(modelId, out _);
        }
    }

    private readonly ConcurrentDictionary<string, byte> _refreshSubmitting = new(StringComparer.Ordinal);

    private async Task<RecipeImageRefresh> SubmitRecipeRefreshAsync(string modelId, string actor, CancellationToken ct)
    {
        var model = await _models.GetAsync(modelId, ct).ConfigureAwait(false)
            ?? throw new MoveRefusedException(ErrorCodes.ModelNotFound, $"Model '{modelId}' was not found.");
        if (model.InstallRecipeId is not { } recipeId)
            throw new MoveRefusedException($"Model '{modelId}' was not installed from a recipe.");
        var recipe = InstallRecipe.Catalog.FirstOrDefault(r => r.Id == recipeId)
            ?? throw new MoveRefusedException($"Restore recipe '{recipeId}' on the controller before refreshing its image.");
        if (model.Placement is not { NodeId: var nodeId })
            throw new MoveRefusedException($"Model '{modelId}' is not placed. Install or move it to a node instead.");
        if (await _ownership.GetForModelAsync(modelId, ct).ConfigureAwait(false) is { } holder)
            throw new ModelBusyException(modelId, holder);

        var open = (await _runner.ListOpenReferencesAsync(ct).ConfigureAwait(false))
            .LastOrDefault(r => AuditOwners.IsRecipeRefreshOf(r.Owner, modelId) && r.Action == OperationKinds.ImagePull);
        if (open is not null)
            return await ObserveRefreshAsync(modelId, open, ct).ConfigureAwait(false);

        RequireRecipeTarget(await PreviewRecipeAsync(recipe, model, nodeId, ct).ConfigureAwait(false));
        var node = await _nodes.GetAsync(nodeId, ct).ConfigureAwait(false)
            ?? throw new MoveRefusedException($"Node '{nodeId}' is no longer registered.");
        if (recipe.LocalImage is not { Length: > 0 } image || PinnedRecipeImage.ImageOf(model) != image ||
            LaunchSpecBuilder.ImageToPull(model, node, _options) is not (var pulled, var digest) || pulled != image ||
            digest != PinnedRecipeImage.DigestOf(recipe.Model))
            throw new MoveRefusedException($"Model '{modelId}' does not use the recipe engine image {recipe.LocalImage}.");

        // The old pin names the build this refresh replaces: drop it now, so a refresh whose end nobody sees never leaves a
        // stale pin that refuses starts. The finished refresh pins its own build.
        if (model.Container is { PinnedImageId: not null } pinnedContainer)
        {
            using (ModelWriteScope.ExpectStoredPlacement(model.Placement))
                await _models.UpsertAsync(model with { Container = pinnedContainer with { PinnedImageId = null } }, ct).ConfigureAwait(false);
        }

        var envelope = _runner.CreateEnvelope();
        var pull = new ImagePullRequest
        {
            OperationId = envelope.OperationId,
            IssuedAt = envelope.IssuedAt,
            ExpiresAt = envelope.ExpiresAt,
            Image = image,
            Digest = digest,
            RecipeBuildId = recipe.Id,
        };
        pull = WithMirror(pull);
        OperationStatus status;
        try
        {
            // The operator, not a system actor: kept by the reference observer while this controller runs, and in the
            // durable owner for a close observed after a restart.
            using var scope = AuditScope.Begin(actor);
            status = await _runner.SubmitAsync(nodeId, AgentRoutes.ImagePull, image, pull,
                (c, r, t) => c.PullImageAsync(r, t), AuditOwners.RecipeRefresh(modelId, actor), ct).ConfigureAwait(false);
        }
        catch (AgentException ex) when (ex.StatusCode is >= 400 and < 500)
        {
            throw new MoveRefusedException($"Node '{nodeId}' refused the recipe image {image}: {ex.Message}");
        }

        var reference = await _runner.GetReferenceAsync(envelope.OperationId, ct).ConfigureAwait(false);
        return new(modelId, envelope.OperationId, nodeId, image, reference?.Status ?? AgentOperationReferenceStatus.Open,
            reference?.Outcome, reference?.Error, status) { Submitted = true };
    }

    /// <summary>
    /// Reads a refresh started by <see cref="RefreshRecipeImageAsync"/> for this model. Refuses an id that is not this
    /// model's refresh (another model's, a move's, or any other operation).
    /// </summary>
    public async Task<RecipeImageRefresh> GetRecipeImageRefreshAsync(string modelId, string operationId, CancellationToken ct = default)
    {
        RoleGate.Demand(UserRole.Operator); // reading a finished refresh pins its image
        var reference = await _runner.GetReferenceAsync(operationId, ct).ConfigureAwait(false);
        if (reference is null || !AuditOwners.IsRecipeRefreshOf(reference.Owner, modelId) || reference.Action != OperationKinds.ImagePull)
            throw new MoveRefusedException(ErrorCodes.NotFound, $"Operation '{operationId}' is not a recipe image refresh of model '{modelId}'.");
        return await ObserveRefreshAsync(modelId, reference, ct).ConfigureAwait(false);
    }

    private async Task<RecipeImageRefresh> ObserveRefreshAsync(string modelId, AgentOperationReference reference, CancellationToken ct)
    {
        var observed = await _runner.ObserveAsync(reference, ct).ConfigureAwait(false);
        var current = observed.Reference;
        if (current.Outcome == AgentOperationOutcome.Succeeded)
            await PinRefreshedImageAsync(modelId, current, observed.Status, ct).ConfigureAwait(false);
        return new(modelId, current.OperationId, current.NodeId, current.Target, current.Status, current.Outcome,
            current.Error ?? observed.Failure?.Message, observed.Status);
    }

    /// <summary>
    /// Pins the image a finished refresh built (<see cref="ContainerRuntimeSettings.PinnedImageId"/>, from the pull's
    /// <see cref="ImageInfo"/> result) while the model still names that image on that node and the node's fresh report shows
    /// the tag on it. The report is read first, so status never compares the new pin with the tag's image before the
    /// refresh, and reading an older refresh later does not pin its image again.
    /// </summary>
    private async Task PinRefreshedImageAsync(string modelId, AgentOperationReference reference, OperationStatus? status, CancellationToken ct)
    {
        try
        {
            var client = _clients.GetClient(reference.NodeId);
            // The node monitor often closes the reference first, and then the observation carries no status.
            status ??= await client.GetOperationAsync(reference.OperationId, ct).ConfigureAwait(false);
            string? id = status?.ReadResult<ImageInfo>()?.Id;
            if (id?.StartsWith("sha256:", StringComparison.Ordinal) != true)
                return;

            var caps = await client.GetCapabilitiesAsync(ct).ConfigureAwait(false);
            if (_cacheIndex?.UpdateCapabilities(reference.NodeId, caps) == true)
                await _nodes.UpdateAsync(reference.NodeId, r => r.Uid == reference.NodeUid ? r with { LastCapabilities = caps } : r, ct).ConfigureAwait(false);
            if (caps.Images.FirstOrDefault(i => i.Ref == reference.Target)?.Id != id)
                return;

            var model = await _models.GetAsync(modelId, ct).ConfigureAwait(false);
            if (model?.Container is not { } container || container.ImageDigest is not null ||
                container.Image != reference.Target || model.Placement?.NodeId != reference.NodeId || container.PinnedImageId == id)
                return;
            using (ModelWriteScope.ExpectStoredPlacement(model.Placement))
                await _models.UpsertAsync(model with { Container = container with { PinnedImageId = id } }, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is AgentException or AgentUnreachableException or HttpRequestException or ModelBusyException or
            PlacementConflictException or PlacementValidationException || ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            // A pin that could not follow this refresh would name the build before it: clear it, so the model behaves as
            // unpinned. The next read of this refresh tries again.
            await ClearPinAsync(modelId, reference, ex.Message).ConfigureAwait(false);
        }
    }

    private async Task ClearPinAsync(string modelId, AgentOperationReference reference, string reason)
    {
        try
        {
            var model = await _models.GetAsync(modelId, CancellationToken.None).ConfigureAwait(false);
            if (model?.Container is not { PinnedImageId: not null } container || container.Image != reference.Target)
                return;
            using (ModelWriteScope.ExpectStoredPlacement(model.Placement))
                await _models.UpsertAsync(model with { Container = container with { PinnedImageId = null } }, CancellationToken.None).ConfigureAwait(false);
            MoveServiceLog.PinCleared(_logger, modelId, reason);
        }
        catch (Exception ex) when (ex is ArgumentException or ModelBusyException or PlacementConflictException)
        {
            MoveServiceLog.PinCleared(_logger, modelId, "not cleared either: " + ex.Message);
        }
    }
}
