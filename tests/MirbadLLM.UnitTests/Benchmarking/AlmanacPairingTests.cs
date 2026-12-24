using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Benchmarking;
using FakeHttpMessageHandler = MirbadLLM.UnitTests.Orchestration.Fakes.FakeHttpMessageHandler;

#pragma warning disable CA1707 // underscore test names

namespace MirbadLLM.UnitTests.Benchmarking;

/// <summary>
/// Unpair and Pair again (changes.md 5.35): they act on the saved token "Almanac {origin}" only, never on a credential
/// from the configuration, and are audited as <see cref="AuditActions.AlmanacUnpair"/>. Model Almanac is a fake handler.
/// </summary>
public sealed class AlmanacPairingTests : IDisposable
{
    private const string Origin = "https://almanac.test";
    private const string Credential = "Almanac https://almanac.test";
    private const string Invitation = "invitation-0123456789abcdef0123456789abcdef";

    private readonly string _dataDir = Path.Combine(Path.GetTempPath(), "mirbadllm-pairing-" + Guid.NewGuid().ToString("N"));
    private readonly JsonTokenStore _tokens;
    private readonly FakeHttpMessageHandler _portal = new();
    private readonly ServiceProvider _http;
    private readonly List<AuditRecord> _audit = [];

    public AlmanacPairingTests()
    {
        _tokens = new JsonTokenStore(Options.Create(new MirbadLLMOptions { DataPath = _dataDir }), new EphemeralDataProtectionProvider(), TimeProvider.System);
        var services = new ServiceCollection();
        services.AddHttpClient(AlmanacPublisher.ClientName).ConfigurePrimaryHttpMessageHandler(() => _portal);
        _http = services.BuildServiceProvider();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _http.Dispose();
        _portal.Dispose();
        _tokens.Dispose();
        if (Directory.Exists(_dataDir))
        {
            Directory.Delete(_dataDir, recursive: true);
        }
    }

