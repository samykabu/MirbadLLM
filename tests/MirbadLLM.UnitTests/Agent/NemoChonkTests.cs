using System.Net;
using System.Text;
using System.Text.Json;
using MirbadLLM.Agent.Contracts;
using MirbadLLM.Agent.Storage;
using MirbadLLM.UnitTests.Orchestration.Fakes;

namespace MirbadLLM.UnitTests.Agent;

public sealed class NemoChonkTests
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public async Task StagingVerifiesBeforeAndAfterBuildAndCleansUp(bool cached, bool fail)
    {
        int jobs = 0, removed = 0;
        var http = new FakeHttpMessageHandler();
        static HttpResponseMessage Reply(string body) => new(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        http.Handler = req =>
        {
            var path = req.RequestUri!.AbsolutePath;
            if (path.StartsWith("/images/", StringComparison.Ordinal)) return Reply("""{"Id":"pinned"}""");
            if (path == "/volumes/create")
                return Reply("""{"Driver":"local","Labels":{"org.opencontainers.image.revision":"32e087d24ca4fac4c1f20ffdad836a561830d492"}}""");
            if (path == "/containers/create")
            {
                jobs++;
                return Reply("""{"Id":"helper"}""");
            }
            if (path == "/containers/helper/start") return Reply("{}");
            if (path == "/containers/helper/logs")
            {
                byte[] payload = Encoding.UTF8.GetBytes("mirbad-nemochonk-sha256=" + new string('a', 64) + "\n");
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent([1, 0, 0, 0, 0, 0, 0, (byte)payload.Length, .. payload]),
                };
            }
            if (path == "/containers/helper/json")
            {
                int exit = cached || jobs == 2 || jobs == 3 && !fail ? 0 : 1;
                return Reply(JsonSerializer.Serialize(new { State = new { Status = "exited", ExitCode = exit } }));
            }
            Assert.Equal(HttpMethod.Delete, req.Method);
            Assert.Equal("/containers/helper", path);
            removed++;
            return Reply("{}");
        };
        using var client = new HttpClient(http) { BaseAddress = new Uri("http://docker/") };
        var dir = Directory.CreateTempSubdirectory();
        Task Stage() => new DockerImageClient(client).PrepareNemoChonkAsync(dir.FullName, _ => { }, TestContext.Current.CancellationToken);
        try
        {
            if (fail) await Assert.ThrowsAsync<ImagePullFailedException>(Stage);
            else await Stage();
            var receipt = Path.Combine(dir.FullName, NemoChonkRecipe.Volume + ".sha256");
            Assert.Equal(!cached && !fail, File.Exists(receipt));
            if (File.Exists(receipt)) Assert.Equal(new string('a', 64), await File.ReadAllTextAsync(receipt, TestContext.Current.CancellationToken));
        }
        finally { dir.Delete(true); }
        Assert.Equal(cached ? 1 : 3, jobs);
        Assert.Equal(jobs, removed);
        var commands = http.RequestBodies.Where(x => x.Contains("Entrypoint", StringComparison.OrdinalIgnoreCase))
            .Select(x => JsonSerializer.Deserialize<JsonElement>(x)).ToArray();
        Assert.Equal(jobs, commands.Length);
        Assert.Contains(NemoChonkRecipe.Volume + ":/opt/nemo:ro", commands[0].ToString());
        Assert.Contains(NemoChonkRecipe.Pinned, commands[0].ToString());
        if (!cached)
        {
            Assert.Contains("nemochonk-cuda-serve", commands[1].ToString());
            Assert.Contains(NemoChonkRecipe.Volume + ":/dest", commands[1].ToString());
        }
    }
}
