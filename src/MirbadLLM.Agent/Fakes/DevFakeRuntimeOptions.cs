using System.Globalization;
using MirbadLLM.Core;

namespace MirbadLLM.Agent.Fakes;

/// <summary>
/// Settings of the development fake runtime (MN-042; discrete mode MN-122), section <see cref="SectionName"/> of
/// <c>agent.json</c> (top level, next to <c>Agent</c>), or <c>--dev-fake-runtime</c> on the command line for <c>Enabled</c>:
/// <code>
/// "DevFakeRuntime": { "Enabled": true, "Memory": "unified:64", "StartDelay": "00:00:02", "TokenDelay": "00:00:00.02" }
/// "DevFakeRuntime": { "Enabled": true, "Memory": "discrete:2x16", "HostMemoryGiB": 32,
///                     "GpuUuids": [ "GPU-00000000-0000-0000-0000-00000000de00", "GPU-00000000-0000-0000-0000-00000000de01" ] }
/// </code>
/// </summary>
public sealed class DevFakeRuntimeOptions
{
    /// <summary>Configuration section.</summary>
    public const string SectionName = "DevFakeRuntime";

    /// <summary>Most fake GPUs a discrete node may have.</summary>
    public const int MaxGpus = 16;

    /// <summary>VRAM every fake GPU uses with no model on it (desktop, driver), as a real card reports.</summary>
    public const double GpuBaselineUsedGiB = 0.5;

    private const string DefaultGpuName = "Fake GPU (dev)";

    /// <summary>Runs fake models instead of containers. Refused outside the Development environment.</summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// The node's fake memory model (design §13 item 5): <c>unified:&lt;GiB&gt;</c> (the DGX: one pool, no GPU list) or
    /// <c>discrete:&lt;n&gt;x&lt;GiB&gt;</c> (a PC: <c>n</c> GPUs with their own VRAM, e.g. <c>discrete:2x16</c>; MN-122).
    /// </summary>
    public string Memory { get; set; } = "unified:64";

    /// <summary>Host RAM of a discrete fake node (the host pool of its <c>/status</c>). Ignored for unified nodes.</summary>
    public double HostMemoryGiB { get; set; } = 64;

    /// <summary>
    /// UUIDs of a discrete node's GPUs in index order, one per GPU. Null = the placeholders <see cref="PlaceholderUuid"/>
    /// (<c>GPU-00000000-0000-0000-0000-00000000de00</c>, <c>…de01</c>, …). Reordering them and restarting the agent
    /// renumbers the GPUs; replacing one is a swapped card (a placement on the old UUID then gets <c>gpu_missing</c>).
    /// </summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "CA2227:Collection properties should be read only", Justification = "Bound from configuration.")]
    public List<string>? GpuUuids { get; set; }

    /// <summary>Product name the fake <c>nvidia-smi</c> reports for every GPU of a discrete node.</summary>
    public string GpuName { get; set; } = DefaultGpuName;

    /// <summary>
    /// Native runtimes the node reports besides its container ones (the demo's <c>runtimes</c> state): <c>llamacpp</c> or
    /// <c>mlx</c> → the installed versions, the first the node default, e.g. <c>"ProcessRuntimes": { "mlx": [ "0.31.2" ] }</c>.
    /// Each is reported as a process runtime with those versions verified, plus <c>gguf.inspect</c> as a native node has, so
    /// the model editor can show these runtimes. The fake driver still launches containers only: such a model is refused
    /// when it starts.
    /// </summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "CA2227:Collection properties should be read only", Justification = "Bound from configuration.")]
    public Dictionary<string, List<string>>? ProcessRuntimes { get; set; }

    /// <summary>
    /// Size of the disk under every volume of the node (models, cache), with <see cref="DiskFreeGiB"/>; null (both) = the
    /// real disk. A free share below the agent's threshold (5 %) makes the node Degraded, as on a node whose disk is full
    /// (the demo's <c>operate</c> state).
    /// </summary>
    public double? DiskTotalGiB { get; set; }

    /// <summary>Free space of that disk, with <see cref="DiskTotalGiB"/>.</summary>
    public double? DiskFreeGiB { get; set; }

    /// <summary>
    /// A file that stands for the agent update helper's marker (the root-owned <c>/etc/mirbadllm-agent/update/helper</c> on a
    /// real node): while it exists the node offers pushed agent updates. Null = the real marker. The fake node has no helper:
    /// an update it accepts is downloaded into its spool and waits for a helper's report there.
    /// </summary>
    public string? UpdateHelperMarker { get; set; }

    /// <summary>
    /// How long a download on this node takes; null = the real downloader. When set, every download is a fake
    /// (<see cref="DevFakeDownloader"/>): nothing reaches Hugging Face, the repo is two weight files of about 8 GB, and the
    /// finished folder holds a <c>config.json</c>. The demo's <c>restoring</c> state sets hours, so a restore stays running.
    /// </summary>
    public TimeSpan? DownloadTime { get; set; }

