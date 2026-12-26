using System.Text.Json;
using System.Text.RegularExpressions;
using MirbadLLM.Orchestration.Benchmarking;

namespace MirbadLLM.Orchestration.Recovery;

/// <summary>A file from the private scenario store, included only in encrypted backups.</summary>
public sealed record ScenarioHistoryFile(string Path, JsonElement? Content);

internal static partial class ScenarioHistoryFiles
{
    public const long MaxBytes = (BackupService.MaxFileBytes - 1024 * 1024) * 3 / 4;
    private const int MaxFiles = 20_000;
    private static readonly string[] Directories = ["scenario-inputs", "scenario-revisions", "scenario-executions", "scenario-reviews", "scenario-archive", "scenario-suites"];

    [GeneratedRegex(@"\A(?:scenario-(?:inputs|revisions|executions|suites)/[a-f0-9]{32}\.json|scenario-archive/[a-f0-9]{32}|scenario-reviews/[a-f0-9]{32}/[0-9]{1,10}/[0-9]{1,10}/[a-f0-9]{32}\.json)\z", RegexOptions.CultureInvariant)]
    private static partial Regex ValidPath();

    public static bool IsScenarioFile(string relative) => ValidPath().IsMatch(relative.Replace(Path.DirectorySeparatorChar, '/'));

    public static int RestoreOrder(string relative) =>
        Array.IndexOf(Directories, relative.Split('/', Path.DirectorySeparatorChar)[0]);

