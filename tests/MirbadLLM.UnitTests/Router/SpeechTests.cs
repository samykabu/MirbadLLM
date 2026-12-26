using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Core;
using MirbadLLM.Router;
using MirbadLLM.UnitTests.Router.Fakes;

namespace MirbadLLM.UnitTests.Router;

public sealed class SpeechTests
{
    private sealed class Rooms : IRoomMaker
    {
        public int Calls { get; private set; }
        public Task<bool> TryMakeRoomAsync(string modelId, ModelMemoryAdmissionException refusal, CancellationToken ct = default)
            => throw new InvalidOperationException();

        public Task<bool> TryMakeRoomForSpeechAsync(string nodeId, double missingGiB, CancellationToken ct)
        {
            Assert.Equal("dgx", nodeId);
            Assert.Equal(1.5, missingGiB);
            Calls++;
            return Task.FromResult(true);
        }
    }

    [Fact]
    public async Task SpeechRetriesOnlyOnceAndEvictsOnlyUnusedWeights()
    {
        var ct = TestContext.Current.CancellationToken;
        var epoch = Guid.NewGuid();
        var rooms = new Rooms();
        int attempts = 0;
        using var handler = new FakeUpstreamHandler
        {
            Handler = async (request, cancel) =>
            {
                string path = request.RequestUri!.AbsolutePath;
                if (path == "/scheduler/state")
                    return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new[]
                    {
                        new { key = "harf-sa", epoch, gib = 1.1, age = 310, busy = false },
                        new { key = "harf-sy", epoch, gib = 1.1, age = 480, busy = true },
                    }) };
                if (path == $"/scheduler/unload/harf-sa/{epoch:D}") return new HttpResponseMessage(HttpStatusCode.NoContent);
                Assert.Equal("/v1/audio/speech", path);
                Assert.Contains("input", await request.Content!.ReadAsStringAsync(cancel), StringComparison.Ordinal);
                attempts++;
                return new HttpResponseMessage(HttpStatusCode.Conflict) { Content = new StringContent("1.5") };
            },
        };
        using var app = await RouterHostFactory.CreateAsync(new(), new(), o => o.ApiKey = "secret", services =>
        {
            services.Configure<RouterOptions>(o => { o.SpeechEndpoint = new Uri("http://worker/"); o.SpeechNodeId = "dgx"; });
            services.AddSingleton<IRoomMaker>(rooms);
            services.AddHttpClient("speech").ConfigurePrimaryHttpMessageHandler(() => handler);
        });
        using var client = app.GetTestClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "secret");
        using var response = await client.PostAsJsonAsync("/v1/audio/speech", new { input = "test" }, ct);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(1, rooms.Calls);
        Assert.Equal(2, attempts);
        var memory = app.Services.GetRequiredService<ISpeechMemory>();
        var resident = Assert.Single(await memory.ListAsync(ct));
        Assert.Equal("harf-sa", resident.Model.ModelPath);
        Assert.True(await memory.UnloadAsync(resident, ct));
    }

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
