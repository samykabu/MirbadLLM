using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;

namespace MirbadLLM.Orchestration.Multinode;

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
                await downloads.ConfigureAwait(false), live.Memory?.HostAvailableGiB);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested &&
            ex is AgentException or AgentUnreachableException or OperationCanceledException or HttpRequestException)
        {
            return new(recipe.Id, nodeId, [new("Inventory", "Unknown", "The target inventory could not be read. Retry the check.", true)]);
        }
    }

    internal static RecipePreview CompareRecipe(InstallRecipe recipe, ModelDefinition model, string nodeId, NodeCapabilities caps,
        IReadOnlyList<ModelFolderEntry> folders, IReadOnlyList<NodeDownloadStatus> downloads, double? availableGiB)
    {
        var items = new List<RecipeRequirement>();
        if (model.Runtime != recipe.Model.Runtime || model.Speculative?.Method != recipe.Model.Speculative?.Method ||
            model.Speculative?.DraftModel != recipe.Model.Speculative?.DraftModel || model.ModelPath != recipe.Model.ModelPath ||
            recipe.Model.Sources.Any(required => !model.Sources.Any(s => s.Folder == required.Folder &&
                s.RepoId == required.RepoId && s.Revision == required.Revision &&
                (s.AllowPatterns ?? []).SequenceEqual(required.AllowPatterns ?? [], StringComparer.Ordinal))))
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

        if (model.Container is { } container)
        {
            bool present = HasImage(caps.Images, container.Image, container.ImageDigest);
            bool supported = caps.Features.Contains(AgentFeatures.MiaQwen4Build) &&
                container.Image == recipe.LocalImage && !caps.Features.Contains(AgentFeatures.ImagesDigestPinned);
            items.Add(new("Engine image", !supported ? "Unsupported" : present ? "Verify upstream image" : "Build on target",
                supported ? $"{container.Image} from {recipe.Source}, using {recipe.BuildScript}." :
                $"The target needs the upstream recipe builder and must permit {recipe.LocalImage}.", !supported));
        }

        long missingBytes = 0;
        foreach (var source in model.Sources)
        {
            var folder = folders.FirstOrDefault(f => f.Folder == source.Folder);
            var download = downloads.FirstOrDefault(d => d.Folder == source.Folder);
            string state = folder is null ? "Download required" : folder.Partial || !folder.HasConfig ? "Incomplete" : "Verify on target";
            if (folder is { Partial: false, HasConfig: true } && download is { State: DownloadState.Completed } &&
                source.RepoId == download.RepoId && source.Revision == download.Revision) state = "Downloaded";
            if (recipe.DownloadBytes.TryGetValue(source.Folder, out long bytes))
                missingBytes += Math.Max(0, bytes - (folder?.SizeBytes ?? 0));
            items.Add(new(source.Folder, state, $"{source.RepoId} @ {source.Revision}"));
        }

        var root = caps.ModelRoots.FirstOrDefault(r => r.Name == "models");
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
    public async Task<OwnershipRecord> InstallRecipeAsync(string recipeId, string nodeId, MoveCaller caller, CancellationToken ct = default)
    {
        var recipe = InstallRecipe.Find(recipeId);
        var model = ResolveInstallModel(recipe);
        RequireRecipeTarget(await PreviewRecipeAsync(recipe, model, nodeId, ct).ConfigureAwait(false));
        var stored = await _models.GetAsync(model.Id, ct).ConfigureAwait(false);
        if (stored is null)
        {
            using var create = ModelWriteScope.ExpectNewModel();
            await _models.UpsertAsync(model, ct).ConfigureAwait(false);
        }
        else if (stored.InstallRecipeId != recipeId || stored.Placement is not null)
        {
            throw new MoveRefusedException($"Model '{model.Id}' already exists. Open its settings to manage its placement.");
        }
        return await StartMoveAsync(model.Id, new ModelMoveRequest { TargetNodeId = nodeId }, caller, ct).ConfigureAwait(false);
    }
}
