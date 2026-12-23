using System.Formats.Tar;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MirbadLLM.Agent.Storage;

public interface IRecipeImageBuilder
{
    Task PrepareMiaQwen4Async(Action<ImagePullProgress> progress, CancellationToken ct);
}

internal static class MiaQwen4Engine
{
    public const string RecipeId = "qwen4-35b-fp8-tensorfold-v1";
    public const string Image = "tensorfold:source";
    public const string Revision = "9d5ad0d9143afea23876a37e557eddc2b4670fc4";
    public const string LegacyRevision = "0add00a630aededaac78fe730b6e8f410280d7b9";
    public static string Context(string revision) => "https://github.com/MiaAI-Lab/Qwen4-35B-FP8-DGX-Spark.git#" + revision + ":TensorFold";

    /// <summary>The recipe engine is built for DGX Spark only.</summary>
    public const string Architecture = "arm64";

    /// <summary>The new upstream image includes its own pinned JPEG and WebP libraries.</summary>
    public const string UpstreamRepository = "tensorfold";
    public const string UpstreamTag = "mia-upstream-9d5ad0d9143a";
    public const string LegacyTag = "mia-upstream-0add00a630ae";
    public const string LegacyImage = UpstreamRepository + ":" + LegacyTag;

    // Only rebuild the old overlays to identify images from previous installations. The official
    // libjpeg-turbo Debian package installs under /opt/libjpeg-turbo, outside the loader's default search path.
    public const string LibjpegTurboVersion = "3.1.4.1";
    public static readonly IReadOnlyDictionary<string, (string Url, string Sha256)> LibjpegTurbo = new Dictionary<string, (string, string)>(StringComparer.Ordinal)
    {
        ["arm64"] = ("https://github.com/libjpeg-turbo/libjpeg-turbo/releases/download/3.1.4.1/libjpeg-turbo-official_3.1.4.1_arm64.deb",
            "d3f9d7ddd998758e1850b37153a7904bdcdeb8cf54a782c772780b0bc50dd553"),
        ["amd64"] = ("https://github.com/libjpeg-turbo/libjpeg-turbo/releases/download/3.1.4.1/libjpeg-turbo-official_3.1.4.1_amd64.deb",
            "c0b8cf74ba68a083008800804c2146a2eb7740d3e7506d6a3fd93a169248ce21"),
    };

    public const string RecipeLabel = "io.mirbadllm.recipe";
    public const string RevisionLabel = "io.mirbadllm.upstream-revision";
    public const string OverlayLabel = "io.mirbadllm.overlay";
    public const string Overlay = "libjpeg-turbo-" + LibjpegTurboVersion;

    /// <summary>
    /// TensorFold's pinned jpeg.zig dlopens the path in this variable as soon as it is set and only falls back to the
    /// ldconfig cache when it is unset. Mia's Dockerfile.source sets it to a distro path, so the overlay overrides it
    /// with the verified library the official package installs.
    /// </summary>
    public const string LoaderVariable = "TENSORFOLD_LIBTURBOJPEG";
    public const string LibturbojpegPath = "/opt/libjpeg-turbo/lib64/libturbojpeg.so.0";
    public const string LoaderLabel = "io.mirbadllm.libjpeg-turbo.loader";

