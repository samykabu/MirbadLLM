using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using MirbadLLM.Core;

namespace MirbadLLM.Orchestration.Benchmarking;

/// <summary>Server-side client for explicit publication of an operator-reviewed benchmark.</summary>
/// <remarks>
/// The credential is the configuration's publisher token when one is set (it wins), else the saved token named
/// "Almanac {origin}" that pairing creates. Unpair and Pair again act on that saved token only, and are audited as
/// <see cref="AuditActions.AlmanacUnpair"/>.
/// </remarks>
public sealed class AlmanacPublisher(IHttpClientFactory clients, IConfiguration configuration, ITokenStore? secrets = null, IAuditLog? audit = null, TimeProvider? time = null)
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

    private string CredentialName => $"Almanac {Origin?.GetLeftPart(UriPartial.Authority)}";
    private async Task<string?> CredentialAsync(CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(Token)) return Token;
        if (secrets is null || Origin is null) return null;
        var saved = (await secrets.ListAsync(ct).ConfigureAwait(false)).FirstOrDefault(t => t.Name == CredentialName);
        return saved is null ? null : await secrets.GetValueAsync(saved.Id, ct).ConfigureAwait(false);
    }

    public async Task<bool> IsConfiguredAsync(CancellationToken ct = default) => Origin is not null && !string.IsNullOrEmpty(await CredentialAsync(ct).ConfigureAwait(false));

    /// <summary>True when the publisher token comes from the master's configuration: the page cannot pair, pair again or unpair.</summary>
    public bool CredentialInConfiguration => !string.IsNullOrWhiteSpace(Token);

    /// <summary>True when an Origin is set in the configuration, valid or not (<see cref="Destination"/> is null when it is not valid).</summary>
    public bool OriginConfigured => !string.IsNullOrWhiteSpace(_settings.Origin);

    /// <summary>The name of the saved token pairing creates for this portal ("Almanac https://host"); null without a valid portal address.</summary>
    public string? SavedCredentialName => Origin is null ? null : CredentialName;

    /// <summary>The public page of a publication on this portal; null without a valid portal address.</summary>
    public Uri? PublicationLink(Guid id) => Origin is { } origin ? new Uri(origin, $"/benchmarks/?result={id:D}") : null;

    public async Task PairAsync(string code, CancellationToken ct = default)
    {
        var origin = CheckInvitation(code);
        if (await IsConfiguredAsync(ct).ConfigureAwait(false)) throw new InvalidOperationException("This instance already has a publisher credential.");
        await PairWithAsync(origin, code, null, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Pairs again with a new invitation in one step: the saved credential is replaced only after the portal accepted the
    /// invitation, so a refused invitation leaves the installation paired as it was. Refused when the credential comes
    /// from the configuration. Unpaired, it pairs as <see cref="PairAsync"/> does.
    /// </summary>
    /// <param name="actor">Who, for the audit log (an <see cref="AuditActors"/> value).</param>
    public async Task PairAgainAsync(string code, string actor, CancellationToken ct = default)
    {
        var origin = CheckInvitation(code);
        if (CredentialInConfiguration)
        {
            await AuditAsync(actor, AuditResults.Refused, "pair again refused: the credential is in the configuration", ct).ConfigureAwait(false);
            throw new InvalidOperationException(ConfiguredRefusal);
        }

        var replaced = (await secrets!.ListAsync(ct).ConfigureAwait(false)).FirstOrDefault(t => t.Name == CredentialName);
        await PairWithAsync(origin, code, replaced, ct).ConfigureAwait(false);
        if (replaced is not null) await AuditAsync(actor, AuditResults.Succeeded, "paired again: saved token replaced", ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Drops this installation's pairing: deletes the saved token that holds the credential and the "… pending" token a
    /// failed pairing left behind for the same portal. What was published stays published; the ledger is not touched.
    /// Returns false, and does nothing, when no saved credential exists. Refused when the credential comes from the
    /// configuration (it cannot be dropped from here).
    /// </summary>
    /// <param name="actor">Who, for the audit log (an <see cref="AuditActors"/> value).</param>
    public async Task<bool> UnpairAsync(string actor, CancellationToken ct = default)
    {
        if (CredentialInConfiguration)
        {
            await AuditAsync(actor, AuditResults.Refused, "unpair refused: the credential is in the configuration", ct).ConfigureAwait(false);
            throw new InvalidOperationException(ConfiguredRefusal);
        }

        if (secrets is null || Origin is null) return false;
        var tokens = await secrets.ListAsync(ct).ConfigureAwait(false);
        if (tokens.FirstOrDefault(t => t.Name == CredentialName) is not { } saved) return false;
        await secrets.DeleteAsync(saved.Id, ct).ConfigureAwait(false);
        var pending = tokens.FirstOrDefault(t => t.Name == CredentialName + " pending");
        if (pending is not null) await secrets.DeleteAsync(pending.Id, ct).ConfigureAwait(false);
        await AuditAsync(actor, AuditResults.Succeeded, pending is null ? "saved token deleted" : "saved token and pending pairing token deleted", ct).ConfigureAwait(false);
        return true;
    }

    private const string ConfiguredRefusal = "The publisher credential is set in the master's configuration. Change it there.";

    private Uri CheckInvitation(string code)
    {
        ArgumentNullException.ThrowIfNull(code);
        if (Origin is not { } origin || secrets is null || code.Length is < 32 or > 256)
            throw new InvalidOperationException("Enter a valid invitation and configure a portal origin.");
        return origin;
    }

    /// <summary>Sends the invitation with a fresh (or the left-over pending) token; on acceptance that token becomes the credential, replacing <paramref name="replaced"/>.</summary>
    private async Task PairWithAsync(Uri origin, string code, SavedToken? replaced, CancellationToken ct)
    {
        string pendingName = CredentialName + " pending";
        var pending = (await secrets!.ListAsync(ct).ConfigureAwait(false)).FirstOrDefault(t => t.Name == pendingName)
            ?? await secrets.AddAsync(pendingName, Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)), ct).ConfigureAwait(false);
        string token = await secrets.GetValueAsync(pending.Id, ct).ConfigureAwait(false) ?? throw new InvalidOperationException("Pairing credential unavailable.");
        using var client = clients.CreateClient(ClientName);
        using var response = await client.PostAsJsonAsync(new Uri(origin, "/api/benchmarks/pair"), new {code,token}, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) throw new HttpRequestException("Pairing failed. Check the invitation and its expiry.", null, response.StatusCode);
        // The name must be free before the pending token takes it.
        if (replaced is not null) await secrets.DeleteAsync(replaced.Id, ct).ConfigureAwait(false);
        if (await secrets.UpdateAsync(pending.Id, CredentialName, null, ct).ConfigureAwait(false) is null)
            throw new InvalidOperationException("The pairing credential was removed. Request another invitation.");
    }

    private Task AuditAsync(string actor, string result, string detail, CancellationToken ct) =>
        audit?.WriteAsync(new AuditRecord
        {
            Time = (time ?? TimeProvider.System).GetUtcNow(), Actor = actor, Action = AuditActions.AlmanacUnpair,
            Target = Destination, Result = result, Detail = detail,
        }, ct) ?? Task.CompletedTask;

    public async Task<Guid?> FindPublicationAsync(string source, CancellationToken ct = default)
    {
        string key = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(source)));
        using var response = await SendOwnerRequestAsync(HttpMethod.Get, $"receipt/{key}", ct).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        var receipt = await response.Content.ReadFromJsonAsync<PublicationReceipt>(ct).ConfigureAwait(false);
        return receipt is {Withdrawn: 0} && Guid.TryParseExact(receipt.CurrentId ?? receipt.Id, "D", out var id) ? id : null;
    }

    public Task WithdrawAsync(Guid id, CancellationToken ct = default) => WithdrawAsync(id, false, ct);

    public async Task WithdrawAsync(Guid id, bool allRevisions, CancellationToken ct = default)
    {
        string path = allRevisions ? $"{id:D}/revisions" : id.ToString("D");
        using var response = await SendOwnerRequestAsync(HttpMethod.Delete, path, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
    }

    private async Task<HttpResponseMessage> SendOwnerRequestAsync(HttpMethod method, string path, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, new Uri(Origin ?? throw new InvalidOperationException("Invalid portal origin."), "/api/benchmarks/" + path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await CredentialAsync(ct).ConfigureAwait(false) ?? throw new InvalidOperationException("Configure a publisher credential."));
        using var client = clients.CreateClient(ClientName);
        return await client.SendAsync(request, ct).ConfigureAwait(false);
    }
    public string? Destination => Origin?.Authority;

    /// <summary>The public link of a publication id the ledger recorded (the same link a receipt carries); null without a portal address.</summary>
    public Uri? PublicationLink(Guid id) => Origin is { } origin ? new Uri(origin, $"/benchmarks/?result={id:D}") : null;

    public Task<Uri> PublishAsync(BenchmarkRun run, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(run);
        return PublishSnapshotAsync($"benchmark\n{run.ModelId}\n{run.Id}", BenchmarkPublicationPreview.CreateJson(run), ct);
    }

    public Task<Uri> PublishSnapshotAsync(string source, string json, CancellationToken ct = default) => PublishSnapshotAsync(source, json, null, ct);

    public async Task<Uri> PublishSnapshotAsync(string source, string json, Guid? previous, CancellationToken ct = default) =>
        (await PublishWithReceiptAsync(source, json, previous, ct).ConfigureAwait(false)).Link;

    /// <summary>As <see cref="PublishSnapshotAsync(string, string, Guid?, CancellationToken)"/>, also returning the publication id the portal assigned.</summary>
    public async Task<AlmanacReceipt> PublishWithReceiptAsync(string source, string json, Guid? previous, CancellationToken ct = default)
    {
        var origin = Origin;
        string? credential = await CredentialAsync(ct).ConfigureAwait(false);
        if (origin is null || string.IsNullOrWhiteSpace(credential))
        {
            throw new InvalidOperationException("Configure the Model Almanac publisher on this instance.");
        }

        if (Encoding.UTF8.GetByteCount(json) > 256 * 1024) throw new InvalidOperationException("Snapshot exceeds 256 KiB. Share fewer outputs.");
        string path = previous is { } prior ? $"/api/benchmarks/{prior:D}/revisions" : "/api/benchmarks";
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(origin, path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", credential);
        string keyMaterial = previous is { } predecessor ? $"revision\n{predecessor:D}\n{json}" : source;
        var key = SHA256.HashData(Encoding.UTF8.GetBytes(keyMaterial));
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
        return new AlmanacReceipt(id, PublicationLink(id)!);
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

    private sealed record PublicationReceipt(string Id, int Withdrawn = 0, string? CurrentId = null);
}

/// <summary>A confirmed publication: the portal's opaque id and its public link.</summary>
public sealed record AlmanacReceipt(Guid Id, Uri Link);
