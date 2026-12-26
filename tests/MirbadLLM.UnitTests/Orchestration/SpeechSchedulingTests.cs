using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using MirbadLLM.Agent.Admission;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.UnitTests.Agent.RuntimeOps;
using MirbadLLM.UnitTests.Orchestration.Fakes;
using MirbadLLM.UnitTests.Router.Fakes;

namespace MirbadLLM.UnitTests.Orchestration;

public sealed class SpeechSchedulingTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("harf-sy", 4, false)]
    [InlineData("harf-sa", 4, true)]
    [InlineData("qwen3-asr-0.6b", 3, false)]
    public async Task ReservesUntilWorkerFinishesAndNeverLoadsAfterRefusal(string key, double budget, bool refuse)
    {
        var manager = new FakeReservationManager(TimeProvider.System) { RefuseAdmission = refuse };
        using var handler = new FakeUpstreamHandler
        {
            Handler = (request, _) =>
            {
                Assert.Equal(refuse ? 0 : 1, manager.List().Count);
                Assert.Contains("allow=" + !refuse, request.RequestUri!.Query, StringComparison.Ordinal);
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
            },
        };
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://worker") };
        var ticket = new SpeechAdmissionService.Ticket(Guid.NewGuid(), key);
        await SpeechAdmissionService.AdmitAsync(ticket, client, manager, 8, Ct);
        var admission = Assert.Single(manager.Requests).Admission;
        Assert.Equal(budget, admission.BudgetGiB);
        Assert.Equal(8, admission.ReserveGiB);
        Assert.Empty(manager.List());
        handler.Handler = (_, _) => throw new HttpRequestException();
        await Assert.ThrowsAsync<HttpRequestException>(() => SpeechAdmissionService.AdmitAsync(ticket, client, manager, 8, Ct));
        Assert.Empty(manager.List());
    }

    private sealed class Audio(DateTimeOffset last) : ISpeechMemory
    {
        private readonly SpeechResident _voice = new(Swap.Model("harf-sy", budget: 2, idle: 5), last, Guid.NewGuid());
        public bool Unloaded { get; private set; }

        public Task<IReadOnlyList<SpeechResident>> ListAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<SpeechResident>>(Unloaded ? [] : [_voice]);

        public Task<bool> UnloadAsync(SpeechResident resident, CancellationToken ct)
        {
            Assert.Equal(_voice, resident);
            Unloaded = true;
            return Task.FromResult(true);
        }
    }

    [Fact]
    public async Task PressureUsesSharedLruAndDoesNotPartiallyEvict()
    {
        var audio = new Audio(DateTimeOffset.UtcNow.AddMinutes(-8));
        var registry = new FakeModelRegistry();
        var runtime = new SwapRuntime();
        var use = new SwapUse();
        var maker = new RoomMaker(registry, runtime, use, NullLogger<RoomMaker>.Instance, speech: audio);
        registry.Add(Swap.Model("wanted", room: false));
        var recent = Swap.Model("recent", budget: 3);
        registry.Add(recent);
        runtime.Set(recent.Id, ModelState.Ready);
        use.Last[recent.ServedName] = DateTimeOffset.UtcNow;
        Assert.False(await maker.TryMakeRoomForSpeechAsync("other", 1, Ct));
        Assert.False(await maker.TryMakeRoomForSpeechAsync("pc", 6, Ct));
        Assert.False(audio.Unloaded);
        Assert.True(await maker.TryMakeRoomAsync("wanted", Swap.Refusal(8, 6), Ct));
        Assert.True(audio.Unloaded);
        Assert.Empty(runtime.Stops);
        Assert.True(await maker.TryMakeRoomForSpeechAsync("pc", 2, Ct));
        Assert.Equal("recent", Assert.Single(runtime.Stops).Id);
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(6, true)]
    public async Task IdleLimitUsesActualLastUseAcrossControllerRestarts(int minutes, bool expected)
    {
        var audio = new Audio(DateTimeOffset.UtcNow.AddMinutes(-minutes));
        using var service = new IdleStopService(new FakeModelRegistry(), new SwapRuntime(), new SwapUse(),
            NullLogger<IdleStopService>.Instance, speech: audio);
        await service.SweepAsync(Ct);
        Assert.Equal(expected, audio.Unloaded);
    }
}
