using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;

namespace MirbadLLM.Orchestration.Benchmarking;

/// <summary>
/// Persists benchmark and tuning results as one JSON file per run:
/// <c>{DataPath}/benchmarks/{modelId}/{timestamp}.json</c> and <c>{DataPath}/tuning/{modelId}/{timestamp}.json</c>.
/// </summary>
public sealed partial class BenchmarkStore(IOptions<MirbadLLMOptions> options)
{
    public static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    private readonly string _root = options.Value.DataPath;

    /// <summary>Run id and file name for a start time: <c>yyyyMMddTHHmmssZ</c> (UTC, sorts chronologically).</summary>
    public static string NewId(DateTimeOffset startedAt) =>
        startedAt.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);

    public Task SaveBenchmarkAsync(BenchmarkRun run, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(run);
        return WriteAsync(Path.Combine(_root, "benchmarks", run.ModelId), run.Id, run, ct);
    }

    public Task SaveTuningAsync(TuningRun run, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(run);
        return WriteAsync(Path.Combine(_root, "tuning", run.ModelId), run.Id, run, ct);
    }

    /// <summary>Newest first, without the archived ones.</summary>
    public async Task<IReadOnlyList<BenchmarkRun>> ListBenchmarksAsync(string modelId, CancellationToken ct = default) =>
        [.. (await ListAllBenchmarksAsync(modelId, ct).ConfigureAwait(false)).Where(r => !r.Archived)];

    /// <summary>Newest first, without the archived ones.</summary>
    public async Task<IReadOnlyList<TuningRun>> ListTuningAsync(string modelId, CancellationToken ct = default) =>
        [.. (await ListAllTuningAsync(modelId, ct).ConfigureAwait(false)).Where(r => !r.Archived)];

    /// <summary>Newest first, archived ones included.</summary>
    public Task<IReadOnlyList<BenchmarkRun>> ListAllBenchmarksAsync(string modelId, CancellationToken ct = default) =>
        ReadAllAsync<BenchmarkRun>(Path.Combine(_root, "benchmarks", Safe(modelId)), ct);

    /// <summary>Newest first, archived ones included.</summary>
    public Task<IReadOnlyList<TuningRun>> ListAllTuningAsync(string modelId, CancellationToken ct = default) =>
        ReadAllAsync<TuningRun>(Path.Combine(_root, "tuning", Safe(modelId)), ct);

    /// <summary>
    /// Deletes one saved benchmark run of <paramref name="modelId"/> (its file: the figures, the checks and the settings
    /// measured). Returns false when there is no such run or an id is not a plain file name (nothing is touched then).
    /// The publication ledger is left as it is. Throws <see cref="IOException"/> or <see cref="UnauthorizedAccessException"/>
    /// when the file is there and cannot be deleted.
    /// </summary>
    public bool DeleteBenchmark(string modelId, string runId)
    {
        RoleGate.Demand(UserRole.Operator);
        return DeleteRun("benchmarks", modelId, runId);
    }

    /// <summary>As <see cref="DeleteBenchmark"/> for a saved tuning run (its file holds every candidate and the baseline).</summary>
    public bool DeleteTuning(string modelId, string runId)
    {
        RoleGate.Demand(UserRole.Operator);
        return DeleteRun("tuning", modelId, runId);
    }

    private bool DeleteRun(string kind, string modelId, string runId)
    {
        ArgumentNullException.ThrowIfNull(modelId);
        ArgumentNullException.ThrowIfNull(runId);
        if (!PlainName(modelId) || !PlainName(runId))
        {
            return false;
        }

        string path = Path.Combine(_root, kind, modelId, runId + ".json");
        EvidenceGate.Wait();
        try
        {
            if (!File.Exists(path))
            {
                return false;
            }

            File.Delete(path);
            return true;
        }
        finally
        {
            EvidenceGate.Release();
        }
    }

    /// <summary>A single file or folder name that stays inside its folder: no separator, no "..", no reserved character.</summary>
    private static bool PlainName(string name) =>
        name.Length > 0 && Safe(name) == name && !name.StartsWith('.') && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && name.IndexOf(':') < 0;

    /// <summary>Discover saved histories independently of the live model registry.</summary>
    public IReadOnlyList<string> ListHistoryModelIds()
    {
        var ids = new SortedSet<string>(StringComparer.Ordinal);
        foreach (string kind in new[] { "benchmarks", "tuning" })
        {
            string root = Path.Combine(_root, kind);
            if (!Directory.Exists(root))
            {
                continue;
            }

            foreach (string directory in Directory.EnumerateDirectories(root))
            {
                if (Directory.EnumerateFiles(directory, "*.json").Any())
                {
                    ids.Add(Path.GetFileName(directory));
                }
            }
        }

        return [.. ids];
    }

    /// <summary>
    /// Newest first, only the runs measured on the same hardware and runtime as <paramref name="reference"/>
    /// (<see cref="BenchmarkComparisons.Comparable"/>; runs stored before MN-112 count as the bootstrap node's). Every run
    /// when <paramref name="reference"/> is null. For ETAs and "best" lists (design §6.5 item 5).
    /// </summary>
    public async Task<IReadOnlyList<BenchmarkRun>> ListComparableBenchmarksAsync(
        string modelId, BenchmarkProvenance? reference, string bootstrapNodeId, CancellationToken ct = default) =>
        BenchmarkComparisons.ComparableWith(await ListBenchmarksAsync(modelId, ct).ConfigureAwait(false), reference, bootstrapNodeId);

    /// <summary>As <see cref="ListComparableBenchmarksAsync"/> for tuning runs.</summary>
    public async Task<IReadOnlyList<TuningRun>> ListComparableTuningAsync(
        string modelId, BenchmarkProvenance? reference, string bootstrapNodeId, CancellationToken ct = default) =>
        BenchmarkComparisons.ComparableWith(await ListTuningAsync(modelId, ct).ConfigureAwait(false), reference, bootstrapNodeId);

    /// <summary>
    /// Finds a tuning run by id alone, without knowing which model it belongs to — run ids are UTC start-time
    /// stamps, so a collision across two models' directories is not expected in practice. Used to tell "the
    /// run exists, but for a different model" (still worth a specific message) apart from "no such run" when
    /// applying a candidate by run id and index.
    /// </summary>
    public async Task<TuningRun?> FindTuningRunAsync(string runId, CancellationToken ct = default)
    {
        string tuningRoot = Path.Combine(_root, "tuning");
        if (!Directory.Exists(tuningRoot))
        {
            return null;
        }

        foreach (string modelDir in Directory.EnumerateDirectories(tuningRoot))
        {
            string path = Path.Combine(modelDir, runId + ".json");
            if (!File.Exists(path))
            {
                continue;
            }

            try
            {
                await using var stream = File.OpenRead(path);
                return await JsonSerializer.DeserializeAsync<TuningRun>(stream, JsonOptions, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
            {
                return null;
            }
        }

        return null;
    }

    /// <summary>
    /// camelCase, indented, PascalCase enums (the files' shape since before P1). Provenance (MN-112) follows its frozen
    /// contract fixture: the noise verdict camelCase (<c>quiet</c>), and empty members (null strings, an empty GPU list on
    /// a unified node) left out, so an additive block never writes noise. Reading is case-insensitive for enums, so files
    /// of every age load.
    /// </summary>
    private static JsonSerializerOptions CreateJsonOptions()
    {
        var o = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            WriteIndented = true,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { OmitEmptyProvenance } },
        };
        o.Converters.Add(new JsonStringEnumConverter<BenchmarkNoise>(JsonNamingPolicy.CamelCase));
        o.Converters.Add(new JsonStringEnumConverter());
        return o;
    }

    private static void OmitEmptyProvenance(JsonTypeInfo info)
    {
        if (info.Type != typeof(BenchmarkProvenance))
        {
            return;
        }

        foreach (var property in info.Properties)
        {
            if (property.PropertyType == typeof(string))
            {
                property.ShouldSerialize = static (_, value) => value is not null;
            }
            else if (property.PropertyType == typeof(IReadOnlyList<ProvenanceGpu>))
            {
                property.ShouldSerialize = static (_, value) => value is IReadOnlyList<ProvenanceGpu> { Count: > 0 };
            }
        }
    }

    /// <summary>Model ids are validated slugs; this only guards against a path escaping the data folder.</summary>
    private static string Safe(string modelId) =>
        modelId.Contains("..", StringComparison.Ordinal) || modelId.Contains('/', StringComparison.Ordinal) || modelId.Contains('\\', StringComparison.Ordinal)
            ? "_invalid"
            : modelId;

    private static async Task WriteAsync<T>(string directory, string id, T value, CancellationToken ct)
    {
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, id + ".json");
        string temp = path + ".tmp";
        await using (var stream = File.Create(temp))
        {
            await JsonSerializer.SerializeAsync(stream, value, JsonOptions, ct).ConfigureAwait(false);
        }

        for (int attempt = 0; ; attempt++)
        {
            try
            {
                File.Move(temp, path, overwrite: true);
                return;
            }
            catch (Exception ex) when (OperatingSystem.IsWindows() && attempt < 4 &&
                (ex is UnauthorizedAccessException || ex is IOException && (ex.HResult & 0xffff) is 5 or 32 or 33))
            {
                // Windows scanners and older readers may briefly hold the destination open without delete sharing.
                await Task.Delay(TimeSpan.FromMilliseconds(25 * (1 << attempt)), ct).ConfigureAwait(false);
            }
        }
    }

    private static async Task<IReadOnlyList<T>> ReadAllAsync<T>(string directory, CancellationToken ct)
    {
        if (!Directory.Exists(directory))
        {
            return [];
        }

        var result = new List<T>();
        foreach (string file in Directory.EnumerateFiles(directory, "*.json").OrderDescending(StringComparer.Ordinal))
        {
            try
            {
                await using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
                var item = await JsonSerializer.DeserializeAsync<T>(stream, JsonOptions, ct).ConfigureAwait(false);
                if (item is not null)
                {
                    result.Add(item);
                }
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
            {
                // A corrupt or partial file is skipped rather than hiding the whole history.
            }
        }

        return result;
    }
}
