using MirbadLLM.Core;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Web.Api;

namespace MirbadLLM.UnitTests.Auth;

#pragma warning disable CA1707 // MethodUnderTest_Scenario_ExpectedBehavior test naming style, used throughout this project.

/// <summary>
/// End-to-end auth tests against the real app composition (<see cref="AuthWebFactory"/>): login/logout,
/// the admin cookie, the login rate limiter, <c>/api/*</c> returning 401 JSON instead of a redirect, pages
/// redirecting to <c>/login</c>, and auth being disabled entirely when no admin password is configured.
/// </summary>
public sealed class AuthFlowTests
{
    private static readonly Regex AntiforgeryTokenPattern = new(
        """name="__RequestVerificationToken" value="([^"]+)""", RegexOptions.Compiled);

    private static readonly string[] OneModel = ["m"];

    private static async Task<string> GetAntiforgeryTokenAsync(HttpClient client, CancellationToken ct)
    {
        using var response = await client.GetAsync("/login", ct);
        response.EnsureSuccessStatusCode();
        string html = await response.Content.ReadAsStringAsync(ct);
        var match = AntiforgeryTokenPattern.Match(html);
        Assert.True(match.Success, $"Could not find an antiforgery token in the /login page: {html}");
        return match.Groups[1].Value;
    }

