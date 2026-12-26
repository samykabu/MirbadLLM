using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using MirbadLLM.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace MirbadLLM.Router;

internal static class SpeechProxy
{
    internal static Uri? Endpoint(HttpContext context) =>
        context.RequestServices.GetRequiredService<IOptions<RouterOptions>>().Value.SpeechEndpoint;

    internal static async Task<bool> ReadyAsync(HttpContext context, Uri endpoint, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(2));
        using var client = context.RequestServices.GetRequiredService<IHttpClientFactory>().CreateClient("speech");
        try
        {
            using var response = await client.GetAsync(new Uri(endpoint, "/health"), timeout.Token);
            return response.IsSuccessStatusCode;
        }
        catch (Exception e) when (e is HttpRequestException || (e is OperationCanceledException && !ct.IsCancellationRequested))
        {
            return false;
        }
    }

    internal static async Task ForwardAsync(HttpContext context, Uri endpoint, string path, ArraySegment<byte> body,
        IHttpClientFactory factory, CancellationToken ct)
    {
        bool asr = path == "audio/transcriptions";
        if (!HttpMethods.IsPost(context.Request.Method) ||
            !MediaTypeHeaderValue.TryParse(context.Request.ContentType, out var type) ||
            !string.Equals(type.MediaType, asr ? "multipart/form-data" : "application/json", StringComparison.OrdinalIgnoreCase))
        {
            await OpenAiError.WriteAsync(context, 400, "Invalid audio request.", "invalid_request_error", "invalid_audio");
            return;
        }

        if (body.Count > (asr ? 6 * 1024 * 1024 : 32 * 1024))
        {
            await OpenAiError.WriteAsync(context, 413, "Audio request too large.", "invalid_request_error", "request_too_large");
            return;
        }

        var services = context.RequestServices;
        var node = services.GetRequiredService<IOptions<RouterOptions>>().Value.SpeechNodeId;
        if (services.GetService<IMaintenanceMode>()?.Active.Any(w => w.IsGlobal || (node != null && w.NodeId == node)) == true)
        {
            await OpenAiError.WriteAsync(context, 503, "Speech node in maintenance.", "server_error", "speech_unavailable");
            return;
        }

        var stats = services.GetRequiredService<RouterStats>();
        string name = asr ? "qwen3-asr-0.6b" : "harf-arabic";
        using var client = factory.CreateClient("speech");
        using var content = new ByteArrayContent(body.Array!, body.Offset, body.Count);
        content.Headers.ContentType = type;
        stats.RequestStarted(name);
        bool completed = false;
        try
        {
            var uri = new Uri(endpoint, "/v1/" + path);
            using var first = await client.PostAsync(uri, content, ct);
            using var retry = first.StatusCode == HttpStatusCode.Conflict && !string.IsNullOrWhiteSpace(node) &&
                services.GetService<IRoomMaker>() is { } rooms &&
                double.TryParse(await first.Content.ReadAsStringAsync(ct), CultureInfo.InvariantCulture, out var missing) &&
                await rooms.TryMakeRoomForSpeechAsync(node, missing, ct)
                ? await client.PostAsync(uri, content, ct) : null;
            var response = retry ?? first;
            if (response.StatusCode == HttpStatusCode.Conflict)
            {
                await OpenAiError.WriteAsync(context, 503, "Insufficient speech memory.", "server_error", "speech_unavailable");
                return;
            }

            if ((int)response.StatusCode is >= 400 and < 500)
            {
                await OpenAiError.WriteAsync(context, 400, "Check model, voice, language and audio format.",
                    "invalid_request_error", "invalid_audio");
                return;
            }

            string expected = asr ? "application/json" : "audio/wav";
            if (response.IsSuccessStatusCode && response.Content.Headers.ContentType?.MediaType == expected)
            {
                context.Response.ContentType = expected;
                context.Response.Headers.CacheControl = "no-store";
                await response.Content.CopyToAsync(context.Response.Body, ct);
                completed = true;
                return;
            }
        }
        catch (Exception e) when (e is HttpRequestException || (e is OperationCanceledException && !ct.IsCancellationRequested))
        {
            if (context.Response.HasStarted) throw;
        }
        finally
        {
            stats.RequestCompleted(name, !completed);
        }

        await OpenAiError.WriteAsync(context, 503, "Speech worker unavailable.", "server_error", "speech_unavailable");
    }
}