    private AlmanacPublisher Publisher(string? configuredToken = null)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["MirbadLLM:Almanac:Origin"] = Origin,
            ["MirbadLLM:Almanac:PublisherToken"] = configuredToken,
        }).Build();
        return new AlmanacPublisher(_http.GetRequiredService<IHttpClientFactory>(), configuration, _tokens, new Recorder(_audit));
    }

    private async Task<IReadOnlyList<string>> NamesAsync() => [.. (await _tokens.ListAsync(Ct)).Select(t => t.Name).Order(StringComparer.Ordinal)];

    [Fact]
    public async Task Unpair_DeletesTheSavedCredentialAndItsPendingToken_AndNothingElse()
    {
        await _tokens.AddAsync(Credential, "credential-value", Ct);
        await _tokens.AddAsync(Credential + " pending", "left-over", Ct);
        await _tokens.AddAsync("Almanac https://other.test", "other", Ct);
        await _tokens.AddAsync("hf-personal", "hf_x", Ct);
        var publisher = Publisher();
        Assert.True(await publisher.IsConfiguredAsync(Ct));

        Assert.True(await publisher.UnpairAsync("admin:abc", Ct));

        Assert.Equal(["Almanac https://other.test", "hf-personal"], await NamesAsync());
        Assert.False(await publisher.IsConfiguredAsync(Ct));
        var line = Assert.Single(_audit);
        Assert.Equal((AuditActions.AlmanacUnpair, "admin:abc", AuditResults.Succeeded, "almanac.test"), (line.Action, line.Actor, line.Result, line.Target));
        Assert.Empty(_portal.Requests);
    }

    [Fact]
    public async Task Unpair_WithACredentialFromTheConfiguration_IsRefused_AndDeletesNothing()
    {
        await _tokens.AddAsync(Credential, "credential-value", Ct);
        var publisher = Publisher(configuredToken: "from-config");
        Assert.True(publisher.CredentialInConfiguration);

        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() => publisher.UnpairAsync("admin:abc", Ct));

        Assert.Equal("The publisher credential is set in the master's configuration. Change it there.", refusal.Message);
        Assert.Equal([Credential], await NamesAsync());
        Assert.Equal(AuditResults.Refused, Assert.Single(_audit).Result);
        Assert.Empty(_portal.Requests);
    }

    [Fact]
    public async Task Unpair_WhenNotPaired_DoesNothing()
    {
        await _tokens.AddAsync("hf-personal", "hf_x", Ct);
        await _tokens.AddAsync(Credential + " pending", "left-over", Ct);

        Assert.False(await Publisher().UnpairAsync("admin:abc", Ct));

        Assert.Equal([Credential + " pending", "hf-personal"], await NamesAsync());
        Assert.Empty(_audit);
        Assert.Empty(_portal.Requests);
    }

    [Fact]
    public async Task PairAgain_ARefusedInvitation_LeavesThePresentCredentialInPlace()
    {
        var saved = await _tokens.AddAsync(Credential, "credential-value", Ct);
        _portal.Handler = _ => new HttpResponseMessage(HttpStatusCode.Forbidden);
        var publisher = Publisher();

        await Assert.ThrowsAsync<HttpRequestException>(() => publisher.PairAgainAsync(Invitation, "admin:abc", Ct));

        Assert.Equal("credential-value", await _tokens.GetValueAsync(saved.Id, Ct));
        Assert.True(await publisher.IsConfiguredAsync(Ct));
        Assert.Empty(_audit);
    }

    [Fact]
    public async Task PairAgain_Accepted_ReplacesTheSavedCredentialWithTheTokenThePortalWasGiven()
    {
        await _tokens.AddAsync(Credential, "credential-value", Ct);
        var publisher = Publisher();

        await publisher.PairAgainAsync(Invitation, "admin:abc", Ct);

        var request = Assert.Single(_portal.Requests);
        Assert.Equal("/api/benchmarks/pair", request.RequestUri!.AbsolutePath);
        string sent = JsonDocument.Parse(_portal.RequestBodies[0]).RootElement.GetProperty("token").GetString()!;
        var now = Assert.Single(await _tokens.ListAsync(Ct));
        Assert.Equal(Credential, now.Name);
        Assert.Equal(sent, await _tokens.GetValueAsync(now.Id, Ct));
        Assert.NotEqual("credential-value", sent);
        var line = Assert.Single(_audit);
        Assert.Equal((AuditActions.AlmanacUnpair, AuditResults.Succeeded), (line.Action, line.Result));
    }

    [Fact]
    public async Task PairAgain_WithACredentialFromTheConfiguration_IsRefused_BeforeAnyCall()
    {
        var publisher = Publisher(configuredToken: "from-config");

        await Assert.ThrowsAsync<InvalidOperationException>(() => publisher.PairAgainAsync(Invitation, "admin:abc", Ct));

        Assert.Empty(_portal.Requests);
        Assert.Empty(await _tokens.ListAsync(Ct));
    }

    [Theory]
    [InlineData("")]
    [InlineData("short")]
    public async Task Pair_AnInvitationOutsideTheLengthRule_IsRefusedBeforeAnyCall(string code)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => Publisher().PairAsync(code, Ct));
        Assert.Empty(_portal.Requests);
        Assert.Empty(await _tokens.ListAsync(Ct));
    }

    [Fact]
    public void PublicationLink_IsBuiltFromTheRecordsIdOnThePortal()
    {
        var id = Guid.Parse("6f9619ff-8b86-d011-b42d-00c04fc964ff");
        Assert.Equal($"{Origin}/benchmarks/?result={id:D}", Publisher().PublicationLink(id)!.ToString());
        Assert.Equal(Credential, Publisher().SavedCredentialName);
    }

    private sealed class Recorder(List<AuditRecord> lines) : IAuditLog
    {
        public Task WriteAsync(AuditRecord record, CancellationToken ct = default)
        {
            lines.Add(record);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<AuditRecord>> ReadAsync(AuditQuery query, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<AuditRecord>>(lines);
    }
}
