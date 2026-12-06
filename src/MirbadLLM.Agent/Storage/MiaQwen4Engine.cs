using System.Net.Http.Headers;
using System.Text.Json;

namespace MirbadLLM.Agent.Storage;

public interface IRecipeImageBuilder
{
    Task PrepareMiaQwen4Async(Action<ImagePullProgress> progress, CancellationToken ct);
}

internal static class MiaQwen4Engine
{
    public const string RecipeId = "qwen4-35b-fp8-tensorfold-v1";
    public const string Image = "tensorfold:source";
    public const string Revision = "0add00a630aededaac78fe730b6e8f410280d7b9";
    public const string Context = "https://github.com/MiaAI-Lab/Qwen4-35B-FP8-DGX-Spark.git#" + Revision + ":TensorFold";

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
        // Build the pinned upstream context without assigning its mutable tag until the build has succeeded.
        string url = "build?version=2&platform=linux%2Farm64&dockerfile=Dockerfile.source&remote=" +
            Uri.EscapeDataString(MiaQwen4Engine.Context);
        using var body = new ByteArrayContent([]);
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
            throw new ImagePullFailedException("Docker finished the upstream build without returning its image ID.");
        var current = await InspectAsync(MiaQwen4Engine.Image, ct).ConfigureAwait(false);
        if (current is not null)
        {
            if (current.Id == imageId) return;
            throw new ImagePullFailedException("tensorfold:source already refers to a different image on this node.");
        }
        using var tag = await docker.PostAsync($"images/{imageId}/tag?repo=tensorfold&tag=source", null, ct).ConfigureAwait(false);
        await EnsureSuccessAsync(tag, ct).ConfigureAwait(false);
    }
}
