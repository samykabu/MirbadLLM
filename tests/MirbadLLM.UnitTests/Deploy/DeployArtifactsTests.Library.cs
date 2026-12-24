using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Benchmarking;

namespace MirbadLLM.UnitTests.Deploy;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// DEMO_STATES=library (deploy/demo/demo.sh): the master's publisher talks to the fake portal the script starts on the
/// container's loopback (deploy/demo/portal.pl), never to Model Almanac, and that portal answers the publisher's calls as
/// the pages expect.
/// </summary>
public sealed partial class DeployArtifactsTests
{
    [Fact]
    public void DemoPublisher_PointsAtTheFakePortalOnLoopback_InEveryState()
    {
        string script = File.ReadAllText(RepoFile("deploy", "demo", "demo.sh")).ReplaceLineEndings("\n");
        string port = Regex.Match(script, @"^PORTAL_PORT=(\d+)$", RegexOptions.Multiline).Groups[1].Value;
        string origin = Regex.Match(script, @"^PORTAL=""([^""]+)""$", RegexOptions.Multiline).Groups[1].Value.Replace("$PORTAL_PORT", port, StringComparison.Ordinal);
        Assert.Equal($"http://127.0.0.1:{port}/", origin);
        // The master gets the origin and the credential on every start; the portal starts before the master, whatever the state.
        Assert.Contains("      MirbadLLM__Almanac__Origin=\"$PORTAL\" \\\n      MirbadLLM__Almanac__PublisherToken=\"$CREDENTIAL\" \\\n", script, StringComparison.Ordinal);
        Assert.Contains("\nstart portal perl \"$HERE/portal.pl\" \"$PORTAL_PORT\" \"$ROOT/portal\"\n", script, StringComparison.Ordinal);
        Assert.True(script.IndexOf("\nstart portal ", StringComparison.Ordinal) < script.IndexOf("\nif has recovery; then", StringComparison.Ordinal));

        // The publisher takes that origin (http is allowed on loopback only), so its calls go there; noportal leaves none.
        Assert.Equal($"127.0.0.1:{port}", Publisher(origin, "credential").Destination);
        Assert.Null(Publisher("", "credential").Destination);
        Assert.Contains("if has noportal; then PORTAL=\"\"; fi", script, StringComparison.Ordinal);
        Assert.Contains("if has library && ! has unpaired; then CREDENTIAL=", script, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DemoPortal_AnswersThePublishersCalls_FromItsFiles()
    {
        if (ReleaseBash() is not { } bash || (await RunAsync(bash, ["-c", "command -v perl"], [])).Exit != 0)
        {
            Assert.Skip("Runs deploy/demo/portal.pl: needs bash and perl (Linux, macOS, or Git for Windows).");
            return;
        }

        var ct = TestContext.Current.CancellationToken;
        string answers = Directory.CreateTempSubdirectory("mirbad-portal-").FullName;
        Guid live = Guid.NewGuid(), gone = Guid.NewGuid();
        await File.WriteAllTextAsync(Path.Combine(answers, Key("live")), $"{{\"id\":\"{live:D}\",\"withdrawn\":0}}\n", ct);
        await File.WriteAllTextAsync(Path.Combine(answers, Key("gone")), $"{{\"id\":\"{gone:D}\",\"withdrawn\":1}}\n", ct);
        await File.WriteAllTextAsync(Path.Combine(answers, Key("unreadable")), "503\n", ct);
        int port = FreePort();
        using var portal = Process.Start(new ProcessStartInfo(bash)
        {
            ArgumentList = { "-c", $"exec perl deploy/demo/portal.pl {port} '{answers.Replace('\\', '/')}'" },
            WorkingDirectory = RepoRoot(), UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
        })!;
        try
        {
            await WaitForPortAsync(port, ct);
            string origin = $"http://127.0.0.1:{port}/";
            var publisher = Publisher(origin, "demo-credential");

            // A status check: live, withdrawn, none, and one the portal does not answer (the page reads "Not checked").
            Assert.Equal(live, await publisher.FindPublicationAsync("live", ct));
            Assert.Null(await publisher.FindPublicationAsync("gone", ct));
            Assert.Null(await publisher.FindPublicationAsync("never", ct));
            var unreadable = await Assert.ThrowsAsync<HttpRequestException>(() => publisher.FindPublicationAsync("unreadable", ct));
            Assert.Equal(HttpStatusCode.ServiceUnavailable, unreadable.StatusCode);

            // Publish, then the status reads it; the same source again keeps its id; withdraw, then it reads none.
            var receipt = await publisher.PublishWithReceiptAsync("new", "{}", null, ct);
            Assert.Equal(receipt.Id, await publisher.FindPublicationAsync("new", ct));
            Assert.Equal(new Uri($"{origin}benchmarks/?result={receipt.Id:D}"), receipt.Link);
            Assert.Equal(receipt.Id, (await publisher.PublishWithReceiptAsync("new", "{}", null, ct)).Id);
            await publisher.WithdrawAsync(receipt.Id, ct);
            Assert.Null(await publisher.FindPublicationAsync("new", ct));

            // Unpaired (no configured credential): any invitation pairs and leaves the saved token a real pairing leaves.
            string data = Directory.CreateTempSubdirectory("mirbad-tokens-").FullName;
            using var tokens = new JsonTokenStore(Options.Create(new MirbadLLMOptions { DataPath = data }), new EphemeralDataProtectionProvider(), TimeProvider.System);
            var unpaired = Publisher(origin, null, tokens);
            Assert.False(await unpaired.IsConfiguredAsync(ct));
            await unpaired.PairAsync("demo-invitation-0000000000000000000000", ct);
            Assert.True(await unpaired.IsConfiguredAsync(ct));
            Assert.Equal([$"Almanac http://127.0.0.1:{port}"], (await tokens.ListAsync(ct)).Select(t => t.Name));
            Assert.Equal(live, await unpaired.FindPublicationAsync("live", ct));
        }
        finally
        {
            portal.Kill(entireProcessTree: true);
        }
    }

    private static AlmanacPublisher Publisher(string origin, string? credential, ITokenStore? tokens = null)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["MirbadLLM:Almanac:Origin"] = origin,
            ["MirbadLLM:Almanac:PublisherToken"] = credential,
        }).Build();
        var services = new ServiceCollection();
        services.AddHttpClient(AlmanacPublisher.ClientName);
        return new AlmanacPublisher(services.BuildServiceProvider().GetRequiredService<IHttpClientFactory>(), configuration, tokens);
    }

    /// <summary>The key the publisher asks the portal for, and the ledger's file name: SHA-256 of the source, lower hex.</summary>
    private static string Key(string source) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(source)));

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static async Task WaitForPortAsync(int port, CancellationToken ct)
    {
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                using var client = new TcpClient();
                await client.ConnectAsync(IPAddress.Loopback, port, ct);
                return;
            }
            catch (SocketException) when (attempt < 100)
            {
                await Task.Delay(100, ct);
            }
        }
    }
}
