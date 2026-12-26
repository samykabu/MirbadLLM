using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MirbadLLM.Router;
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

    [Fact]
    public async Task SpeechPreferencesPersistAndProtectAgainstIdlePressureAndStaleStops()
    {
        var folder = Directory.CreateTempSubdirectory("speech-settings-");
        try
        {
            var host = Options.Create(new MirbadLLMOptions { DataPath = folder.FullName });
            var router = Options.Create(new RouterOptions { SpeechNodeId = "pc", SpeechEndpoint = new Uri("http://worker/") });
            var epoch = Guid.NewGuid();
            bool sy = true, sa = true, refuse = false;
            int starts = 0;
            using var handler = new FakeUpstreamHandler
            {
                Handler = (req, _) =>
                {
                    string path = req.RequestUri!.AbsolutePath;
                    if (path == "/scheduler/state")
                    {
                        var state = new List<object>();
                        if (sy) state.Add(new { key = "harf-sy", epoch, gib = 1.9, age = 120, busy = false });
                        if (sa) state.Add(new { key = "harf-sa", epoch, gib = 1.9, age = 120, busy = false });
                        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(state) });
                    }
                    if (path == "/scheduler/load/harf-sy")
                    {
                        starts++;
                        if (refuse) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Conflict));
                        sy = true;
                    }
                    else if (path == $"/scheduler/unload/harf-sa/{epoch:D}") sa = false;
                    else if (path == $"/scheduler/unload/harf-sy/{epoch:D}") sy = false;
                    else throw new InvalidOperationException(path);
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
                },
            };
            var services = new ServiceCollection();
            services.AddHttpClient("speech").ConfigurePrimaryHttpMessageHandler(() => handler);
            using var provider = services.BuildServiceProvider();
            var factory = provider.GetRequiredService<IHttpClientFactory>();
            using var service = new SpeechMemory(router, factory, TimeProvider.System, host);
            var inventory = await service.InventoryAsync(Ct);
            var first = inventory.Single(c => c.Voice == "sy");
            var second = inventory.Single(c => c.Voice == "sa");
            using (RoleGate.Enter(UserRole.Viewer))
                await Assert.ThrowsAsync<RoleRequiredException>(() => service.SavePolicyAsync(first, new(1), "test", Ct));
            Assert.NotNull(await service.SavePolicyAsync(first, new(0), "test", Ct));
            Assert.Null(await service.SavePolicyAsync(first, new(2, true), "test", Ct));
            Assert.NotNull(await service.SavePolicyAsync(first, new(3), "test", Ct));
            Assert.Null(await service.SavePolicyAsync(second, new(1), "test", Ct));
            Assert.False(await service.UnloadAsync(first.Resident!, Ct));
            Assert.False(await service.UnloadAsync(second.Resident!, Ct));
            Assert.NotNull(await service.ChangeAsync(first, false, "test", Ct));
            Assert.Equal("harf-sa", Assert.Single(await service.ListAsync(Ct)).Model.ModelPath);
            var room = new RoomMaker(new FakeModelRegistry(), new SwapRuntime(), new SwapUse(),
                NullLogger<RoomMaker>.Instance, speech: service);
            Assert.False(await room.TryMakeRoomForSpeechAsync("pc", 3, Ct));
            Assert.True(sy && sa);

            using var restarted = new SpeechMemory(router, factory, TimeProvider.System, host);
            using var sweep = new IdleStopService(new FakeModelRegistry(), new SwapRuntime(), new SwapUse(),
                NullLogger<IdleStopService>.Instance, speech: restarted);
            await sweep.SweepAsync(Ct);
            Assert.True(sy);
            Assert.False(sa);
            Assert.Equal(0, starts);
            sy = false;
            refuse = true;
            await sweep.SweepAsync(Ct);
            Assert.False(sy);
            refuse = false;
            await sweep.SweepAsync(Ct);
            Assert.True(sy);
            Assert.Equal(2, starts);
            var after = await restarted.InventoryAsync(Ct);
            Assert.Equal(5, after.Single(c => c.Voice is null).Definition.IdleStopMinutes);
            var pinned = after.Single(c => c.Voice == "sy");
            Assert.Null(pinned.Definition.IdleStopMinutes);
            Assert.False(pinned.Definition.StopToMakeRoom);
            Assert.Equal(2, pinned.Policy.IdleMinutes);
            Assert.Null(await restarted.SavePolicyAsync(pinned, pinned.Policy with { KeepLoaded = false }, "test", Ct));
            await sweep.SweepAsync(Ct);
            Assert.False(sy);
            var stopped = (await restarted.InventoryAsync(Ct)).Single(c => c.Voice == "sy");
            Assert.Null(await restarted.SavePolicyAsync(stopped, new(KeepLoaded: true), "test", Ct));
            Assert.True(sy);
            Assert.Equal(3, starts);
            File.WriteAllText(Path.Combine(folder.FullName, "speech-policies.json"), "{");
            using var invalid = new SpeechMemory(router, factory, TimeProvider.System, host);
            Assert.Empty(await invalid.ListAsync(Ct));
            Assert.NotNull(await invalid.SavePolicyAsync(stopped, new(), "test", Ct));
        }
        finally { folder.Delete(recursive: true); }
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
