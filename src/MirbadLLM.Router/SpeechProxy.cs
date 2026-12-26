using System.Net.Http.Headers;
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

        using var client = factory.CreateClient("speech");
        using var content = new ByteArrayContent(body.Array!, body.Offset, body.Count);
        content.Headers.ContentType = type;
        try
        {
            using var response = await client.PostAsync(new Uri(endpoint, "/v1/" + path), content, ct);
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
                return;
            }
        }
        catch (Exception e) when (e is HttpRequestException || (e is OperationCanceledException && !ct.IsCancellationRequested))
        {
            if (context.Response.HasStarted) throw;
        }

        await OpenAiError.WriteAsync(context, 503, "Speech worker unavailable.", "server_error", "speech_unavailable");
    }
}