    private static readonly JsonSerializerOptions ExecForm = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>
    /// The legacy overlay Dockerfile. It inherits Mia's entrypoint, command, working directory and user and every environment
    /// variable except <see cref="LoaderVariable"/>, adds labels and the verified library, registers the library with
    /// ldconfig so LD_LIBRARY_PATH (and CUDA's entries in it) stays exactly as Mia set it, and points
    /// <see cref="LoaderVariable"/> at the verified library.
    /// </summary>
    /// <param name="pinLoader">
    /// False reproduces, byte for byte, the overlay the first libjpeg-turbo agent built (without the loader variable).
    /// The agent only builds that variant to recognise an earlier overlay under <see cref="Image"/> by its exact image ID.
    /// </param>
    public static string OverlayDockerfile(string? baseUser, string arch = Architecture, bool pinLoader = true)
    {
        var (url, sha256) = LibjpegTurbo[arch];
        const string deb = "/tmp/mirbad-libjpeg-turbo.deb";
        const string conf = "/etc/ld.so.conf.d/zz-mirbad-libjpeg-turbo.conf";
        string script = "set -eu; " +
            "echo '" + sha256 + "  " + deb + "' | sha256sum -c -; " +
            "dpkg -i " + deb + "; rm -f " + deb + "; " +
            ": > " + conf + "; for d in /opt/libjpeg-turbo/lib64 /opt/libjpeg-turbo/lib; do if [ -d \"$d\" ]; then echo \"$d\" >> " + conf + "; fi; done; " +
            "ldconfig; ldconfig -p | grep -F 'libturbojpeg.so.0 '";
        if (pinLoader) script += "; test -f " + LibturbojpegPath;
        string user = baseUser?.Trim() ?? "";
        if (user.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)))
            throw new ImagePullFailedException("The upstream image declares an unsupported user.");
        bool switchUser = user is not ("" or "root" or "0" or "0:0" or "root:root");
        string labels = "LABEL " + RecipeLabel + "=\"" + RecipeId + "\" " + RevisionLabel + "=\"" + LegacyRevision + "\" " + OverlayLabel + "=\"" + Overlay + "\" " +
            "io.mirbadllm.libjpeg-turbo.url=\"" + url + "\" io.mirbadllm.libjpeg-turbo.sha256=\"" + sha256 + "\"";
        if (pinLoader) labels += " " + LoaderLabel + "=\"" + LibturbojpegPath + "\"";
        var lines = new List<string>
        {
            "FROM " + LegacyImage,
            labels,
            "ADD " + url + " " + deb,
        };
        if (switchUser) lines.Add("USER 0:0");
        lines.Add("RUN " + JsonSerializer.Serialize(new[] { "/bin/sh", "-c", script }, ExecForm));
        if (switchUser) lines.Add("USER " + user);
        if (pinLoader) lines.Add("ENV " + LoaderVariable + "=" + LibturbojpegPath);
        return string.Join('\n', lines) + "\n";
    }

    // Mia's start.sh exposes these compatibility files at the checkpoint root before starting the unchanged engine.
    public static void PrepareTokenizer(ModelRootPaths paths)
    {
        var model = paths.Locate("Qwen4-35B-A3B-FP8").ResolvedPath ??
            throw new ImagePullFailedException("The pinned Qwen4 FP8 checkpoint is missing.");
        var compat = new DirectoryInfo(Path.Combine(model, "tokenizer-compat"));
        foreach (string name in new[] { "tokenizer.json", "chat_template.jinja" })
        {
            var target = new FileInfo(Path.Combine(model, name));
            if (target.Exists) continue;
            var source = new FileInfo(Path.Combine(compat.FullName, name));
            if (ModelRootPaths.IsLink(compat) || ModelRootPaths.IsLink(source) || ModelRootPaths.IsLink(target))
                throw new ImagePullFailedException("A tokenizer compatibility path is a symbolic link.");
            if (!source.Exists && name == "chat_template.jinja") continue;
            if (!source.Exists || source.Length == 0) throw new ImagePullFailedException($"Missing tokenizer-compat/{name}.");
            string temporary = Path.Combine(model, ".recipe-" + Guid.NewGuid().ToString("N"));
            try
            {
                File.Copy(source.FullName, temporary);
                try { File.Move(temporary, target.FullName); }
                catch (IOException) when (File.Exists(target.FullName)) { }
            }
            finally { File.Delete(temporary); }
        }
    }
}

