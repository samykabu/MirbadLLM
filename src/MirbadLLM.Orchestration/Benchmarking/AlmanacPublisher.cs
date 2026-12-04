using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace MirbadLLM.Orchestration.Benchmarking;

/// <summary>Server-side client for explicit publication of an operator-reviewed benchmark.</summary>
public sealed class AlmanacPublisher(IHttpClientFactory clients, IConfiguration configuration)
{
    public const string ClientName = "ModelAlmanac";
    private readonly AlmanacOptions _settings = configuration.GetSection("MirbadLLM:Almanac").Get<AlmanacOptions>() ?? new();
    private string? Token => _settings.PublisherToken;

    private Uri? Origin
    {
        get
        {
            var url = _settings.Origin;
            return Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback)) &&
                uri.PathAndQuery == "/" && uri.UserInfo.Length == 0 && uri.Fragment.Length == 0 ? uri : null;
        }
    }

    public bool IsConfigured => Origin is not null && !string.IsNullOrWhiteSpace(Token);
    public string? Destination => Origin?.Authority;

    public Task<Uri> PublishAsync(BenchmarkRun run, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(run);
        return PublishSnapshotAsync($"benchmark\n{run.ModelId}\n{run.Id}", BenchmarkPublicationPreview.CreateJson(run), ct);
    }

    public async Task<Uri> PublishSnapshotAsync(string source, string json, CancellationToken ct = default)
    {
        var origin = Origin;
        if (origin is null || string.IsNullOrWhiteSpace(Token))
        {
            throw new InvalidOperationException("Configure the Model Almanac publisher on this instance.");
        }

        if (Encoding.UTF8.GetByteCount(json) > 256 * 1024) throw new InvalidOperationException("Snapshot exceeds 256 KiB. Share fewer outputs.");
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(origin, "/api/benchmarks"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        var key = SHA256.HashData(Encoding.UTF8.GetBytes(source));
        request.Headers.Add("Idempotency-Key", Convert.ToHexStringLower(key));
        request.Content = new StringContent(json, Encoding.UTF8, "application/json");

        using var client = clients.CreateClient(ClientName);
        using var response = await client.SendAsync(request, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            string message = response.StatusCode switch
            {
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "The portal rejected the publisher credential.",
                HttpStatusCode.Conflict => "The portal already has a different snapshot for this run.",
                HttpStatusCode.Gone => "This snapshot was withdrawn.",
                HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity => "The portal could not accept this snapshot format.",
                _ => $"Publication was not confirmed (HTTP {(int)response.StatusCode}). You can retry.",
            };
            throw new HttpRequestException(message, null, response.StatusCode);
        }

        var receipt = await response.Content.ReadFromJsonAsync<PublicationReceipt>(ct).ConfigureAwait(false);
        if (!Guid.TryParseExact(receipt?.Id, "D", out var id))
        {
            throw new HttpRequestException("The portal returned an invalid publication receipt. You can retry.");
        }
        return new Uri(origin, $"/benchmarks/?result={id:D}");
    }

    public async Task<DeploymentRecipe> ReadRecipeAsync(Guid id, CancellationToken ct = default)
    {
        using var client = clients.CreateClient(ClientName);
        using var response = await client.GetAsync(new Uri(Origin ?? throw new InvalidOperationException("Invalid portal origin."), $"/api/benchmarks/{id:D}"), ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using var doc = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
        if (!doc.RootElement.GetProperty("snapshot").TryGetProperty("recipe", out var recipe) || recipe.ValueKind != System.Text.Json.JsonValueKind.Object)
            throw new InvalidDataException("This publication has no reproducible recipe.");
        return DeploymentRecipe.Parse(recipe.GetRawText());
    }

    private sealed record PublicationReceipt(string Id);
}
