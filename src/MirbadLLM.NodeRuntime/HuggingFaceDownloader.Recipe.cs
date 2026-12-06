using System.Globalization;
using System.Text.Json;
using MirbadLLM.Core;
using MirbadLLM.NodeRuntime.Downloads.Native;

namespace MirbadLLM.NodeRuntime;

public sealed partial class HuggingFaceDownloader
{
    private async Task<DownloadStatus> StartRecipeCheckpointAsync(string folder, DownloadManifest manifest, string? token, CancellationToken ct)
    {
        bool main = (manifest.RepoId, manifest.CommitSha, folder) ==
            ("Qwen/Qwen4-35B-A3B-FP8", "4d35041fcd017a5608bd83bb65388757919d029c", "Qwen4-35B-A3B-FP8");
        if (!main && (manifest.RepoId, manifest.CommitSha, folder) !=
            ("RadixArk/Qwen4-35B-A3B-Dflash2", "cb9d9b21871526620506c9a6fb4d3f5ffff1bdc7", "Qwen4-35B-A3B-Dflash2"))
            throw new DownloadRefusedException("Checkpoint does not match the pinned Mia recipe.");

        if (RepoPathRules.FindLink(Path.Combine(_storage.ModelsLocalPath, folder)) is not null ||
            manifest.Files.Any(f => f.Digest() is null))
            throw new DownloadPathException("The recipe requires an unlinked checkpoint with verifiable digests.");

        var files = JsonSerializer.Serialize(manifest.Files.Select(f => new { path = f.Path, size = f.Size, digest = f.LfsSha256 ?? f.BlobSha1 }));
        if (System.Text.Encoding.UTF8.GetByteCount(files) > 100_000)
            throw new DownloadRefusedException("The checkpoint file list exceeds the recipe helper argument limit.");

        using var reader = new StreamReader(typeof(HuggingFaceDownloader).Assembly.GetManifestResourceStream("recipe_checkpoint.py")!);
        var script = await reader.ReadToEndAsync(ct).ConfigureAwait(false);
        var env = new List<string> { "HF_HUB_DISABLE_IMPLICIT_TOKEN=1", "HF_HOME=/tmp/huggingface", "HOME=/tmp", "HF_HUB_DISABLE_XET=1" };
        if (!string.IsNullOrEmpty(token)) env.Add($"HF_TOKEN={token}");
        var labels = new Dictionary<string, string>
        {
            [LabelDownload] = "true", [LabelFolder] = folder, [LabelRepo] = manifest.RepoId,
            [LabelRevision] = manifest.CommitSha, [LabelTotalBytes] = manifest.TotalBytes.ToString(CultureInfo.InvariantCulture),
        };
        string name = $"ss-dl-{folder}";
        var job = new CreateJobContainerRequest(name, _options.VllmImage, ["python3"],
            ["-c", script, manifest.RepoId, manifest.CommitSha, files, main ? "tokenizer" : "draft"],
            labels, [$"{_options.ModelsHostPath.TrimEnd('/')}/{folder}:/snapshot"], env, _options.DockerNetwork, name, helperUser);
        await docker.EnsureNetworkAsync(_options.DockerNetwork, ct).ConfigureAwait(false);
        var container = await docker.CreateJobContainerAsync(job, ct).ConfigureAwait(false);
        try { await docker.StartContainerAsync(container, ct).ConfigureAwait(false); }
        catch
        {
            await docker.RemoveContainerAsync(container, CancellationToken.None).ConfigureAwait(false);
            throw;
        }
        return new DownloadStatus(folder, manifest.RepoId, manifest.CommitSha, DownloadState.Queued, 0, manifest.TotalBytes, null, null);
    }
}
