using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;
using MirbadLLM.Orchestration.Agents;
using MirbadLLM.Orchestration.Multinode;

namespace MirbadLLM.Orchestration;

/// <summary>Durable, node-local cleanup for operator-initiated model deletions.</summary>
public sealed partial class ModelArtifactCleanup(
    IModelRegistry registry, INodeRegistry nodes, INodeStatusCache status, IAgentClientFactory clients,
    AgentOperationRunner operations, RemoteModelFolders folders, IOptions<MirbadLLMOptions> options,
    ILogger<ModelArtifactCleanup> logger, TimeProvider? time = null) : BackgroundService
{
    /// <summary>When an artifact its node keeps is asked for again although nothing the master sees was released.</summary>
    internal static readonly TimeSpan InUseRecheck = TimeSpan.FromDays(1);

    private readonly string _queue = Path.Combine(options.Value.DataPath, "model-artifact-cleanup");
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    // Artifacts a node refused to delete as in use, with what was on the node then. Only the queue's loop touches it.
    // shortcut: kept in memory, so a master restart asks once more per artifact; store it in the ticket if that ever matters.
    private readonly Dictionary<(string NodeId, string Artifact), (HashSet<string> Holders, DateTimeOffset RetryAt)> _inUse = [];

    private sealed record Ticket(string ModelId, string NodeId, string NodeUid, string[] Folders, string[] Images);

    public Task<bool> DeleteModelAsync(string modelId, CancellationToken ct = default)
    {
        RoleGate.Demand(UserRole.Operator);
        return registry is JsonModelRegistry json ? json.DeleteAsync(modelId, EnqueueAsync, ct) : registry.DeleteAsync(modelId, ct);
    }

    private async Task EnqueueAsync(ModelDefinition model, CancellationToken ct)
    {
        if (model.Placement is not { } placement) return;
        if (status.GetNode(placement.NodeId)?.Runtimes.Any(instance => instance.ModelId == model.Id &&
            instance.State is ModelState.Ready or ModelState.Starting or ModelState.Stopping) == true)
            throw new ModelBusyException($"Stop '{model.ServedName}' before deleting it.");

        var node = await nodes.GetAsync(placement.NodeId, ct).ConfigureAwait(false);
        if (node is null) return;

        var paths = RemoteModelFolders.CheckpointPaths(model)
            .Select(RemoteModelFolders.TopFolder).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var images = Array.Empty<string>();
        if (LaunchSpecBuilder.ImageToPull(model, node, options.Value) is { } image)
        {
            var inventory = node.LastCapabilities?.Images ?? [];
            images = ImageIds(image.Image, image.Digest, inventory).ToArray();
            if (images.Length == 0 && node.Approved && !node.Revoked && status.GetNode(node.Id)?.IsServing == true)
            {
                using var query = CancellationTokenSource.CreateLinkedTokenSource(ct);
                query.CancelAfter(TimeSpan.FromSeconds(5));
                try
                {
                    inventory = await clients.GetClient(node.Id).ListImagesAsync(query.Token).ConfigureAwait(false);
                    images = ImageIds(image.Image, image.Digest, inventory).ToArray();
                }
                catch (Exception ex) when (ex is AgentException or AgentUnreachableException or KeyNotFoundException ||
                    ex is OperationCanceledException && !ct.IsCancellationRequested)
                {
                    ImageInventoryUnavailable(logger, ex, node.Id);
                }
            }

            // A mutable tag can be retargeted while the node is offline. Only retain an immutable identity.
            if (images.Length == 0 && (image.Digest is { } || image.Image.Contains("@sha256:", StringComparison.Ordinal)))
                images = [image.Digest ?? image.Image[(image.Image.LastIndexOf('@') + 1)..]];
        }
        if (paths.Length == 0 && images.Length == 0) return;

        Directory.CreateDirectory(_queue);
        await SaveAsync(Path.Combine(_queue, $"{Guid.NewGuid():N}.json"), new Ticket(model.Id, node.Id, node.Uid, paths, images), ct)
            .ConfigureAwait(false);
    }

    private static async Task SaveAsync(string path, Ticket ticket, CancellationToken ct)
    {
        string staged = path + ".tmp";
        try
        {
            await File.WriteAllTextAsync(staged, JsonSerializer.Serialize(ticket), ct).ConfigureAwait(false);
            File.Move(staged, path, overwrite: true);
        }
        finally { File.Delete(staged); }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
        do { await ProcessQueueAsync(stoppingToken).ConfigureAwait(false); }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    internal async Task ProcessQueueAsync(CancellationToken ct)
    {
        if (registry is not JsonModelRegistry json || !Directory.Exists(_queue)) return;
        foreach (var path in Directory.EnumerateFiles(_queue, "*.json"))
        {
            try
            {
                var ticket = JsonSerializer.Deserialize<Ticket>(await File.ReadAllTextAsync(path, ct).ConfigureAwait(false));
                if (ticket is null) continue;
                var node = await nodes.GetAsync(ticket.NodeId, ct).ConfigureAwait(false);
                if (node is null || node.Uid != ticket.NodeUid || !node.Approved || node.Revoked ||
                    status.GetNode(node.Id)?.IsServing != true) continue;

                await json.WithArtifactReferencesAsync(async models =>
                {
                    // A failed or interrupted registry write leaves the original model in place.
                    if (models.Any(m => m.Id == ticket.ModelId) ||
                        await ReclaimAsync(path, ticket, node, models, ct).ConfigureAwait(false))
                        File.Delete(path);
                }, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                CleanupDeferred(logger, ex, Path.GetFileName(path));
            }
        }
    }

    private async Task<bool> ReclaimAsync(string path, Ticket ticket, NodeRecord node, IReadOnlyList<ModelDefinition> models, CancellationToken ct)
    {
        bool complete = true;
        var runtimes = (status.GetNode(node.Id)?.Runtimes ?? []).Select(r => $"runtime {r.ModelId} {r.InstanceId}").ToHashSet(StringComparer.Ordinal);
        foreach (var folder in ticket.Folders)
        {
            if (models.Any(m => RemoteModelFolders.References(m, node.Id, folder)))
            {
                complete = false;
                continue;
            }
            try
            {
                if (!await DeleteUnlessInUseAsync(node.Id, folder, runtimes,
                        () => folders.DeleteUnreferencedAsync(node.Id, folder, folder, ct)).ConfigureAwait(false))
                {
                    complete = false;
                    continue;
                }
            }
            catch (KeyNotFoundException) { } // Already removed by a previous attempt.

            // Done with this folder while an image may keep the ticket open: a later folder of that name is not this model's.
            ticket = ticket with { Folders = [.. ticket.Folders.Where(f => f != folder)] };
            await SaveAsync(path, ticket, ct).ConfigureAwait(false);
        }

        if (ticket.Images.Length == 0) return complete;
        if (node.LastCapabilities?.Features.Contains(AgentFeatures.ModelImageDelete, StringComparer.Ordinal) != true)
            return false;

        var client = clients.GetClient(node.Id);
        var inventory = await client.ListImagesAsync(ct).ConfigureAwait(false);
        var retained = models.Where(m => m.Placement is null || m.Placement.NodeId == node.Id)
            .Select(m => LaunchSpecBuilder.ImageToPull(m, node, options.Value)).OfType<(string Image, string? Digest)>()
            .SelectMany(image => ImageIds(image.Image, image.Digest, inventory)).ToHashSet(StringComparer.Ordinal);
        // Another tag or a child image keeps an image too.
        var holders = runtimes.Concat(inventory.Select(i => $"image {i.Ref} {i.Id}")).ToHashSet(StringComparer.Ordinal);
        foreach (var id in inventory.Where(i => ticket.Images.Contains(i.Id, StringComparer.Ordinal) ||
                                                ticket.Images.Contains(i.Digest, StringComparer.Ordinal))
                     .Select(i => i.Id).OfType<string>().Distinct(StringComparer.Ordinal))
        {
            if (retained.Contains(id))
            {
                complete = false;
                continue;
            }
            complete &= await DeleteUnlessInUseAsync(node.Id, id, holders, () =>
            {
                var envelope = operations.CreateEnvelope();
                var request = new ImageDeleteRequest
                {
                    ImageId = id, OperationId = envelope.OperationId, IssuedAt = envelope.IssuedAt, ExpiresAt = envelope.ExpiresAt,
                };
                return operations.SubmitAsync(node.Id, AgentRoutes.ImageDelete, id, request,
                    (agent, body, token) => agent.DeleteImageAsync(body, token), owner: null, ct);
            }).ConfigureAwait(false);
        }
        return complete;
    }

    /// <summary>
    /// False when the node keeps the artifact because it is in use. It is not asked again until something that was on the
    /// node then (<paramref name="holders"/>) is gone, or <see cref="InUseRecheck"/> passed: the master does not see every user.
    /// </summary>
    private async Task<bool> DeleteUnlessInUseAsync(string nodeId, string artifact, HashSet<string> holders, Func<Task<OperationStatus>> delete)
    {
        var key = (nodeId, artifact);
        if (_inUse.TryGetValue(key, out var kept) && _time.GetUtcNow() < kept.RetryAt && kept.Holders.IsSubsetOf(holders)) return false;
        try
        {
            CheckOperation(await delete().ConfigureAwait(false));
        }
        catch (Exception ex) when ((ex as AgentException ?? ex.InnerException as AgentException)?.Code == ErrorCodes.InUse)
        {
            _inUse[key] = (holders, _time.GetUtcNow() + InUseRecheck);
            ArtifactInUse(logger, artifact, nodeId);
            return false;
        }
        _inUse.Remove(key);
        return true;
    }

    private static void CheckOperation(OperationStatus operation)
    {
        if (operation.State != OperationState.Succeeded)
            throw new InvalidOperationException(operation.Error?.Message ?? $"Cleanup is {operation.State}.");
    }

    internal static IEnumerable<string> ImageIds(string reference, string? digest, IReadOnlyList<ImageInfo> inventory)
    {
        int pin = reference.LastIndexOf('@');
        if (pin >= 0)
        {
            digest ??= reference[(pin + 1)..];
            reference = reference[..pin];
        }
        return inventory.Where(i => i.Id is not null && (i.Id == reference ||
                (digest is not null ? i.Digest == digest || i.Id == digest : Normalize(i.Ref) == Normalize(reference))))
            .Select(i => i.Id!).Distinct(StringComparer.Ordinal);
    }

    private static string Normalize(string reference)
    {
        foreach (string prefix in new[] { "docker.io/library/", "docker.io/", "library/" })
            if (reference.StartsWith(prefix, StringComparison.Ordinal)) { reference = reference[prefix.Length..]; break; }
        return reference.LastIndexOf(':') > reference.LastIndexOf('/') ? reference : reference + ":latest";
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not read the image inventory on {Node}. Cleanup requires a known image identity.")]
    private static partial void ImageInventoryUnavailable(ILogger logger, Exception exception, string node);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Artifact} on {Node} is still in use. Cleanup asks again when a runtime or image there is gone, or in a day.")]
    private static partial void ArtifactInUse(ILogger logger, string artifact, string node);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Model artifact cleanup {Ticket} will be retried.")]
    private static partial void CleanupDeferred(ILogger logger, Exception exception, string ticket);
}