    /// <summary>
    /// Images the fake Docker Engine lists (<see cref="NoDockerHandler"/>), each a tag and the image id it names, so the node
    /// reports them. The demo's <c>imagepin</c> state lists a model's tag on another id than the model pinned, which the
    /// master shows as "Image changed". Nothing is pulled or run: the fake engine still refuses every other call.
    /// </summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "CA2227:Collection properties should be read only", Justification = "Bound from configuration.")]
    public List<DevFakeImage>? Images { get; set; }

    /// <summary>The runtimes parsed from <see cref="ProcessRuntimes"/> by <see cref="Validate"/> (empty when none).</summary>
    public IReadOnlyList<RuntimeCapability> ProcessRuntimeCapabilities { get; private set; } = [];

    /// <summary>How long a fake model "loads" (Starting, <c>/health</c> 503) before it is Ready.</summary>
    public TimeSpan StartDelay { get; set; } = TimeSpan.FromSeconds(2);

    /// <summary>Delay between generated tokens.</summary>
    public TimeSpan TokenDelay { get; set; } = TimeSpan.FromMilliseconds(20);

    /// <summary>The memory model parsed from <see cref="Memory"/> by <see cref="Validate"/>.</summary>
    public MemoryModel MemoryModel { get; private set; } = MemoryModel.Unified;

    /// <summary>True for <c>discrete:…</c>.</summary>
    public bool IsDiscrete => MemoryModel == MemoryModel.Discrete;

    /// <summary>Total host memory: the unified pool parsed from <see cref="Memory"/>, or <see cref="HostMemoryGiB"/> when discrete.</summary>
    public double MemoryGiB { get; private set; } = 64;

    /// <summary>The discrete node's GPUs in index order (empty when unified), set by <see cref="Validate"/>.</summary>
    public IReadOnlyList<DevFakeGpu> Gpus { get; private set; } = [];

    /// <summary>Placeholder UUID of fake GPU <paramref name="index"/> (hex only, like the recorded fixtures' placeholders).</summary>
    public static string PlaceholderUuid(int index) =>
        string.Create(CultureInfo.InvariantCulture, $"GPU-00000000-0000-0000-0000-00000000de{index:x2}");

    /// <summary>Parses <see cref="Memory"/>, the GPUs and the delays; throws <see cref="ArgumentException"/> naming the problem.</summary>
    public void Validate()
    {
        if (StartDelay < TimeSpan.Zero || TokenDelay < TimeSpan.Zero)
        {
            throw new ArgumentException($"{SectionName}:StartDelay and TokenDelay must not be negative.", nameof(StartDelay));
        }

        if (DownloadTime is { } download && download <= TimeSpan.Zero)
        {
            throw new ArgumentException($"{SectionName}:DownloadTime must be above zero.", nameof(DownloadTime));
        }

        ProcessRuntimeCapabilities = ParseProcessRuntimes();
        if ((Images ?? []).Any(i => string.IsNullOrWhiteSpace(i.Ref) || i.Id?.StartsWith("sha256:", StringComparison.Ordinal) != true))
        {
            throw Invalid($"{SectionName}:Images: each image needs a Ref (a tag) and an Id that starts with sha256:.", nameof(Images));
        }

        if (DiskTotalGiB.HasValue != DiskFreeGiB.HasValue || DiskTotalGiB is not (null or (> 0 and <= 1048576))
            || DiskFreeGiB is not (null or >= 0) || DiskFreeGiB > DiskTotalGiB)
        {
            throw Invalid($"{SectionName}:DiskTotalGiB and DiskFreeGiB go together: a size above 0 (at most 1048576) and the free space, 0 to that size.", nameof(DiskTotalGiB));
        }

        string memory = (Memory ?? "").Trim();
        int colon = memory.IndexOf(':', StringComparison.Ordinal);
        string model = colon < 0 ? memory : memory[..colon];
        string size = colon < 0 ? "" : memory[(colon + 1)..];
        if (string.Equals(model, "discrete", StringComparison.OrdinalIgnoreCase))
        {
            ValidateDiscrete(size);
            return;
        }

        if (!string.Equals(model, "unified", StringComparison.OrdinalIgnoreCase) || !TryGiB(size, out double gib))
        {
            throw new ArgumentException(
                $"{SectionName}:Memory '{Memory}' is not unified:<GiB> or discrete:<n>x<GiB> (e.g. unified:64, discrete:2x16).", nameof(Memory));
        }

        if (GpuUuids is { Count: > 0 })
        {
            throw new ArgumentException(
                $"{SectionName}:GpuUuids is for discrete nodes; a unified node ({Memory}) has no GPU list.", nameof(GpuUuids));
        }

        MemoryModel = MemoryModel.Unified;
        MemoryGiB = gib;
        Gpus = [];
    }

