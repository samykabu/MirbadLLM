using MirbadLLM.Core;
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using MirbadLLM.UnitTests.Auth;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// Every address of the console on main still works on this build (phase 8 of option C, item 13). <see cref="MainPages"/>
/// is main's list: every <c>@page</c> of <c>src/MirbadLLM.Web</c> at origin/main 5df4000 (no <c>MapGet</c> or
/// <c>MapFallback</c> there serves a page), with a sample id for a parameter. Each still answers as a page; the ones whose
/// content moved send the browser to the new address with the query that still means something
/// (<see cref="MovedAddresses"/>). The list main to new address is in docs/design/2026-12-redesign/option-c/phase8/demo.md.
/// </summary>
public sealed class OldAddressTests(OldAddressTests.Host host) : IClassFixture<OldAddressTests.Host>
{
    /// <summary>One master for every address (Development, no password), as the shell tests use.</summary>
    public sealed class Host : IDisposable
    {
        private readonly AuthWebFactory _factory = new() { SignedInAs = UserRole.Admin };

        public HttpClient Client { get; }

        public Host() => Client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        public void Dispose()
        {
            Client.Dispose();
            _factory.Dispose();
        }
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static TheoryData<string> MainPages() =>
    [
        "/", "/access", "/access/keys", "/access/mcp", "/access/tokens", "/almanac-publisher", "/backup", "/benchmark-history",
        "/benchmark-history/fake-coder", "/benchmark-jobs", "/benchmarks", "/chat", "/connect", "/jobs", "/keys", "/login",
        "/models", "/models/fake-coder", "/models/fake-coder/benchmark", "/models/fake-coder/logs", "/models/fake-coder/overview",
        "/models/fake-coder/settings", "/models/fake-coder/tune", "/models/install", "/models/new", "/monitoring", "/nodes",
        "/nodes/dgx", "/not-found", "/profile", "/releases", "/scenario-reviews", "/scenarios", "/services",
    ];

    /// <summary>Main's addresses whose content lives elsewhere now, and where each one lands.</summary>
    public static TheoryData<string, string> MovedAddresses() => new()
    {
        // The Restore tab of Backup and restore is a page of its own (changes.md 7.1).
        { "/backup?tab=restore", "/restore" },
        // Monitoring was merged into the Overview on main already; its node and model come along, nothing else.
        { "/monitoring", "/" },
        { "/monitoring?node=dgx&model=fake-coder&range=1h", "/?node=dgx&model=fake-coder" },
        // The node page's earlier tabs: Models is on Overview, Recent commands under Operations, Certificates under Settings.
        { "/nodes/dgx?tab=models", "/nodes/dgx" },
        { "/nodes/dgx?tab=commands", "/nodes/dgx?tab=operations" },
        { "/nodes/dgx?tab=certificates", "/nodes/dgx?tab=settings" },
    };

    [Theory]
    [MemberData(nameof(MainPages))]
    public async Task EveryPageAddressOfMain_StillAnswers(string address)
    {
        using var response = await host.Client.GetAsync(address, Ct);

        Assert.NotEqual(HttpStatusCode.NotFound, response.StatusCode);
        Assert.True((int)response.StatusCode < 400, $"{address}: {(int)response.StatusCode}");
        if (response.Headers.Location is { } location)
        {
            // A page that sends the browser on (Monitoring; Sign in when no password is set) sends it to a page of the console.
            Assert.True(!location.IsAbsoluteUri || location.Host == host.Client.BaseAddress!.Host, $"{address} redirects off the console: {location}");
            Assert.DoesNotContain("not-found", location.OriginalString, StringComparison.Ordinal);
        }
    }

    [Theory]
    [MemberData(nameof(MovedAddresses))]
    public async Task AMovedAddress_RedirectsToItsNewPlace_WithTheQueryThatStillMeansSomething(string old, string target)
    {
        using var response = await host.Client.GetAsync(old, Ct);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(target, Local(response.Headers.Location!));

        using var landed = await host.Client.GetAsync(target, Ct);
        Assert.Equal(HttpStatusCode.OK, landed.StatusCode);
    }

    [Fact]
    public async Task AnAddressThatNeverExisted_IsNotFound()
    {
        // The control of the two theories above: the host does answer Not found.
        using var response = await host.Client.GetAsync("/no-such-page", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task TheDevelopmentSample_IsNotFound_InProduction()
    {
        // /dev/kit is the only development-only address; the demo (Development) shows it, a real master does not.
        using var factory = new AuthWebFactory { SignedInAs = UserRole.Admin };
        // Program reads the data path before the factory's app configuration applies; outside Development it would fall back
        // to /data (the Data Protection keys), which a CI user cannot create. Host settings reach Program in time.
        using var production = factory.WithWebHostBuilder(b => b.UseEnvironment("Production").UseSetting("MirbadLLM:DataPath", factory.DataDir));
        using var client = production.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var response = await client.GetAsync("/dev/kit", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain("data-testid=\"kit-sample\"", await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        // The keys went to the throwaway folder, not to /data (C:\data on Windows).
        Assert.True(Directory.Exists(Path.Combine(factory.DataDir, "dataprotection-keys")));
        using var development = await host.Client.GetAsync("/dev/kit", Ct);
        Assert.Contains("data-testid=\"kit-sample\"", await development.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    /// <summary>The address a redirect names, as a path with its query, whether it is written absolute or relative.</summary>
    private static string Local(Uri location) => location.IsAbsoluteUri ? location.PathAndQuery : location.OriginalString;
}