    public static async Task<(IReadOnlyList<ScenarioHistoryFile> Files, int Omitted, int Active)> ExportAsync(
        string root, long budget, CancellationToken ct)
    {
        var candidates = new Dictionary<string, FileInfo>(StringComparer.Ordinal);
        int inaccessibleDirectories = 0;
        foreach (var directory in Directories)
        {
            string path = Path.Combine(root, directory);
            try
            {
                RequireOrdinary(path);
                if (!Directory.Exists(path)) continue;
                foreach (var file in Enumerate(path, directory == "scenario-reviews" ? 3 : 0))
                {
                    ct.ThrowIfCancellationRequested();
                    string relative = Path.GetRelativePath(root, file.FullName).Replace(Path.DirectorySeparatorChar, '/');
                    if (IsScenarioFile(relative)) candidates.Add(relative, file);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or BackupFormatException)
            {
                inaccessibleDirectories++;
            }
        }

        var selected = new Dictionary<string, ScenarioHistoryFile>(StringComparer.Ordinal);
        var active = new HashSet<string>(StringComparer.Ordinal);
        var scenarioIds = new HashSet<Guid>();
        long remaining = Math.Min(budget, MaxBytes);
        foreach (var (path, _) in candidates.Where(pair => Execution(pair.Key)).OrderByDescending(pair => pair.Value.LastWriteTimeUtc))
        {
            if (await ReadAsync(path, remaining).ConfigureAwait(false) is not { } entry) continue;
            var run = entry.File.Content!.Value.Deserialize<ScenarioExecution>(BenchmarkStore.JsonOptions)!;
            await AddScenarioAsync(run.Scenario.Revision, entry, run.Scenario.Inputs).ConfigureAwait(false);
        }
        foreach (string path in candidates.Keys)
        {
            if (path.StartsWith("scenario-revisions/", StringComparison.Ordinal))
                await AddScenarioAsync(Guid.ParseExact(Path.GetFileNameWithoutExtension(path), "N")).ConfigureAwait(false);
        }
        foreach (string path in candidates.Keys)
        {
            if (path.StartsWith("scenario-suites/", StringComparison.Ordinal))
            {
                if (await ReadAsync(path, remaining).ConfigureAwait(false) is { } suiteEntry &&
                    suiteEntry.File.Content!.Value.Deserialize<ScenarioSuite>(BenchmarkStore.JsonOptions) is { } suite &&
                    suite.Revisions.All(id => selected.ContainsKey($"scenario-revisions/{id:N}.json")))
                    Add([suiteEntry]);
                continue;
            }
            if (!path.StartsWith("scenario-reviews/", StringComparison.Ordinal) &&
                !path.StartsWith("scenario-archive/", StringComparison.Ordinal)) continue;
            if (await ReadAsync(path, remaining).ConfigureAwait(false) is not { } entry) continue;
            if (entry.File.Content is { } content)
            {
                var ballot = content.Deserialize<ReviewBallot>(BenchmarkStore.JsonOptions)!;
                if (!selected.ContainsKey($"scenario-executions/{ballot.Run:N}.json") ||
                    ballot.Opponent is { } opponent && !selected.ContainsKey($"scenario-executions/{opponent:N}.json")) continue;
            }
            // A deleted built-in scenario has only its mark; without it the restored controller would install it again.
            else if (Guid.ParseExact(Path.GetFileName(path), "N") is var archived && !scenarioIds.Contains(archived) && ScenarioCatalog.Find(archived) is null) continue;
            Add([entry]);
        }
        return (selected.Values.ToArray(), candidates.Count - selected.Count - active.Count + inaccessibleDirectories, active.Count);

        async Task AddScenarioAsync(Guid id, (ScenarioHistoryFile File, long Bytes)? run = null, IReadOnlyList<ScenarioInput>? runInputs = null)
        {
            string path = $"scenario-revisions/{id:N}.json";
            if (selected.ContainsKey(path))
            {
                if (run is { } savedRun && (runInputs ?? []).All(input => selected.ContainsKey($"scenario-inputs/{input.Id:N}.json"))) Add([savedRun]);
                return;
            }
            long available = remaining - (run?.Bytes ?? 0);
            if (await ReadAsync(path, available).ConfigureAwait(false) is not { } revision) return;
            available -= revision.Bytes;
            var scenario = revision.File.Content!.Value.Deserialize<ScenarioRevision>(BenchmarkStore.JsonOptions)!;
            var group = new List<(ScenarioHistoryFile File, long Bytes)>();
            foreach (var input in (scenario.Inputs ?? []).Concat(runInputs ?? []).DistinctBy(input => input.Id))
            {
                string inputPath = $"scenario-inputs/{input.Id:N}.json";
                if (selected.ContainsKey(inputPath)) continue;
                if (await ReadAsync(inputPath, available).ConfigureAwait(false) is not { } file) return;
                available -= file.Bytes;
                group.Add(file);
            }
            group.Add(revision);
            if (run is { } execution) group.Add(execution);
            if (Add(group)) scenarioIds.Add(scenario.Id);
        }

        bool Add(IReadOnlyList<(ScenarioHistoryFile File, long Bytes)> group)
        {
            long bytes = group.Sum(entry => entry.Bytes);
            if (bytes > remaining || selected.Count + group.Count > MaxFiles) return false;
            foreach (var entry in group) selected.Add(entry.File.Path, entry.File);
            remaining -= bytes;
            return true;
        }

        async Task<(ScenarioHistoryFile File, long Bytes)?> ReadAsync(string relative, long available)
        {
            ct.ThrowIfCancellationRequested();
            const int overhead = 256;
            if (available < overhead || !candidates.TryGetValue(relative, out var file)) return null;
            try
            {
                RequireOrdinary(file.FullName);
                if (relative.StartsWith("scenario-archive/", StringComparison.Ordinal))
                    return (new ScenarioHistoryFile(relative, null), overhead);
                await using var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete, bufferSize: 4096, useAsync: true);
                if (stream.Length > available - overhead) return null;
                var bytes = new byte[stream.Length];
                await stream.ReadExactlyAsync(bytes, ct).ConfigureAwait(false);
                if (stream.ReadByte() != -1) return null;
                using var doc = JsonDocument.Parse(bytes);
                if (Execution(relative) && IsActive(doc.RootElement))
                {
                    active.Add(relative);
                    return null;
                }
                var entry = new ScenarioHistoryFile(relative, doc.RootElement.Clone());
                ValidateRecord(entry);
                return (entry, overhead + bytes.LongLength);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or BackupFormatException or JsonException)
            {
                return null;
            }
        }
    }

    private static IEnumerable<FileInfo> Enumerate(string directory, int depth)
    {
        RequireOrdinary(directory);
        foreach (var file in new DirectoryInfo(directory).EnumerateFiles())
            yield return file;
        if (depth == 0) yield break;
        foreach (string child in Directory.EnumerateDirectories(directory))
            foreach (var file in Enumerate(child, depth - 1))
                yield return file;
    }

    private static bool Execution(string path) => path.StartsWith("scenario-executions/", StringComparison.Ordinal);

    private static bool IsActive(JsonElement data) =>
        data.ValueKind == JsonValueKind.Object &&
        (data.TryGetProperty("restorePending", out var pending) && pending.ValueKind == JsonValueKind.True ||
         data.TryGetProperty("status", out var status) && status.ValueKind == JsonValueKind.String && status.GetString() is "Running" or "Restore required");

