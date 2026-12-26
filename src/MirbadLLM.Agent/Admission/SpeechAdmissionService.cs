using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MirbadLLM.Agent.Abstractions;
using MirbadLLM.Agent.Contracts;

namespace MirbadLLM.Agent.Admission;

/// <summary>Poll the fixed private worker so no new agent listener or client credential is needed.</summary>
internal sealed partial class SpeechAdmissionService(AgentOptions options, AgentMemoryModel memory,
    IReservationManager reservations, ILogger<SpeechAdmissionService> logger) : BackgroundService
{
    internal sealed record Ticket(Guid Id, string Key);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (memory.IsDiscrete)
        {
            Unsupported(logger);
            return;
        }

        using var client = new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = false, UseProxy = false, UseCookies = false, ConnectTimeout = TimeSpan.FromSeconds(3),
        }) { BaseAddress = options.SpeechEndpoint, MaxResponseContentBufferSize = 4096 };
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var response = await client.GetAsync("/scheduler/next", stoppingToken).ConfigureAwait(false);
                response.EnsureSuccessStatusCode();
                if (response.StatusCode == HttpStatusCode.NoContent) continue;
                var ticket = await response.Content.ReadFromJsonAsync<Ticket>(stoppingToken).ConfigureAwait(false)
                    ?? throw new InvalidDataException();
                await AdmitAsync(ticket, client, reservations, options.MemoryReserveGiB, stoppingToken).ConfigureAwait(false);
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested)
            {
                Unavailable(logger, e);
                await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken).ConfigureAwait(false);
            }
        }
    }

    internal static async Task AdmitAsync(Ticket ticket, HttpClient client, IReservationManager manager,
        double reserve, CancellationToken ct)
    {
        // Allow for CUDA initialization and inference workspace in addition to the weights.
        double budget = ticket.Key switch
        {
            "qwen3-asr-0.6b" => 3,
            "harf-sy" or "harf-sa" => 4,
            _ => throw new InvalidDataException(),
        };
        string id = Guid.NewGuid().ToString("N");
        var result = await manager.TryReserveAsync(new StartReservationRequest
        {
            OperationId = id,
            ModelId = "speech-" + ticket.Key,
            Admission = new AdmissionRequest { BudgetGiB = budget, ReserveGiB = reserve },
        }, ct).ConfigureAwait(false);
        if (result.Outcome == ReservationOutcome.StartConflict)
        {
            // The worker offers the same ticket again until its deadline.
            await Task.Delay(TimeSpan.FromMilliseconds(250), ct).ConfigureAwait(false);
            return;
        }

        bool allow = result.Outcome == ReservationOutcome.Reserved;
        try
        {
            var details = result.Error?.ReadDetails<AdmissionRefusedDetails>();
            double missing = details is null ? 0 : Math.Max(0, details.NeedGiB - details.FreeGiB);
            string url = FormattableString.Invariant($"/scheduler/decision/{ticket.Id:D}?allow={allow}&missing={missing}");
            using var response = await client.PostAsync(url, null, ct).ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.Conflict) response.EnsureSuccessStatusCode();
        }
        finally
        {
            if (allow) await manager.ReleaseAsync(id, CancellationToken.None).ConfigureAwait(false);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Speech admission failed. Retrying the private worker.")]
    private static partial void Unavailable(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Speech admission requires a unified-memory node.")]
    private static partial void Unsupported(ILogger logger);
}