public sealed partial class DockerImageClient
{
    public async Task PrepareMiaQwen4Async(Action<ImagePullProgress> progress, CancellationToken ct)
    {
        string platform = "platform=linux%2F" + MiaQwen4Engine.Architecture;

        async Task<string> BuildUpstream(string revision, string tag)
        {
            using var empty = new ByteArrayContent([]);
            string id = await BuildAsync("build?version=2&" + platform + "&dockerfile=Dockerfile.source&remote=" +
                Uri.EscapeDataString(MiaQwen4Engine.Context(revision)), empty, progress, ct).ConfigureAwait(false);
            await TagAsync(id, MiaQwen4Engine.UpstreamRepository, tag, ct).ConfigureAwait(false);
            return id;
        }

        string imageId = await BuildUpstream(MiaQwen4Engine.Revision, MiaQwen4Engine.UpstreamTag).ConfigureAwait(false);
        var current = await InspectConfigAsync(MiaQwen4Engine.Image, ct).ConfigureAwait(false);
        if (current?.Id == imageId) return;
        if (current is not null)
        {
            // Labels can be inherited by custom images. Only an exact rebuild proves ownership of the previous tag.
            string legacy = await BuildUpstream(MiaQwen4Engine.LegacyRevision, MiaQwen4Engine.LegacyTag).ConfigureAwait(false);
            if (current.Id != legacy)
            {
                var upstream = await InspectConfigAsync(legacy, ct).ConfigureAwait(false) ??
                    throw new ImagePullFailedException("The previous upstream image is missing.");
                async Task<string> RebuildOverlay(bool pinLoader)
                {
                    using var body = new ByteArrayContent(OverlayContext(MiaQwen4Engine.OverlayDockerfile(upstream.Config?.User, pinLoader: pinLoader)));
                    return await BuildAsync("build?version=2&" + platform + "&dockerfile=Dockerfile", body, progress, ct).ConfigureAwait(false);
                }
                if (current.Id != await RebuildOverlay(true).ConfigureAwait(false) &&
                    current.Id != await RebuildOverlay(false).ConfigureAwait(false))
                    throw new ImagePullFailedException($"tensorfold:source refers to an unrecognized image {current.Id}. The tag was left unchanged.");
            }
            if ((await InspectConfigAsync(MiaQwen4Engine.Image, ct).ConfigureAwait(false))?.Id != current.Id)
                throw new ImagePullFailedException("tensorfold:source changed during verification. The tag was left unchanged.");
        }
        await TagAsync(imageId, "tensorfold", "source", ct).ConfigureAwait(false);
    }

    private async Task<string> BuildAsync(string url, HttpContent body, Action<ImagePullProgress> progress, CancellationToken ct)
    {
        body.Headers.ContentType = new MediaTypeHeaderValue("application/x-tar");
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = body };
        using var response = await docker.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        await EnsureSuccessAsync(response, ct).ConfigureAwait(false);
        using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var reader = new StreamReader(stream);
        string? imageId = null;
        while (await reader.ReadLineAsync(ct).ConfigureAwait(false) is { } line)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            using var message = JsonDocument.Parse(line);
            var json = message.RootElement;
            if (json.TryGetProperty("error", out var error)) throw new ImagePullFailedException(error.GetString() ?? "Upstream build failed.");
            if (json.TryGetProperty("stream", out var output) && output.GetString()?.Trim() is { Length: > 0 } log)
                progress(new(0, 0, 0, 0, log.Length > 500 ? log[..500] : log));
            if (json.TryGetProperty("aux", out var aux) && aux.ValueKind == JsonValueKind.Object && aux.TryGetProperty("ID", out var id))
                imageId = id.GetString();
        }
        if (!ImageReference.IsValidDigest(imageId))
            throw new ImagePullFailedException("Docker finished the build without returning its image ID.");
        return imageId!;
    }

    private async Task TagAsync(string imageId, string repository, string tag, CancellationToken ct)
    {
        using var response = await docker.PostAsync($"images/{imageId}/tag?repo={repository}&tag={tag}", null, ct).ConfigureAwait(false);
        await EnsureSuccessAsync(response, ct).ConfigureAwait(false);
    }

    private async Task<ImageConfigDto?> InspectConfigAsync(string reference, CancellationToken ct)
    {
        using var response = await docker.GetAsync($"images/{reference}/json", ct).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        await EnsureSuccessAsync(response, ct).ConfigureAwait(false);
        return await response.Content.ReadFromJsonAsync<ImageConfigDto>(JsonOptions, ct).ConfigureAwait(false);
    }

    internal static byte[] OverlayContext(string dockerfile)
    {
        using var buffer = new MemoryStream();
        using (var data = new MemoryStream(Encoding.UTF8.GetBytes(dockerfile)))
        using (var tar = new TarWriter(buffer, TarEntryFormat.Ustar, leaveOpen: true))
        {
            var entry = new UstarTarEntry(TarEntryType.RegularFile, "Dockerfile")
            {
                DataStream = data,
                Mode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead,
                ModificationTime = DateTimeOffset.UnixEpoch,
            };
            tar.WriteEntry(entry);
        }
        return buffer.ToArray();
    }

    private sealed class ImageConfigDto
    {
        [JsonPropertyName("Id")]
        public string? Id { get; set; }

        [JsonPropertyName("Config")]
        public ImageConfigSection? Config { get; set; }
    }

    private sealed class ImageConfigSection
    {
        [JsonPropertyName("User")]
        public string? User { get; set; }
    }
}
