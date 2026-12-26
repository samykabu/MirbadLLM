using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;

namespace MirbadLLM.Router;

internal sealed class SpeechMemory(IOptions<RouterOptions> settings, IHttpClientFactory factory,
    TimeProvider clock) : ISpeechMemory
{
    private sealed record Entry(string Key, Guid Epoch, double Gib, bool Busy, double Age);

    public async Task<IReadOnlyList<SpeechResident>> ListAsync(CancellationToken ct)
    {
        var options = settings.Value;
        if (options.SpeechEndpoint is not { } endpoint || string.IsNullOrWhiteSpace(options.SpeechNodeId)) return [];
        using var client = factory.CreateClient("speech");
        client.Timeout = TimeSpan.FromSeconds(3);
        try
        {
            var items = await client.GetFromJsonAsync<Entry[]>(new Uri(endpoint, "/scheduler/state"), ct).ConfigureAwait(false);
            return (items ?? []).Where(e => e is { Busy: false, Gib: > 0 and < 16, Age: >= 0 and < 315360000,
                    Key: "harf-sy" or "harf-sa" or "qwen3-asr-0.6b" })
                .DistinctBy(e => e.Key)
                .Select(e => new SpeechResident(new ModelDefinition
                {
                    Id = "speech-" + e.Key, ServedName = e.Key, ModelPath = e.Key,
                    Placement = new ModelPlacement(options.SpeechNodeId),
                    MemoryBudgetGiB = e.Gib, StopToMakeRoom = true,
                    IdleStopMinutes = options.SpeechIdleMinutes > 0 ? options.SpeechIdleMinutes : null,
                }, clock.GetUtcNow().AddSeconds(-e.Age), e.Epoch)).ToList();
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is HttpRequestException or JsonException or OperationCanceledException)
        {
            // An offline or older speech worker must never disable eviction of other models.
            return [];
        }
    }

    public async Task<bool> UnloadAsync(SpeechResident resident, CancellationToken ct)
    {
        using var client = factory.CreateClient("speech");
        client.Timeout = TimeSpan.FromSeconds(10);
        var uri = new Uri(settings.Value.SpeechEndpoint!, $"/scheduler/unload/{resident.Model.ModelPath}/{resident.Epoch:D}");
        try
        {
            using var response = await client.PostAsync(uri, null, ct).ConfigureAwait(false);
            return response.StatusCode == System.Net.HttpStatusCode.NoContent;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return false;
        }
    }
}
