using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Router;
using MirbadLLM.UnitTests.Router.Fakes;

namespace MirbadLLM.UnitTests.Router;

public sealed class SpeechTests
{
    [Fact]
    public async Task Speech_IsAuthenticated_AndForwardsOnlyAudio()
    {
        var ct = TestContext.Current.CancellationToken;
        using var handler = new FakeUpstreamHandler
        {
            Handler = async (request, cancel) =>
            {
                Assert.Null(request.Headers.Authorization);
                Assert.Equal("worker", request.RequestUri!.Host);
                if (request.RequestUri.AbsolutePath == "/health") return new HttpResponseMessage(HttpStatusCode.OK);
                if (request.RequestUri.AbsolutePath == "/v1/audio/speech")
                {
                    Assert.Equal("application/json", request.Content!.Headers.ContentType!.MediaType);
                    var content = new ByteArrayContent("RIFF"u8.ToArray());
                    content.Headers.ContentType = new MediaTypeHeaderValue("audio/wav");
                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
                }
                Assert.Equal("/v1/audio/transcriptions", request.RequestUri.AbsolutePath);
                Assert.Contains("boundary=", request.Content!.Headers.ContentType!.ToString(), StringComparison.Ordinal);
                Assert.Contains("RIFF", await request.Content.ReadAsStringAsync(cancel), StringComparison.Ordinal);
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { text = "مرحبا" }) };
            },
        };
        using var app = await RouterHostFactory.CreateAsync(new(), new(), o => o.ApiKey = "secret", services =>
        {
            services.Configure<RouterOptions>(o => o.SpeechEndpoint = new Uri("http://worker/"));
            services.AddHttpClient("speech").ConfigurePrimaryHttpMessageHandler(() => handler);
        });
        using var client = app.GetTestClient();
        using var body = new MultipartFormDataContent { { new ByteArrayContent("RIFF"u8.ToArray()), "file", "sample.wav" } };
        using var denied = await client.PostAsync("/v1/audio/transcriptions", body, ct);
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        Assert.Null(handler.LastRequest);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "secret");
        var catalog = await client.GetStringAsync("/v1/models", ct);
        Assert.Contains("harf-arabic", catalog, StringComparison.Ordinal);
        Assert.Contains("qwen3-asr-0.6b", catalog, StringComparison.Ordinal);
        using var reply = await client.PostAsync("/v1/audio/transcriptions", body, ct);
        Assert.Equal(HttpStatusCode.OK, reply.StatusCode);
        using var wav = await client.PostAsJsonAsync("/v1/audio/speech", new { input = "مرحبا" }, ct);
        Assert.Equal("RIFF", await wav.Content.ReadAsStringAsync(ct));
        using var bad = await client.PostAsync("/v1/audio/speech", body, ct);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        handler.Handler = (_, _) => throw new HttpRequestException();
        Assert.DoesNotContain("harf-arabic", await client.GetStringAsync("/v1/models", ct), StringComparison.Ordinal);
        using var down = await client.PostAsync("/v1/audio/transcriptions", body, ct);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, down.StatusCode);
    }
}
