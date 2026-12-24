using System.Net;
using System.Text.RegularExpressions;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using MirbadLLM.Web;

namespace MirbadLLM.UnitTests.Auth;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// Sign in and Admin profile as states of their pages (redesign changes.md 1.33 to 1.37), against the real app
/// (<see cref="AuthWebFactory"/>): what each refusal sends the browser to and what the page then shows, and the
/// promises that must not get weaker on the way: the limit on tries, the antiforgery check, "changing the password
/// ends every session", no hint of how close a wrong password was, no redirect to another site through the address
/// to return to, and nothing secret in an address.
/// </summary>
public sealed partial class SignInPagesTests
{
    private const string Password = "correct-password";
    private const string NewPassword = "a-new-long-password";

    private static readonly string[] AddressKeys = ["state", "until", "returnUrl"];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static HttpClient Client(AuthWebFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static async Task<string> TokenAsync(HttpClient client, string page)
    {
        string html = await client.GetStringAsync(page, Ct);
        var match = Token().Match(html);
        Assert.True(match.Success, $"No antiforgery token in {page}");
        return match.Groups[1].Value;
    }

    private static FormUrlEncodedContent Form(params (string Name, string Value)[] fields) =>
        new(fields.Select(f => new KeyValuePair<string, string>(f.Name, f.Value)));

    private static async Task<string> SignInAsync(HttpClient client, string password, string? returnUrl = null)
    {
        string token = await TokenAsync(client, "/login");
        using var response = await client.PostAsync("/login/submit",
            Form(("__RequestVerificationToken", token), ("password", password), ("returnUrl", returnUrl ?? "")), Ct);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response.Headers.Location!.OriginalString;
    }

    private static async Task<string> ChangeAsync(HttpClient client, string current, string next, string confirm, string? token = null)
    {
        token ??= await TokenAsync(client, "/profile");
        using var response = await client.PostAsync("/profile/password",
            Form(("__RequestVerificationToken", token), ("current", current), ("next", next), ("confirm", confirm)), Ct);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response.Headers.Location!.OriginalString;
    }

    private static async Task<bool> SignedInAsync(HttpClient client)
    {
        using var api = await client.GetAsync("/api/models", Ct);
        return api.StatusCode == HttpStatusCode.OK;
    }

    // An address carries the state word, the end of a pause and the address to return to, and nothing else.
    private static void AssertNothingSecret(string location, params string[] secrets)
    {
        foreach (string secret in secrets)
        {
            Assert.DoesNotContain(secret, location, StringComparison.OrdinalIgnoreCase);
        }

        var query = QueryHelpers.ParseQuery(new Uri("http://x" + location).Query);
        Assert.All(query.Keys, key => Assert.Contains(key, AddressKeys));
    }

    // ---------- The address to return to ----------

    [Theory]
    [InlineData("/", true)]
    [InlineData("/models/example-8b/overview?tab=1", true)]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("models", false)]
    [InlineData("https://evil.example/", false)]
    [InlineData("//evil.example/", false)]
    [InlineData("/\\evil.example/", false)]
    [InlineData("/\t/evil.example/", false)]
    [InlineData("/a\r\nSet-Cookie: x=1", false)]
    public void OnlyAnAddressOfThisConsole_IsLocal(string? address, bool local) =>
        Assert.Equal(local, LocalAddress.Is(address));

    [Theory]
    [InlineData("https://evil.example/")]
    [InlineData("//evil.example/")]
    [InlineData("/\\evil.example/")]
    [InlineData("/\t/evil.example/")]
    public async Task SignIn_NeverLeadsToAnotherSite_ThroughTheAddressToReturnTo(string returnUrl)
    {
        using var factory = new AuthWebFactory();
        using var client = Client(factory);

        // Wrong password first: the address is dropped on the way back to the page, not carried along.
        Assert.Equal("/login?state=wrong", await SignInAsync(client, "wrong-password", returnUrl));
        // The page itself, opened with such an address, neither prints it nor puts it in its form.
        string html = await client.GetStringAsync("/login?returnUrl=" + Uri.EscapeDataString(returnUrl), Ct);
        Assert.DoesNotContain("evil.example", html, StringComparison.Ordinal);
        // And the right password leads to the Overview.
        Assert.Equal("/", await SignInAsync(client, Password, returnUrl));
    }

