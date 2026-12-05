using System.Text.Json;
using System.Text.RegularExpressions;
using MirbadLLM.Orchestration.Benchmarking;

namespace MirbadLLM.Orchestration.Recovery;

/// <summary>A file from the private scenario store, included only in encrypted backups.</summary>
public sealed record ScenarioHistoryFile(string Path, JsonElement? Content);

internal static partial class ScenarioHistoryFiles
{
    private const long MaxBytes = BackupService.MaxFileBytes * 3 / 4;
    private const int MaxFiles = 20_000;
    private static readonly string[] Directories = ["scenario-archive", "scenario-reviews", "scenario-executions", "scenario-revisions", "scenario-inputs"];

    [GeneratedRegex(@"\A(?:scenario-(?:inputs|revisions|executions)/[a-f0-9]{32}\.json|scenario-archive/[a-f0-9]{32}|scenario-reviews/[a-f0-9]{32}/[0-9]{1,10}/[0-9]{1,10}/[a-f0-9]{32}\.json)\z", RegexOptions.CultureInvariant)]
    private static partial Regex ValidPath();

    public static bool IsScenarioFile(string relative) => ValidPath().IsMatch(relative.Replace(Path.DirectorySeparatorChar, '/'));

    public static async Task<(IReadOnlyList<ScenarioHistoryFile>? Files, int Active)> ExportAsync(string root, CancellationToken ct)
    {
        var files = new List<ScenarioHistoryFile>();
        long remaining = MaxBytes;
        int active = 0;
        foreach (var directory in Directories)
        {
            string path = Path.Combine(root, directory);
            RequireOrdinary(path);
            if (!Directory.Exists(path)) continue;
            foreach (string file in Enumerate(path, directory == "scenario-reviews" ? 3 : 0))
            {
                ct.ThrowIfCancellationRequested();
                string relative = Path.GetRelativePath(root, file).Replace(Path.DirectorySeparatorChar, '/');
                if (!IsScenarioFile(relative)) continue;
                if (files.Count + active >= MaxFiles)
                    throw new BackupFormatException("There are too many scenario history files.");
                bool marker = relative.StartsWith("scenario-archive/", StringComparison.Ordinal);
                JsonElement? content = null;
                if (!marker)
                {
                    await using var stream = File.OpenRead(file);
                    if (stream.Length > remaining)
                        throw new BackupFormatException("Private scenario history exceeds the backup size limit.");
                    var bytes = new byte[stream.Length];
                    await stream.ReadExactlyAsync(bytes, ct).ConfigureAwait(false);
                    if (stream.ReadByte() != -1) throw new IOException("A scenario file changed during backup.");
                    remaining -= bytes.Length;
                    using var doc = JsonDocument.Parse(bytes);
                    content = doc.RootElement.Clone();
                    if (Execution(relative) && IsActive(content.Value))
                    {
                        active++;
                        continue;
                    }
                }

                var entry = new ScenarioHistoryFile(relative, content);
                ValidateRecord(entry);
                files.Add(entry);
            }
        }
        return (files.Count == 0 ? null : files, active);
    }

    private static IEnumerable<string> Enumerate(string directory, int depth)
    {
        RequireOrdinary(directory);
        foreach (string file in Directory.EnumerateFiles(directory))
        {
            RequireOrdinary(file);
            yield return file;
        }
        if (depth == 0) yield break;
        foreach (string child in Directory.EnumerateDirectories(directory))
            foreach (string file in Enumerate(child, depth - 1))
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
        var paths = files.Select(entry => CheckedTarget(root, entry.Path)).ToArray();
        int written = 0;
        foreach (var (entry, path) in files.Zip(paths))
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
