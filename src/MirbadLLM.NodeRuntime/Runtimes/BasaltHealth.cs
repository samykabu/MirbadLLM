using System.Text.Json;

namespace MirbadLLM.NodeRuntime.Runtimes;

internal static class BasaltHealth
{
    internal static async Task<bool> IsLoadedAsync(HttpContent content, CancellationToken ct)
    {
        await using var stream = await content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
        var root = document.RootElement;
        return root.ValueKind == JsonValueKind.Object &&
            root.TryGetProperty("loaded", out var loaded) && loaded.ValueKind == JsonValueKind.True &&
            root.TryGetProperty("loading", out var loading) && loading.ValueKind == JsonValueKind.False;
    }
}
