using System.Net;
using System.Net.Http.Json;
using System.Runtime.InteropServices;
using System.Text.Json;
using MirbadLLM.Agent.Contracts;
using MirbadLLM.NodeRuntime;

namespace MirbadLLM.Agent.Storage;

public sealed partial class DockerImageClient
{
    private const string Server = NemoChonkRecipe.Pinned;
    private const string Compiler = "nvcr.io/nvidia/cuda@sha256:5626a7d0ecafe3e7c115a452f6b05f20f214f8509346196a7835b205dc5b7fd9";
    private const string Revision = "32e087d24ca4fac4c1f20ffdad836a561830d492";
    private static readonly SemaphoreSlim StageLock = new(1, 1);
    private const string OriginalDigest = "ea1f1e7368aa9d93d90922a77bd1e75bd304b1c929c9f4089a807706cdec5122";
    private const string Verify = """
        set -eu
        cd /opt/nemo
        test ! -L tensorfold-nemochonk && test -f tensorfold-nemochonk && test -x tensorfold-nemochonk || exit 1
        echo "$1  tensorfold-nemochonk" | sha256sum -c -
        """;

    internal static bool SupportsNemoChonk(AgentStorageOptions options) =>
        OperatingSystem.IsLinux() && RuntimeInformation.ProcessArchitecture == Architecture.Arm64 &&
        !string.IsNullOrWhiteSpace(options.StateDirectory) &&
        (options.ApprovedImages.Count == 0 ? options.AllowTagPulls :
            options.ApprovedImages.Contains(Server) && options.ApprovedImages.Contains(Compiler));

