using System.Net;

namespace MirbadLLM.Agent.Storage;

internal static class RecipeRegistry
{
    private const string Hint = "recipe-registry";
    private static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    {
        Timeout = TimeSpan.FromSeconds(3),
    };

    // Enrollment conveys only a registry authority. The pull credential stays on the controller.
    internal static async Task<bool?> CheckEnrollmentAsync(string directory, string? host, CancellationToken ct)
    {
        var path = Path.Combine(directory, Hint);
        try
        {
            if (string.IsNullOrEmpty(host))
            {
                File.Delete(path);
                return null;
            }
            var result = await CheckAsync(host, Client, ct).ConfigureAwait(false);
            var temp = path + "." + Guid.NewGuid().ToString("N");
            await File.WriteAllTextAsync(temp, host, ct).ConfigureAwait(false);
            File.Move(temp, path, overwrite: true);
            return result;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    internal static string? ConfiguredHost(string directory)
    {
        var path = Path.Combine(directory, Hint);
        try
        {
            return directory.Length > 0 && File.Exists(path) ? File.ReadAllText(path) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    internal static async Task<bool> CheckAsync(string host, HttpClient client, CancellationToken ct)
    {
        if (!Uri.TryCreate($"https://{host}/v2/", UriKind.Absolute, out var url) || url.UserInfo.Length != 0 ||
            !string.Equals(url.Authority, host, StringComparison.OrdinalIgnoreCase))
            return false;
        try
        {
            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            return response.StatusCode is HttpStatusCode.OK or HttpStatusCode.Unauthorized &&
                response.Headers.TryGetValues("Docker-Distribution-Api-Version", out var versions) &&
                versions.Contains("registry/2.0", StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is HttpRequestException or OperationCanceledException)
        {
            return false;
        }
    }

    internal static Task<bool> ProbeAsync(string host, CancellationToken ct) => CheckAsync(host, Client, ct);
}