    public static void Validate(IReadOnlyList<ScenarioHistoryFile> files)
    {
        if (files.Count > MaxFiles) throw new BackupFormatException("There are too many scenario history files.");
        var paths = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in files)
        {
            if (file?.Path is null || !paths.Add(file.Path))
                throw new BackupFormatException("Duplicate or missing scenario history path.");
            ValidateRecord(file);
        }
    }

    private static void ValidateRecord(ScenarioHistoryFile file)
    {
        if (!ValidPath().IsMatch(file.Path)) throw new BackupFormatException("Invalid scenario history path.");
        if (file.Path.StartsWith("scenario-archive/", StringComparison.Ordinal) && file.Content is null) return;
        if (file.Content is not { ValueKind: JsonValueKind.Object } data)
            throw new BackupFormatException("Invalid scenario history record.");

        Guid id = Guid.ParseExact(Path.GetFileNameWithoutExtension(file.Path), "N");
        bool valid = file.Path.Split('/')[0] switch
        {
            "scenario-inputs" => data.Deserialize<ScenarioInputData>(BenchmarkStore.JsonOptions) is { Original.Length: > 0, Prepared: not null },
            "scenario-suites" => data.Deserialize<ScenarioSuite>(BenchmarkStore.JsonOptions) is { IsValid: true } suite && suite.Id == id,
            "scenario-revisions" => ValidRevision(data.Deserialize<ScenarioRevision>(BenchmarkStore.JsonOptions), id),
            "scenario-executions" => !IsActive(data) && data.Deserialize<ScenarioExecution>(BenchmarkStore.JsonOptions) is
                { Model: not null, Trials: not null, FinishedAt: not null, RestorePending: false } run && run.Id == id &&
                run.Status is ("Completed" or "Failed" or "Partial" or "Cancelled" or "Skipped" or "Interrupted") &&
                run.Scenario is { } scenario && ValidRevision(scenario, scenario.Revision) && run.Trials.All(trial => trial is not null),
            "scenario-reviews" => data.Deserialize<ReviewBallot>(BenchmarkStore.JsonOptions) is { Scores: not null, Reviewer: not null, Comment: not null } ballot &&
                ballot.Id == id && ballot.Scores.Length <= 8,
            _ => false,
        };
        if (!valid) throw new BackupFormatException("Invalid or unfinished scenario history record.");
    }

    private static bool ValidRevision(ScenarioRevision? scenario, Guid revision) =>
        scenario is { Title: not null, Description: not null, Prompt: not null } && scenario.Revision == revision &&
        (scenario.Inputs is null || scenario.Inputs.All(input => input is not null)) &&
        (scenario.Rubric is null || scenario.Rubric.All(criterion => criterion is not null));

    public static async Task<int> ImportAsync(string root, IReadOnlyList<ScenarioHistoryFile> files, CancellationToken ct)
    {
        Validate(files);
        var targets = files.OrderBy(entry => RestoreOrder(entry.Path))
            .Select(entry => (Entry: entry, Path: CheckedTarget(root, entry.Path))).ToArray();
        int written = 0;
        foreach (var (entry, path) in targets)
        {
            ct.ThrowIfCancellationRequested();
            if (File.Exists(path)) continue;
            string folder = Path.GetDirectoryName(path)!;
            CreatePrivateFolder(folder);
            string temporary = Path.Combine(folder, Path.GetRandomFileName());
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Options = FileOptions.Asynchronous };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            var stream = new FileStream(temporary, options);
            try
            {
                await using (stream.ConfigureAwait(false))
                    if (entry.Content is { } content) await JsonSerializer.SerializeAsync(stream, content, cancellationToken: ct).ConfigureAwait(false);
                if (MoveMissing(temporary, path)) written++;
            }
            finally { File.Delete(temporary); }
        }
        return written;
    }

    public static string CheckedTarget(string root, string relative)
    {
        if (!IsScenarioFile(relative)) throw new BackupFormatException("Invalid scenario history path.");
        root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        string path = Path.Combine(root, relative);
        for (string? current = Path.GetDirectoryName(path); current is not null && current.Length > root.Length; current = Path.GetDirectoryName(current))
        {
            RequireOrdinary(current);
            if (File.Exists(current)) throw new BackupFormatException("The scenario history folder is blocked by a file.");
        }
        RequireOrdinary(path);
        if (Directory.Exists(path)) throw new BackupFormatException("The scenario history file is blocked by a directory.");
        return path;
    }

    public static void CreatePrivateFolder(string path)
    {
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(path);
        else Directory.CreateDirectory(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    public static bool MoveMissing(string source, string destination)
    {
        try { File.Move(source, destination); return true; }
        catch (IOException) when (File.Exists(destination)) { return false; }
    }

    private static void RequireOrdinary(string path)
    {
        FileAttributes attributes;
        try { attributes = File.GetAttributes(path); }
        catch (FileNotFoundException) { return; }
        catch (DirectoryNotFoundException) { return; }
        if (attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new BackupFormatException("A scenario history path is a symbolic link.");
    }
}