    // Inventory never starts a container. Contents are checked again during preparation, even on a cache hit.
    internal async Task<bool> HasNemoChonkVolumeAsync(CancellationToken ct)
    {
        using var response = await docker.GetAsync($"volumes/{NemoChonkRecipe.Volume}", ct).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound) return false;
        await EnsureSuccessAsync(response, ct).ConfigureAwait(false);
        return true;
    }

    internal async Task PrepareNemoChonkAsync(string stateDirectory, Action<ImagePullProgress> report, CancellationToken ct)
    {
        await StageLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await StageAsync(Path.Combine(stateDirectory, NemoChonkRecipe.Volume + ".sha256"), report, ct).ConfigureAwait(false);
        }
        finally { StageLock.Release(); }
    }

    private async Task StageAsync(string receipt, Action<ImagePullProgress> report, CancellationToken ct)
    {
        async Task EnsureImage(string reference)
        {
            if (await InspectAsync(reference, ct).ConfigureAwait(false) is not null) return;
            string[] parts = reference.Split('@');
            await PullAsync(parts[0], parts[1], report, ct).ConfigureAwait(false);
        }

        await EnsureImage(Server).ConfigureAwait(false);
        using var volume = await docker.PostAsJsonAsync("volumes/create", new
        {
            Name = NemoChonkRecipe.Volume,
            Labels = new Dictionary<string, string> { ["org.opencontainers.image.revision"] = Revision },
        }, ct).ConfigureAwait(false);
        await EnsureSuccessAsync(volume, ct).ConfigureAwait(false);
        var metadata = await volume.Content.ReadFromJsonAsync<JsonElement>(ct).ConfigureAwait(false);
        if (!metadata.TryGetProperty("Driver", out var driver) || driver.GetString() != "local" ||
            (metadata.TryGetProperty("Options", out var options) && options.ValueKind == JsonValueKind.Object && options.EnumerateObject().Any()) ||
            !metadata.TryGetProperty("Labels", out var labels) || labels.ValueKind != JsonValueKind.Object ||
            !labels.TryGetProperty("org.opencontainers.image.revision", out var revision) || revision.GetString() != Revision)
            throw new ImagePullFailedException($"Refusing to write an unrelated volume named {NemoChonkRecipe.Volume}.");

        report(new(0, 0, 0, 0, "Verifying the TensorFold NemoChonk CUDA server"));
        // Compare to the agent's own receipt, never to a checksum supplied by the volume.
        string expected = File.Exists(receipt) ? (await File.ReadAllTextAsync(receipt, ct).ConfigureAwait(false)).Trim() : OriginalDigest;
        if (ValidHash(expected) && (await RunNemoJobAsync(false, expected, ct).ConfigureAwait(false)).Exit == 0) return;

        await EnsureImage(Compiler).ConfigureAwait(false);
        using var script = new StreamReader(typeof(DockerImageClient).Assembly.GetManifestResourceStream("nemochonk-1.4.10.sh")!);
        report(new(0, 0, 0, 0, "Building TensorFold 1.4.10 for SM121 in the target runtime volume"));
        var (exit, digest) = await RunNemoJobAsync(true, (await script.ReadToEndAsync(ct).ConfigureAwait(false)).ReplaceLineEndings("\n"), ct).ConfigureAwait(false);
        if (exit != 0) throw new ImagePullFailedException($"NemoChonk CUDA build exited {exit}. Check target memory, disk and access to GitHub, Zig and Ubuntu.");
        if (digest is null || !ValidHash(digest) || (await RunNemoJobAsync(false, digest, ct).ConfigureAwait(false)).Exit != 0)
            throw new ImagePullFailedException("TensorFold NemoChonk server checksum verification failed on the target.");
        await File.WriteAllTextAsync(receipt, digest, ct).ConfigureAwait(false);
    }

    private static bool ValidHash(string hash) => hash.Length == 64 && hash.All(char.IsAsciiHexDigit);

    private async Task<(int Exit, string? Hash)> RunNemoJobAsync(bool build, string input, CancellationToken ct)
    {
        // Neither helper has access to GPUs, checkpoints, registry credentials or the Docker socket.
        var job = new
        {
            Image = build ? Compiler : Server,
            Entrypoint = new[] { build ? "/bin/bash" : "/bin/sh" },
            Cmd = build ? new[] { "-c", input } : ["-c", Verify, "verify", input],
            HostConfig = new
            {
                Binds = new[] { NemoChonkRecipe.Volume + (build ? ":/dest" : ":/opt/nemo:ro") },
                NetworkMode = build ? "bridge" : "none",
                Memory = build ? 16L << 30 : 256L << 20,
            },
        };
        using var created = await docker.PostAsJsonAsync("containers/create", job, ct).ConfigureAwait(false);
        await EnsureSuccessAsync(created, ct).ConfigureAwait(false);
        var result = await created.Content.ReadFromJsonAsync<JsonElement>(ct).ConfigureAwait(false);
        if (!result.TryGetProperty("Id", out var value) || value.GetString() is not { Length: > 0 } id)
            throw new ImagePullFailedException("Docker did not return the recipe helper ID.");
        string path = $"containers/{Uri.EscapeDataString(id)}";
        try
        {
            using var start = await docker.PostAsync(path + "/start", null, ct).ConfigureAwait(false);
            await EnsureSuccessAsync(start, ct).ConfigureAwait(false);
            var deadline = DateTime.UtcNow.AddMinutes(build ? 45 : 1);
            while (DateTime.UtcNow < deadline)
            {
                using var status = await docker.GetAsync(path + "/json", ct).ConfigureAwait(false);
                await EnsureSuccessAsync(status, ct).ConfigureAwait(false);
                var body = await status.Content.ReadFromJsonAsync<JsonElement>(ct).ConfigureAwait(false);
                if (!body.TryGetProperty("State", out var state) || !state.TryGetProperty("Status", out var phase))
                    throw new ImagePullFailedException("Docker did not report the recipe helper state.");
                if (phase.GetString() is "exited" or "dead")
                {
                    int exit = phase.GetString() == "exited" && state.TryGetProperty("ExitCode", out var code) ? code.GetInt32() : -1;
                    if (exit != 0 || !build) return (exit, null);
                    const string marker = "mirbad-nemochonk-sha256=";
                    string? digest = null;
                    await foreach (var line in new DockerEngineClient(docker).GetLogsAsync(id, tail: 2, ct: ct).ConfigureAwait(false))
                        if (line.StartsWith(marker, StringComparison.Ordinal)) digest = line[marker.Length..].Trim();
                    return (exit, digest);
                }
                await Task.Delay(build ? 2000 : 200, ct).ConfigureAwait(false);
            }
            throw new TimeoutException("Timed out staging the TensorFold runtime volume.");
        }
        finally
        {
            using var cleanup = await docker.DeleteAsync(path + "?force=true&v=true", CancellationToken.None).ConfigureAwait(false);
            if (cleanup.StatusCode != HttpStatusCode.NotFound)
                await EnsureSuccessAsync(cleanup, CancellationToken.None).ConfigureAwait(false);
        }
    }
}