    private void ValidateDiscrete(string size)
    {
        int x = size.IndexOfAny(['x', 'X']);
        if (x <= 0
            || !int.TryParse(size[..x], NumberStyles.None, CultureInfo.InvariantCulture, out int count) || count is < 1 or > MaxGpus
            || !TryGiB(size[(x + 1)..], out double perGpu) || perGpu > 1024)
        {
            throw Invalid(
                $"{SectionName}:Memory '{Memory}' is not discrete:<n>x<GiB> with 1–{MaxGpus} GPUs of at most 1024 GiB (e.g. discrete:2x16).",
                nameof(Memory));
        }

        if (HostMemoryGiB is not (> 0 and <= 4096))
        {
            throw Invalid(
                $"{SectionName}:HostMemoryGiB must be above 0 and at most 4096 (it is {HostMemoryGiB.ToString(CultureInfo.InvariantCulture)}).",
                nameof(HostMemoryGiB));
        }

        List<string> uuids = GpuUuids is { Count: > 0 } configured
            ? [.. configured.Select(u => (u ?? "").Trim())]
            : [.. Enumerable.Range(0, count).Select(PlaceholderUuid)];
        if (uuids.Count != count)
        {
            throw Invalid(
                $"{SectionName}:GpuUuids lists {uuids.Count} UUID(s) for {count} GPU(s) ({Memory}); list one per GPU.", nameof(GpuUuids));
        }

        if (uuids.FirstOrDefault(u => !u.StartsWith("GPU-", StringComparison.Ordinal) || u.Length < 8 || u.Contains(',', StringComparison.Ordinal)) is { } bad)
        {
            throw Invalid($"{SectionName}:GpuUuids: '{bad}' is not a GPU UUID (GPU-…, no commas).", nameof(GpuUuids));
        }

        if (uuids.GroupBy(u => u, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1) is { } duplicate)
        {
            throw Invalid($"{SectionName}:GpuUuids lists {duplicate.Key} more than once.", nameof(GpuUuids));
        }

        string name = string.IsNullOrWhiteSpace(GpuName) ? DefaultGpuName : GpuName.Trim();
        if (name.Contains(',', StringComparison.Ordinal))
        {
            throw Invalid($"{SectionName}:GpuName '{GpuName}' must not contain commas (nvidia-smi prints CSV).", nameof(GpuName));
        }

        MemoryModel = MemoryModel.Discrete;
        MemoryGiB = HostMemoryGiB;
        Gpus = [.. uuids.Select((uuid, index) => new DevFakeGpu(index, uuid, name, perGpu))];
    }

    private List<RuntimeCapability> ParseProcessRuntimes()
    {
        var runtimes = new List<RuntimeCapability>();
        foreach (var (name, versions) in ProcessRuntimes ?? [])
        {
            RuntimeKind kind = name.Trim().ToLowerInvariant() switch
            {
                "llamacpp" => RuntimeKind.LlamaCpp,
                "mlx" => RuntimeKind.Mlx,
                _ => throw Invalid($"{SectionName}:ProcessRuntimes: '{name}' is not llamacpp or mlx.", nameof(ProcessRuntimes)),
            };
            List<string> list = [.. (versions ?? []).Select(v => (v ?? "").Trim())];
            if (list.Count == 0 || list.Exists(v => v.Length == 0) || list.Distinct(StringComparer.Ordinal).Count() != list.Count)
            {
                throw Invalid($"{SectionName}:ProcessRuntimes:{name} must list one or more different versions.", nameof(ProcessRuntimes));
            }

            runtimes.Add(new RuntimeCapability
            {
                Kind = kind,
                Delivery = LaunchDelivery.Process,
                Available = true,
                Versions = [.. list.Select((v, i) => new RuntimeVersion(v, null, Verified: true, Default: i == 0))],
            });
        }

        return runtimes;
    }

    private static ArgumentException Invalid(string message, string paramName) => new(message, paramName);

    private static bool TryGiB(string text, out double gib) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out gib) && gib is > 0 and <= 4096;
}

/// <summary>One GPU of a discrete fake node (MN-122).</summary>
/// <param name="Index">Its index: its position in <see cref="DevFakeRuntimeOptions.GpuUuids"/>.</param>
/// <param name="Uuid">Its UUID, the identity a placement stores (design §5.1).</param>
/// <param name="Name">Product name.</param>
/// <param name="TotalGiB">VRAM total.</param>
public sealed record DevFakeGpu(int Index, string Uuid, string Name, double TotalGiB);

/// <summary>An image the fake Docker Engine lists (<see cref="DevFakeRuntimeOptions.Images"/>).</summary>
public sealed class DevFakeImage
{
    /// <summary>The tag, e.g. <c>lmsysorg/sglang:v0.5.4</c>.</summary>
    public string Ref { get; set; } = "";

    /// <summary>The image id it names, <c>sha256:…</c>.</summary>
    public string Id { get; set; } = "";
}