    [Fact]
    public async Task SignIn_KeepsALocalAddressToReturnTo_AcrossAWrongPassword_AndPrintsItEscaped()
    {
        using var factory = new AuthWebFactory();
        using var client = Client(factory);
        const string Address = "/models/x<script>alert(1)</script>/settings?tab=\"a\"";

        string wrong = await SignInAsync(client, "wrong-password", Address);
        var query = QueryHelpers.ParseQuery(new Uri("http://x" + wrong).Query);
        Assert.Equal(("wrong", Address), (query["state"].ToString(), query["returnUrl"].ToString()));

        // Sent here by a page that needs a session: the page names the address, as text.
        string html = await client.GetStringAsync("/login?returnUrl=" + Uri.EscapeDataString(Address), Ct);
        Assert.Contains("data-testid=\"login-out\"", html, StringComparison.Ordinal);
        Assert.Contains("x&lt;script&gt;alert(1)&lt;/script&gt;", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>alert(1)", html, StringComparison.Ordinal);

        Assert.Equal(Address, await SignInAsync(client, Password, Address));
    }

    // ---------- A wrong password ----------

    [Fact]
    public async Task AWrongPassword_GetsTheSameAnswer_HoweverCloseItWas()
    {
        using var factory = new AuthWebFactory();
        using var client = Client(factory);

        string near = await SignInAsync(client, Password[..^1]);
        string far = await SignInAsync(client, "x");
        string empty = await SignInAsync(client, "");

        Assert.Equal("/login?state=wrong", near);
        Assert.Equal(near, far);
        Assert.Equal(near, empty);
        AssertNothingSecret(near, Password[..^1]);

        string html = await client.GetStringAsync(near, Ct);
        Assert.Contains("data-testid=\"login-error\"", html, StringComparison.Ordinal);
        Assert.Contains("Wrong password.", html, StringComparison.Ordinal);
        Assert.False(await SignedInAsync(client));
    }

    // ---------- A form that expired ----------

    [Fact]
    public async Task AnExpiredSignInForm_IsItsOwnState_AndTheRightPasswordDoesNotSignIn()
    {
        using var factory = new AuthWebFactory();
        using var client = Client(factory);

        using var response = await client.PostAsync("/login/submit",
            Form(("__RequestVerificationToken", "not-a-token"), ("password", Password), ("returnUrl", "/nodes")), Ct);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        string location = response.Headers.Location!.OriginalString;
        Assert.Equal("/login?state=expired&returnUrl=%2Fnodes", location);
        AssertNothingSecret(location, Password);
        Assert.False(await SignedInAsync(client));

        string html = await client.GetStringAsync(location, Ct);
        Assert.Contains("data-testid=\"login-expired\"", html, StringComparison.Ordinal);
        // Reload opens the page afresh and keeps the address to return to; the button is off and says why.
        Assert.Matches(ReloadLink(), html);
        Assert.Matches(SubmitOff(), html);
        Assert.Contains("Off until the page is reloaded.", html, StringComparison.Ordinal);
    }

    // ---------- Too many tries ----------

    [Fact]
    public async Task TooManyTries_PauseSignIn_WithTheTimeLeft_AndThePageTurnsItsButtonOff()
    {
        using var factory = new AuthWebFactory();
        using var client = Client(factory);
        string token = await TokenAsync(client, "/login");
        for (int i = 0; i < AdminPasswordGuard.PermitLimit; i++)
        {
            using var wrong = await client.PostAsync("/login/submit",
                Form(("__RequestVerificationToken", token), ("password", "wrong-password"), ("returnUrl", "")), Ct);
        }

        using var response = await client.PostAsync("/login/submit",
            Form(("__RequestVerificationToken", token), ("password", Password), ("returnUrl", "/nodes")), Ct);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        string location = response.Headers.Location!.OriginalString;
        AssertNothingSecret(location, Password);
        var query = QueryHelpers.ParseQuery(new Uri("http://x" + location).Query);
        Assert.Equal("limit", query["state"]);
        Assert.Equal("/nodes", query["returnUrl"]);
        int left = SignInPages.SecondsLeft(query["until"], DateTimeOffset.UtcNow);
        Assert.InRange(left, 1, 60);

        using var page = await client.GetAsync(location, Ct);
        Assert.Equal(HttpStatusCode.TooManyRequests, page.StatusCode);
        string html = await page.Content.ReadAsStringAsync(Ct);
        Assert.Contains("data-testid=\"login-paused\"", html, StringComparison.Ordinal);
        Assert.Matches(Countdown(), html);
        Assert.Matches(SubmitOff(), html);
        Assert.Contains("Off until the pause ends; it turns on by itself.", html, StringComparison.Ordinal);
        Assert.False(await SignedInAsync(client));
    }

    [Fact]
    public async Task APauseThatIsOver_OrWasNeverSet_ShowsTheOrdinaryForm()
    {
        using var factory = new AuthWebFactory();
        using var client = Client(factory);
        long past = DateTimeOffset.UtcNow.AddMinutes(-5).ToUnixTimeSeconds();

        foreach (string address in new[] { $"/login?state=limit&until={past}", "/login?state=limit", "/login?state=limit&until=soon" })
        {
            using var page = await client.GetAsync(address, Ct);
            Assert.Equal(HttpStatusCode.OK, page.StatusCode);
            string html = await page.Content.ReadAsStringAsync(Ct);
            Assert.DoesNotContain("login-paused", html, StringComparison.Ordinal);
            Assert.DoesNotMatch(SubmitOff(), html);
        }
    }

    [Theory]
    [InlineData(null, 0)]
    [InlineData("", 0)]
    [InlineData("soon", 0)]
    [InlineData("-30", 0)]
    [InlineData("999", 0)]
    [InlineData("1030", 30)]
    [InlineData("1060", 60)]
    [InlineData("99999999999", 60)]
    public void TheTimeLeft_IsNeverNegative_AndNeverLongerThanARealPause(string? until, int expected) =>
        Assert.Equal(expected, SignInPages.SecondsLeft(until, DateTimeOffset.FromUnixTimeSeconds(1000)));

    private sealed class RejectedLease(TimeSpan? retryAfter) : RateLimitLease
    {
        public override bool IsAcquired => false;

        public override IEnumerable<string> MetadataNames => retryAfter is null ? [] : [MetadataName.RetryAfter.Name];

        public override bool TryGetMetadata(string metadataName, out object? metadata)
        {
            metadata = metadataName == MetadataName.RetryAfter.Name ? retryAfter : null;
            return metadata is not null;
        }
    }

    [Theory]
    [InlineData("POST", "/mcp")]
    [InlineData("GET", "/login/submit")]
    [InlineData("POST", "/login")]
    public async Task OnlyTheTwoPasswordForms_GetAPage_EveryOtherRejectedRequestKeepsThePlain429(string method, string path)
    {
        var http = new DefaultHttpContext();
        http.Request.Method = method;
        http.Request.Path = path;
        using var lease = new RejectedLease(TimeSpan.FromSeconds(20));

        Assert.Null(await SignInPages.PausedPageAsync(http, lease, Ct));
    }

    [Fact]
    public async Task ThePausedPage_OfThePasswordChange_IsAdminProfile_WithTheLimitersOwnWait()
    {
        var http = new DefaultHttpContext();
        http.Request.Method = "POST";
        http.Request.Path = "/profile/password";
        using var lease = new RejectedLease(TimeSpan.FromSeconds(20));

        string? page = await SignInPages.PausedPageAsync(http, lease, Ct);

        Assert.StartsWith("/profile?state=limit&until=", page, StringComparison.Ordinal);
        Assert.InRange(SignInPages.SecondsLeft(page!.Split("until=")[1], DateTimeOffset.UtcNow), 19, 21);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(20_000, false)]
    public async Task ThePausedPage_OfSignIn_KeepsTheAddressToReturnTo_ButDoesNotReadALargeRejectedBody(int padding, bool kept)
    {
        byte[] body = System.Text.Encoding.UTF8.GetBytes("returnUrl=%2Fmodels&pad=" + new string('x', padding));
        var http = new DefaultHttpContext();
        http.Request.Method = "POST";
        http.Request.Path = "/login/submit";
        http.Request.ContentType = "application/x-www-form-urlencoded";
        http.Request.ContentLength = body.Length;
        http.Request.Body = new MemoryStream(body);
        using var lease = new RejectedLease(TimeSpan.FromSeconds(20));

        string? page = await SignInPages.PausedPageAsync(http, lease, Ct);

        Assert.StartsWith("/login?state=limit&until=", page, StringComparison.Ordinal);
        Assert.Equal(kept, page!.EndsWith("&returnUrl=%2Fmodels", StringComparison.Ordinal));
    }

    // ---------- Sign out ----------

    [Fact]
    public async Task SignOut_EndsTheSession_AndSignInSaysSo_WithThePageToReturnTo()
    {
        using var factory = new AuthWebFactory();
        using var client = Client(factory);
        await SignInAsync(client, Password);
        Assert.True(await SignedInAsync(client));

        using var request = new HttpRequestMessage(HttpMethod.Post, "/logout");
        request.Headers.Referrer = new Uri(client.BaseAddress!, "/models?state=failed");
        using var response = await client.SendAsync(request, Ct);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        string location = response.Headers.Location!.OriginalString;
        Assert.Equal("/login?state=out&returnUrl=" + Uri.EscapeDataString("/models?state=failed"), location);
        Assert.False(await SignedInAsync(client));

        string html = await client.GetStringAsync(location, Ct);
        Assert.Contains("You are signed out", html, StringComparison.Ordinal);
        Assert.Contains("/models?state=failed", WebUtility.HtmlDecode(html), StringComparison.Ordinal);
        Assert.Equal("/models?state=failed", await SignInAsync(client, Password, "/models?state=failed"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("https://evil.example/models")]
    [InlineData("http://localhost/")]
    [InlineData("http://localhost/login?state=out")]
    public async Task SignOut_KeepsNoAddress_FromAnotherSite_OrThatLeadsNowhereNew(string? referrer)
    {
        using var factory = new AuthWebFactory();
        using var client = Client(factory);
        await SignInAsync(client, Password);

        using var request = new HttpRequestMessage(HttpMethod.Post, "/logout");
        request.Headers.Referrer = referrer is null ? null : new Uri(referrer);
        using var response = await client.SendAsync(request, Ct);

        Assert.Equal("/login?state=out", response.Headers.Location!.OriginalString);
        string html = await client.GetStringAsync("/login?state=out", Ct);
        Assert.Contains("After sign-in the Overview opens.", html, StringComparison.Ordinal);
    }

    // ---------- Admin profile: the password change ----------

    [Theory]
    [InlineData(Password, "short", "short", "length", "profile-error-next")]
    [InlineData("wrong-password", "short", "short", "length", "profile-error-next")]
    [InlineData(Password, NewPassword, "another-long-password", "nomatch", "profile-error-confirm")]
    [InlineData(Password, Password, Password, "same", "profile-error-next")]
    [InlineData("wrong-password", NewPassword, NewPassword, "wrong", "profile-error-current")]
    public async Task ARefusedPasswordChange_SaysWhyOnItsField_AndChangesNothing(string current, string next, string confirm, string state, string errorId)
    {
        using var factory = new AuthWebFactory();
        using var client = Client(factory);
        await SignInAsync(client, Password);

        string location = await ChangeAsync(client, current, next, confirm);

        Assert.Equal("/profile?state=" + state, location);
        AssertNothingSecret(location, current, next, confirm);
        string html = await client.GetStringAsync(location, Ct);
        var shown = ShownErrors().Matches(html).Select(m => m.Groups[1].Value).ToArray();
        Assert.Equal([errorId], shown);

        // The session and the password are as they were.
        Assert.True(await SignedInAsync(client));
        using var other = Client(factory);
        Assert.Equal("/", await SignInAsync(other, Password));
    }

    [Fact]
    public async Task AChangedPassword_EndsEverySession_AndSignInSaysItWasChanged()
    {
        using var factory = new AuthWebFactory();
        using var client = Client(factory);
        using var elsewhere = Client(factory);
        await SignInAsync(client, Password);
        await SignInAsync(elsewhere, Password);

        string location = await ChangeAsync(client, Password, NewPassword, NewPassword);

        Assert.Equal("/login?state=changed", location);
        AssertNothingSecret(location, Password, NewPassword);
        Assert.False(await SignedInAsync(client));
        Assert.False(await SignedInAsync(elsewhere));
        string html = await elsewhere.GetStringAsync(location, Ct);
        Assert.Contains("The admin password was changed", html, StringComparison.Ordinal);

        using var fresh = Client(factory);
        Assert.Equal("/login?state=wrong", await SignInAsync(fresh, Password));
        Assert.Equal("/", await SignInAsync(fresh, NewPassword));
    }

    [Fact]
    public async Task APasswordChange_NeedsASession_AndAFreshForm()
    {
        using var factory = new AuthWebFactory();
        using var anonymous = Client(factory);
        string anonymousToken = await TokenAsync(anonymous, "/login");

        using var refused = await anonymous.PostAsync("/profile/password",
            Form(("__RequestVerificationToken", anonymousToken), ("current", Password), ("next", NewPassword), ("confirm", NewPassword)), Ct);
        // No session: the request is turned away before the endpoint (to Sign in), and nothing changed.
        Assert.Equal(HttpStatusCode.Redirect, refused.StatusCode);
        Assert.Contains("/login", refused.Headers.Location!.OriginalString, StringComparison.Ordinal);

        using var client = Client(factory);
        await SignInAsync(client, Password);
        // A token made before sign-in is the stale form of a page left open.
        string location = await ChangeAsync(client, Password, NewPassword, NewPassword, token: "not-a-token");

        Assert.Equal("/profile?state=expired", location);
        string html = await client.GetStringAsync(location, Ct);
        Assert.Contains("data-testid=\"profile-expired\"", html, StringComparison.Ordinal);
        Assert.Contains("Off until the page is reloaded.", html, StringComparison.Ordinal);
        Assert.True(await SignedInAsync(client));
        using var other = Client(factory);
        Assert.Equal("/", await SignInAsync(other, Password));
    }

    [Fact]
    public async Task TooManyPasswordChanges_PauseOnAdminProfile_AndShareTheLimitWithSignIn()
    {
        using var factory = new AuthWebFactory();
        using var client = Client(factory);
        await SignInAsync(client, Password);
        string token = await TokenAsync(client, "/profile");
        // The sign-in above was the first try of this minute; four more fill it.
        for (int i = 1; i < AdminPasswordGuard.PermitLimit; i++)
        {
            Assert.Equal("/profile?state=wrong", await ChangeAsync(client, "wrong-password", NewPassword, NewPassword, token));
        }

        string location = await ChangeAsync(client, Password, NewPassword, NewPassword, token);

        Assert.StartsWith("/profile?state=limit&until=", location, StringComparison.Ordinal);
        AssertNothingSecret(location, Password, NewPassword);
        string html = await client.GetStringAsync(location, Ct);
        Assert.Contains("data-testid=\"profile-paused\"", html, StringComparison.Ordinal);
        Assert.Matches(Countdown(), html);
        Assert.Contains("Off until the pause ends; it turns on by itself.", html, StringComparison.Ordinal);
        // Nothing changed: the session holds and the old password is still the password.
        Assert.True(await SignedInAsync(client));
    }

    // ---------- Admin profile: the page ----------

    [Fact]
    public async Task AdminProfile_SignedIn_HasTheForm_SignOut_AndTheNameTheAuditLogUses()
    {
        using var factory = new AuthWebFactory();
        using var client = Client(factory);
        await SignInAsync(client, Password);

        string html = await client.GetStringAsync("/profile", Ct);
        html = html[html.IndexOf("data-testid=\"profile\"", StringComparison.Ordinal)..html.IndexOf("</main>", StringComparison.Ordinal)];

        Assert.Matches(PasswordForm(), html);
        Assert.Matches(SignOutForm(), html);
        Assert.Matches(AuditName(), html);
        Assert.Contains("Change password and sign out…", html, StringComparison.Ordinal);
        Assert.Contains("data-testid=\"reset-steps\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("profile-login-off", html, StringComparison.Ordinal);

        // A pause that is over, or a link made up with one, leaves the form as it is.
        string over = await client.GetStringAsync("/profile?state=limit&until=1", Ct);
        Assert.DoesNotContain("profile-paused", over, StringComparison.Ordinal);
        Assert.Contains("data-password-ask", over, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AdminProfile_WithAdminLoginOff_SaysWhatToSet_AndHasNoFormAndNoSignOut()
    {
        using var factory = new AuthWebFactory { AdminPassword = null };
        using var client = Client(factory);

        // The page's own part of the document: the shell around it has its own account menu.
        string html = await client.GetStringAsync("/profile", Ct);
        html = html[html.IndexOf("data-testid=\"profile\"", StringComparison.Ordinal)..html.IndexOf("</main>", StringComparison.Ordinal)];

        Assert.Contains("data-testid=\"profile-login-off\"", html, StringComparison.Ordinal);
        Assert.Contains("Admin login is off on this master", html, StringComparison.Ordinal);
        Assert.Matches(SettingToSet(), html);
        Assert.Contains("No sign-out: admin login is off", html, StringComparison.Ordinal);
        Assert.DoesNotMatch(PasswordForm(), html);
        Assert.DoesNotMatch(SignOutForm(), html);
        Assert.DoesNotContain("data-password-ask", html, StringComparison.Ordinal);
    }

    [GeneratedRegex("""name="__RequestVerificationToken" value="([^"]+)""")]
    private static partial Regex Token();

    [GeneratedRegex("""<a [^>]*href="login\?returnUrl=%2Fnodes"[^>]*data-testid="login-reload"[^>]*>|<a [^>]*data-testid="login-reload"[^>]*href="login\?returnUrl=%2Fnodes"[^>]*>""")]
    private static partial Regex ReloadLink();

    [GeneratedRegex("""<button[^>]*\sdisabled[^>]*data-testid="login-submit"|<button[^>]*data-testid="login-submit"[^>]*\sdisabled""")]
    private static partial Regex SubmitOff();

    [GeneratedRegex("""data-countdown="([1-9]|[1-5]\d|60)"\s""")]
    private static partial Regex Countdown();

    // An error element of the password form that is shown (the others are in the page, hidden and empty).
    [GeneratedRegex("""<span class="c-err" id="(profile-error-\w+)" role="alert" data-error-for""")]
    private static partial Regex ShownErrors();

    [GeneratedRegex("""<form [^>]*action="profile/password"[^>]*>\s*<input type="hidden" name="__RequestVerificationToken"\s""")]
    private static partial Regex PasswordForm();

    [GeneratedRegex("""<form method="post" action="logout"[^>]*>""")]
    private static partial Regex SignOutForm();

    [GeneratedRegex("""Set <code[^>]*>MirbadLLM__AdminPassword</code> on the master and restart MirbadLLM""")]
    private static partial Regex SettingToSet();

    [GeneratedRegex("""recorded as <span class="c-mono"[^>]*>admin:[0-9a-f]{12}</span>""")]
    private static partial Regex AuditName();
}
