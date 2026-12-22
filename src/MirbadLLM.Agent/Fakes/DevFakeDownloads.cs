using System.Collections.Concurrent;
using MirbadLLM.Core;
using MirbadLLM.NodeRuntime;

namespace MirbadLLM.Agent.Fakes;

/// <summary>
/// The repo listing of a fake node with <see cref="DevFakeRuntimeOptions.DownloadTime"/>: every repo is the same small
/// safetensors checkpoint (<see cref="Files"/>), so the agent's pre-flight passes without calling Hugging Face.
/// </summary>
internal sealed class DevFakeRepoInspector : IHuggingFaceRepoInspector
{
    /// <summary>A config and two weight files, about 8 GB.</summary>
    public static readonly IReadOnlyList<RepoFile> Files =
    [
        new("config.json", 1_024),
        new("model-00001-of-00002.safetensors", 4_900_000_000),
        new("model-00002-of-00002.safetensors", 3_700_000_000),
    ];

    public static long TotalBytes { get; } = Files.Sum(f => f.Bytes);

    public Task<RepoInspection> InspectAsync(string repoId, string? revision, string? token, CancellationToken ct = default) =>
        Task.FromResult(HuggingFaceRepoInspector.BuildInspection(repoId, revision, Files));
}

/// <summary>
/// The downloader of a fake node with <see cref="DevFakeRuntimeOptions.DownloadTime"/>: a download only counts bytes, at a
/// steady rate that finishes <see cref="DevFakeRepoInspector.Files"/> in that time, then writes the folder with a
/// <c>config.json</c> (the fake runtime starts any folder). Nothing is fetched; the token is never read.
/// </summary>
internal sealed class DevFakeDownloader(TimeSpan duration, string modelsRoot, TimeProvider time) : IHuggingFaceDownloader
{
    private readonly ConcurrentDictionary<string, Entry> _downloads = new(StringComparer.Ordinal);

    public Task<DownloadStatus> StartAsync(DownloadRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        string folder = string.IsNullOrWhiteSpace(request.Folder) ? request.RepoId.Replace('/', '-') : request.Folder;
        var entry = new Entry(folder, request.RepoId, request.Revision, time.GetUtcNow());
        _downloads.AddOrUpdate(folder, entry, (_, old) => Status(old).State is DownloadState.Downloading
            ? throw new InvalidOperationException($"A download into '{folder}' is already in progress.")
            : entry);
        return Task.FromResult(Status(entry));
    }

    public Task<IReadOnlyList<DownloadStatus>> ListAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<DownloadStatus>>([.. _downloads.Values.Select(Status)]);

    public Task<DownloadStatus?> GetAsync(string folder, CancellationToken ct = default) =>
        Task.FromResult(_downloads.TryGetValue(folder, out var entry) ? Status(entry) : null);

    public Task<bool> CancelAsync(string folder, CancellationToken ct = default)
    {
        if (!_downloads.TryGetValue(folder, out var entry) || Status(entry).State is not DownloadState.Downloading)
        {
            return Task.FromResult(false);
        }

        entry.Cancelled = true;
        return Task.FromResult(true);
    }

    private DownloadStatus Status(Entry entry)
    {
        long total = DevFakeRepoInspector.TotalBytes;
        double rate = total / duration.TotalSeconds;
        if (entry.Cancelled)
        {
            return new DownloadStatus(entry.Folder, entry.RepoId, entry.Revision, DownloadState.Cancelled, entry.Done, total, null, null);
        }

        double elapsed = Math.Max(0, (time.GetUtcNow() - entry.StartedAt).TotalSeconds);
        long done = (long)Math.Min(total, elapsed * rate);
        entry.Done = done;
        if (done < total)
        {
            return new DownloadStatus(entry.Folder, entry.RepoId, entry.Revision, DownloadState.Downloading, done, total, rate, null);
        }

        string path = Path.Combine(modelsRoot, entry.Folder, "config.json");
        if (!File.Exists(path))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, """{"architectures":["LlamaForCausalLM"],"model_type":"llama"}""" + "\n");
        }

        return new DownloadStatus(entry.Folder, entry.RepoId, entry.Revision, DownloadState.Completed, total, total, null, null);
    }

    private sealed class Entry(string folder, string repoId, string? revision, DateTimeOffset startedAt)
    {
        public string Folder { get; } = folder;

        public string RepoId { get; } = repoId;

        public string? Revision { get; } = revision;

        public DateTimeOffset StartedAt { get; } = startedAt;

        public long Done { get; set; }

        public bool Cancelled { get; set; }
    }
}