    private static FormUrlEncodedContent LoginForm(string token, string password, string? returnUrl = null) =>
        new(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["password"] = password,
            ["returnUrl"] = returnUrl ?? "",
        });

    [Fact]
    public async Task LoginWithCorrectPassword_ThenProtectedPageAndApiSucceed()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new AuthWebFactory { AdminPassword = "correct-password" };
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        string token = await GetAntiforgeryTokenAsync(client, ct);
        using var loginResponse = await client.PostAsync("/login/submit", LoginForm(token, "correct-password"), ct);
        Assert.Equal(HttpStatusCode.Redirect, loginResponse.StatusCode);
        Assert.Equal("/", loginResponse.Headers.Location?.ToString());

        using var api = await client.GetAsync("/api/models", ct);
        Assert.Equal(HttpStatusCode.OK, api.StatusCode);
    }

    [Fact]
    public async Task AutomaticAgentUpdates_RequireTheLogin_ButNoPasswordReentry()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new AuthWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var anonymous = await client.PutAsJsonAsync("/api/agent-updates/settings", new { automatic = true }, ct);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        var settings = factory.Services.GetRequiredService<MirbadLLM.Orchestration.Agents.AgentUpdateSettingsStore>();
        Assert.False(settings.Automatic);

        string token = await GetAntiforgeryTokenAsync(client, ct);
        using var login = await client.PostAsync("/login/submit", LoginForm(token, "correct-password"), ct);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);

        using var enabled = await client.PutAsJsonAsync("/api/agent-updates/settings", new { automatic = true }, ct);
        Assert.Equal(HttpStatusCode.OK, enabled.StatusCode);
        Assert.True(settings.Automatic);
        using var disabled = await client.PutAsJsonAsync("/api/agent-updates/settings", new { automatic = false }, ct);
        Assert.Equal(HttpStatusCode.OK, disabled.StatusCode);
        Assert.False(settings.Automatic);

        using var manual = await client.PostAsJsonAsync("/api/agent-updates", new { }, ct);
        Assert.Equal(HttpStatusCode.Accepted, manual.StatusCode);
    }

    [Fact]
    public async Task StableNames_AreListedSetAndDeletedThroughTheApi_Audited_AndServedByTheRouter()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new AuthWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var anonymous = await client.GetAsync("/api/stable-names", ct);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        string token = await GetAntiforgeryTokenAsync(client, ct);
        using var login = await client.PostAsync("/login/submit", LoginForm(token, factory.AdminPassword!), ct);
        var registry = factory.Services.GetRequiredService<IModelRegistry>();
        await registry.UpsertAsync(new ModelDefinition { Id = "m", ServedName = "m-served", ModelPath = "m" }, ct);

        using var empty = await client.PutAsJsonAsync("/api/stable-names/home", new { models = Array.Empty<string>() }, ct);
        using var clash = await client.PutAsJsonAsync("/api/stable-names/m-served", new { models = OneModel }, ct);
        using var saved = await client.PutAsJsonAsync("/api/stable-names/team/home", new { models = OneModel, mode = "balance", balancing = "roundRobin", keepConversation = false }, ct);

        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Contains("needs at least one model", await empty.Content.ReadAsStringAsync(ct), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, clash.StatusCode);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        using (var answer = System.Text.Json.JsonDocument.Parse(await saved.Content.ReadAsStringAsync(ct)))
        {
            Assert.Equal(("team/home", "Balance", "RoundRobin", false), (
                answer.RootElement.GetProperty("name").GetString(), answer.RootElement.GetProperty("mode").GetString(),
                answer.RootElement.GetProperty("balancing").GetString(), answer.RootElement.GetProperty("keepConversation").GetBoolean()));
            Assert.Equal("Nothing Ready: requests get 503", answer.RootElement.GetProperty("answersNow").GetString());
            Assert.Equal("m-served", answer.RootElement.GetProperty("targets")[0].GetProperty("servedName").GetString());
        }

        // One file in the data folder, and the real composition routes by it: the router answers for the name, and the
        // registry refuses a model that would take it.
        Assert.True(File.Exists(Path.Combine(factory.DataDir, MirbadLLM.Orchestration.StableNameStore.FileName)));
        using var list = await client.GetAsync("/api/stable-names", ct);
        Assert.Contains("\"team/home\"", await list.Content.ReadAsStringAsync(ct), StringComparison.Ordinal);
        using var one = await client.GetAsync("/api/stable-names/TEAM/HOME", ct);
        Assert.Equal(HttpStatusCode.OK, one.StatusCode);
        using var models = await client.GetAsync("/v1/models", ct);
        Assert.Contains("\"stable_name\":{\"mode\":\"balance\",\"models\":[\"m-served\"]}", await models.Content.ReadAsStringAsync(ct), StringComparison.Ordinal);
        using var chat = await client.PostAsJsonAsync("/v1/chat/completions", new { model = "team/home", messages = new[] { new { role = "user", content = "hi" } } }, ct);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, chat.StatusCode);
        Assert.Contains("No model behind 'team/home' is ready: m-served (Stopped).", await chat.Content.ReadAsStringAsync(ct), StringComparison.Ordinal);
        await Assert.ThrowsAsync<ArgumentException>(() => registry.UpsertAsync(new ModelDefinition { Id = "n", ServedName = "team/home", ModelPath = "n" }, ct));

        using var deleted = await client.DeleteAsync("/api/stable-names/team/home", ct);
        using var again = await client.DeleteAsync("/api/stable-names/team/home", ct);
        using var gone = await client.GetAsync("/api/stable-names/team/home", ct);
        Assert.Equal((HttpStatusCode.NoContent, HttpStatusCode.NotFound, HttpStatusCode.NotFound), (deleted.StatusCode, again.StatusCode, gone.StatusCode));

        var audit = await factory.Services.GetRequiredService<IAuditLog>().ReadAsync(new AuditQuery { Max = 50 }, ct);
        var lines = audit.Where(r => r.Action == AuditActions.StableNames).Reverse().ToArray();
        Assert.Equal(
            [("home", AuditResults.Refused), ("m-served", AuditResults.Refused), ("team/home", AuditResults.Succeeded), ("team/home", AuditResults.Succeeded)],
            lines.Select(r => (r.Target!, r.Result)));
        Assert.Equal("deleted", lines[^1].Detail);
        Assert.All(lines, r => Assert.StartsWith("admin:", r.Actor, StringComparison.Ordinal));
    }

    [Fact]
    public async Task PortalMutations_RejectAnonymousRequests_EvenWithTheAdminPasswordOrForgedUser()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new AuthWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        (string Method, string Path)[] actions =
        [
            ("POST", "/api/nodes/join-tokens"), ("DELETE", "/api/nodes/dgx"),
            ("POST", "/api/nodes/dgx/agent-update"), ("POST", "/api/agent-updates"),
            ("POST", "/api/nodes/dgx/approve"), ("POST", "/api/nodes/dgx/reject"),
            ("POST", "/api/nodes/dgx/drain"), ("POST", "/api/nodes/dgx/undrain"),
            ("POST", "/api/services/whitelist"), ("PATCH", "/api/services/whitelist/example"),
            ("POST", "/api/fencing/takeover"), ("POST", "/api/fencing/takeover/continue"),
            ("POST", "/api/models/example/move"), ("POST", "/api/models/example/move/force-commit"),
            ("POST", "/api/models/example/unplace"), ("DELETE", "/api/models/example"),
            ("PUT", "/api/stable-names/home"), ("DELETE", "/api/stable-names/home"),
        ];
        foreach (var (method, path) in actions)
        {
            using var request = new HttpRequestMessage(new HttpMethod(method), path)
            {
                Content = JsonContent.Create(new { password = factory.AdminPassword, confirm = "dgx", user = new { isAuthenticated = true } }),
            };
            using var response = await client.SendAsync(request, ct);
            Assert.True(response.StatusCode == HttpStatusCode.Unauthorized, $"{method} {path}: {response.StatusCode}");
        }
    }

    [Fact]
    public async Task NodeEnrollment_UsesTheLoginSession_WithoutSendingAPassword()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new AuthWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        string token = await GetAntiforgeryTokenAsync(client, ct);
        using var login = await client.PostAsync("/login/submit", LoginForm(token, factory.AdminPassword!), ct);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        using var created = await client.PostAsJsonAsync("/api/nodes/join-tokens", new { nodeId = "session-node" }, ct);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
    }

    [Fact]
    public async Task ExpiredSession_CannotAuthorizeAPortalMutation()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new AuthWebFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var scheme = Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationDefaults.AuthenticationScheme;
        var options = factory.Services.GetRequiredService<Microsoft.Extensions.Options.IOptionsMonitor<Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationOptions>>().Get(scheme);
        var ticket = new Microsoft.AspNetCore.Authentication.AuthenticationTicket(TestAdmin.User,
            new Microsoft.AspNetCore.Authentication.AuthenticationProperties
            {
                IssuedUtc = DateTimeOffset.UtcNow.AddDays(-8), ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(-1),
            }, scheme);
        client.DefaultRequestHeaders.Add("Cookie", $"{options.Cookie.Name}={options.TicketDataFormat.Protect(ticket)}");
        using var response = await client.PostAsJsonAsync("/api/nodes/join-tokens", new { nodeId = "expired-session", password = factory.AdminPassword }, ct);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task LoginWithCorrectPassword_HonoursReturnUrl()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new AuthWebFactory { AdminPassword = "correct-password" };
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        string token = await GetAntiforgeryTokenAsync(client, ct);
        using var loginResponse = await client.PostAsync("/login/submit", LoginForm(token, "correct-password", "/keys"), ct);

        Assert.Equal(HttpStatusCode.Redirect, loginResponse.StatusCode);
        Assert.Equal("/keys", loginResponse.Headers.Location?.ToString());
    }

    [Fact]
    public async Task LoginWithWrongPassword_RedirectsBackWithError_AndDoesNotAuthenticate()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new AuthWebFactory { AdminPassword = "correct-password" };
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        string token = await GetAntiforgeryTokenAsync(client, ct);
        using var loginResponse = await client.PostAsync("/login/submit", LoginForm(token, "wrong-password"), ct);

        Assert.Equal(HttpStatusCode.Redirect, loginResponse.StatusCode);
        // The wrong password is a state of the Sign in page (SignInPagesTests checks what the page then shows).
        Assert.Equal("/login?state=wrong", loginResponse.Headers.Location!.ToString());

        using var api = await client.GetAsync("/api/models", ct);
        Assert.Equal(HttpStatusCode.Unauthorized, api.StatusCode);
    }

    [Fact]
    public async Task LoginRateLimiter_BlocksTheSixthAttemptWithinAMinute()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new AuthWebFactory { AdminPassword = "correct-password" };
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        string token = await GetAntiforgeryTokenAsync(client, ct);

        for (int attempt = 1; attempt <= 5; attempt++)
        {
            using var response = await client.PostAsync("/login/submit", LoginForm(token, "wrong-password"), ct);
            Assert.Equal("/login?state=wrong", response.Headers.Location!.ToString());
        }

        // The sixth try is not let through to the endpoint, even with the right password: the limiter answers with the
        // Sign in page in its "too many tries" state, and that page keeps the limiter's status, 429.
        using var sixth = await client.PostAsync("/login/submit", LoginForm(token, "correct-password"), ct);
        Assert.Equal(HttpStatusCode.Redirect, sixth.StatusCode);
        string paused = sixth.Headers.Location!.ToString();
        Assert.StartsWith("/login?state=limit&until=", paused, StringComparison.Ordinal);

        using var page = await client.GetAsync(paused, ct);
        Assert.Equal(HttpStatusCode.TooManyRequests, page.StatusCode);

        using var api = await client.GetAsync("/api/models", ct);
        Assert.Equal(HttpStatusCode.Unauthorized, api.StatusCode);
    }

    [Fact]
    public async Task LogoutClearsTheCookie()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new AuthWebFactory { AdminPassword = "correct-password" };
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        string token = await GetAntiforgeryTokenAsync(client, ct);
        await client.PostAsync("/login/submit", LoginForm(token, "correct-password"), ct);

        using var apiBeforeLogout = await client.GetAsync("/api/models", ct);
        Assert.Equal(HttpStatusCode.OK, apiBeforeLogout.StatusCode);

        // Signed in, the account menu of every page holds Sign out, a POST to /logout, and no chip says login is off.
        string page = await client.GetStringAsync("/models", ct);
        Assert.Contains("<form method=\"post\" action=\"logout\">", page, StringComparison.Ordinal);
        Assert.Contains("data-testid=\"logout\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Admin login is off", page, StringComparison.Ordinal);

        await client.PostAsync("/logout", content: null, ct);

        using var apiAfterLogout = await client.GetAsync("/api/models", ct);
        Assert.Equal(HttpStatusCode.Unauthorized, apiAfterLogout.StatusCode);
    }

    [Fact]
    public async Task ApiWithoutCookie_Returns401Json_NotARedirect()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new AuthWebFactory { AdminPassword = "correct-password" };
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var response = await client.GetAsync("/api/models", ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("/api/backup/status")]
    [InlineData("/api/backup/download/some-token")]
    [InlineData("/api/backup/files/mirbadllm-backup-dgx-20261001-030000.json")]
    [InlineData("/backup")]
    public async Task BackupEndpointsAndPage_NeedTheAdminLogin(string path)
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new AuthWebFactory { AdminPassword = "correct-password" };
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var response = await client.GetAsync(path, ct);

        if (path.StartsWith("/api", StringComparison.Ordinal))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
        else
        {
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("/login", response.Headers.Location?.ToString(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task ProtectedPageWithoutCookie_RedirectsToLogin()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new AuthWebFactory { AdminPassword = "correct-password" };
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var response = await client.GetAsync("/", ct);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/login", response.Headers.Location?.ToString() ?? "", StringComparison.Ordinal);
    }

    [Fact]
    public async Task HealthzStaysOpenWithoutACookie()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new AuthWebFactory { AdminPassword = "correct-password" };
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var response = await client.GetAsync("/healthz", ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task AuthDisabled_NoAdminPassword_AllowsAnonymousAccessEverywhere()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new AuthWebFactory { AdminPassword = null };
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var page = await client.GetAsync("/", ct);
        using var api = await client.GetAsync("/api/models", ct);

        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Equal(HttpStatusCode.OK, api.StatusCode);

        string html = await page.Content.ReadAsStringAsync(ct);
        Assert.Contains("Admin login is off", html, StringComparison.Ordinal); // the top bar's chip, a link to Admin profile
    }

    [Fact]
    public async Task AuthDisabled_LoginStillRejectsBecauseThereIsNoPasswordToMatch()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new AuthWebFactory { AdminPassword = null };
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        string token = await GetAntiforgeryTokenAsync(client, ct);
        using var loginResponse = await client.PostAsync("/login/submit", LoginForm(token, "anything"), ct);

        Assert.Equal(HttpStatusCode.Redirect, loginResponse.StatusCode);
        Assert.Equal("/login?state=wrong", loginResponse.Headers.Location!.ToString());
    }

    // ---- The Ollama-compatible routes share the /api prefix with the admin API ----

    [Fact]
    public async Task OllamaRoutes_AreNotCapturedByTheAdminLogin_AndTheAdminApiStaysBehindIt()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new AuthWebFactory { AdminPassword = "correct-password" };
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        // No API key exists, so /v1 is open; the Ollama routes follow that rule and need no admin cookie.
        using var tags = await client.GetAsync("/api/tags", ct);
        Assert.Equal(HttpStatusCode.OK, tags.StatusCode);
        Assert.Contains("\"models\"", await tags.Content.ReadAsStringAsync(ct), StringComparison.Ordinal);
        using var version = await client.GetAsync("/api/version", ct);
        Assert.Equal(HttpStatusCode.OK, version.StatusCode);
        using var chat = await client.PostAsJsonAsync("/api/chat", new { model = "nobody", messages = new[] { new { role = "user", content = "hi" } } }, ct);
        Assert.Equal(HttpStatusCode.NotFound, chat.StatusCode);
        Assert.Contains("\"error\":\"Model 'nobody' is not registered.\"", await chat.Content.ReadAsStringAsync(ct), StringComparison.Ordinal);

        // Every admin group under /api still answers 401 without the login.
        foreach (string path in new[]
                 {
                     "/api/models", "/api/status", "/api/jobs", "/api/keys", "/api/nodes", "/api/agent-updates", "/api/services",
                     "/api/fencing", "/api/backup/status", "/api/audit", "/api/releases", "/api/catalog",
                 })
        {
            using var admin = await client.GetAsync(path, ct);
            Assert.True(HttpStatusCode.Unauthorized == admin.StatusCode, $"{path} answered {admin.StatusCode} without the admin login.");
        }

        using var create = await client.PostAsJsonAsync("/api/models", new { id = "x" }, ct);
        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
    }

    [Fact]
    public async Task OllamaRoutes_NeedAnInferenceKey_WhenV1Does_AndTheAdminLoginIsNotOne()
    {
        var ct = TestContext.Current.CancellationToken;
        using var factory = new AuthWebFactory { AdminPassword = "correct-password" };
        factory.Settings["MirbadLLM:RequireApiKey"] = "true";
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var anonymous = await client.GetAsync("/api/tags", ct);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal("""{"error":"Missing or invalid API key."}""", await anonymous.Content.ReadAsStringAsync(ct));

        string token = await GetAntiforgeryTokenAsync(client, ct);
        using var login = await client.PostAsync("/login/submit", LoginForm(token, "correct-password"), ct);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        using var withCookie = await client.GetAsync("/api/tags", ct);
        Assert.Equal(HttpStatusCode.Unauthorized, withCookie.StatusCode);
        using var adminApi = await client.GetAsync("/api/models", ct);
        Assert.Equal(HttpStatusCode.OK, adminApi.StatusCode);

        var keys = factory.Services.GetRequiredService<MirbadLLM.Core.IApiKeyStore>();
        var metrics = await keys.CreateAsync("metrics", MirbadLLM.Core.ApiKeyScope.Metrics, ct);
        var inference = await keys.CreateAsync("ollama", MirbadLLM.Core.ApiKeyScope.Inference, ct);
        using var wrongScope = new HttpRequestMessage(HttpMethod.Get, "/api/tags");
        wrongScope.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", metrics.FullKey);
        using var refused = await client.SendAsync(wrongScope, ct);
        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);

        using var keyed = new HttpRequestMessage(HttpMethod.Get, "/api/tags");
        keyed.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", inference.FullKey);
        using var allowed = await client.SendAsync(keyed, ct);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }
}
