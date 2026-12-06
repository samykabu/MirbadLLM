using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Orchestration.Benchmarking;

namespace MirbadLLM.UnitTests.Benchmarking;

public sealed class PublicationRevisionTests
{
    [Fact]
    public async Task RevisionRetriesKeepTheirKeyAndWithdrawTheReviewedChain()
    {
        var original = Guid.NewGuid();
        var current = Guid.NewGuid();
        var requests = new List<(string Method, string Path, string? Key)>();
        var services = new ServiceCollection();
        services.AddHttpClient(AlmanacPublisher.ClientName).ConfigurePrimaryHttpMessageHandler(() => new Portal(request =>
        {
            requests.Add((request.Method.Method, request.RequestUri!.AbsolutePath,
                request.Headers.TryGetValues("Idempotency-Key", out var values) ? values.Single() : null));
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { id = original, currentId = current, withdrawn = 0 }) };
        }));
        using var provider = services.BuildServiceProvider();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["MirbadLLM:Almanac:PublisherToken"] = "test-token",
        }).Build();
        var publisher = new AlmanacPublisher(provider.GetRequiredService<IHttpClientFactory>(), configuration);
        var ct = TestContext.Current.CancellationToken;
        Assert.Equal(current, await publisher.FindPublicationAsync("trial", ct));
        await publisher.PublishSnapshotAsync("trial", "{}", current, ct);
        await publisher.PublishSnapshotAsync("trial", "{}", current, ct);
        await publisher.PublishSnapshotAsync("trial", """{"conclusion":"Revised"}""", current, ct);
        await publisher.WithdrawAsync(current, true, ct);
        Assert.Equal(("POST", $"/api/benchmarks/{current:D}/revisions"), (requests[1].Method, requests[1].Path));
        Assert.Equal(requests[1].Key, requests[2].Key);
        Assert.NotEqual(requests[1].Key, requests[3].Key);
        Assert.Equal(("DELETE", requests[1].Path), (requests[4].Method, requests[4].Path));
    }

    private sealed class Portal(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }
}
