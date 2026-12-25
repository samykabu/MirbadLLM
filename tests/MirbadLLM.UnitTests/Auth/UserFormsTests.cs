using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Web;

namespace MirbadLLM.UnitTests.Auth;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>The forms around the users against the real app: first visit, forgot and set password, the email of Profile.</summary>
public sealed partial class UserFormsTests
{
    private const string NewPassword = "a-new-long-password";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static HttpClient Client(AuthWebFactory factory) => factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    // Opens the page, fills its form and sends it: the address the browser is sent to.
    private static async Task<string> SendAsync(HttpClient client, string page, string action, params (string Name, string Value)[] fields)
    {
        string html = await client.GetStringAsync(page, Ct);
        var token = Antiforgery().Match(html);
        Assert.True(token.Success, $"No form on {page}");
        using var form = new FormUrlEncodedContent([new("__RequestVerificationToken", token.Groups[1].Value), .. fields.Select(f => new KeyValuePair<string, string>(f.Name, f.Value))]);
        using var response = await client.PostAsync(action, form, Ct);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response.Headers.Location!.OriginalString;
    }

    private static Task<string> SignInAsync(HttpClient client, string name, string password) =>
        SendAsync(client, "/login", SignInForms.LoginPath, ("username", name), ("password", password));

    private static async Task<HttpStatusCode> ApiAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/models", Ct);
        return response.StatusCode;
    }

    [Fact]
    public async Task ANewMaster_AsksForTheFirstAdmin_Once_AndLetsNobodyInBefore()
    {
        using var factory = new AuthWebFactory { AdminPassword = null, SeedUsers = false };
        using var client = Client(factory);
        Assert.Equal(HttpStatusCode.Unauthorized, await ApiAsync(client));
        Assert.StartsWith("[", await client.GetStringAsync("/_blazor/initializers", Ct), StringComparison.Ordinal); // the sign-in pages load Blazor's script
        using (var circuit = await client.PostAsync("/_blazor/negotiate?negotiateVersion=1", null, Ct))
        {
            Assert.NotEqual(HttpStatusCode.OK, circuit.StatusCode);
        }

        using (var login = await client.GetAsync("/login", Ct))
        {
            Assert.EndsWith("/first-admin", login.Headers.Location!.OriginalString, StringComparison.Ordinal);
        }

        Assert.Equal("/first-admin?state=nomatch", await SendAsync(client, "/first-admin", SignInForms.FirstPath, ("username", "noor"), ("next", NewPassword), ("confirm", "x")));
        Assert.Equal("/first-admin?state=name", await SendAsync(client, "/first-admin", SignInForms.FirstPath, ("username", "n o"), ("next", NewPassword), ("confirm", NewPassword)));
        Assert.Equal("/", await SendAsync(client, "/first-admin", SignInForms.FirstPath, ("username", "noor"), ("email", ""), ("next", NewPassword), ("confirm", NewPassword)));
        Assert.Equal(HttpStatusCode.OK, await ApiAsync(client));

        using var late = Client(factory);
        using var page = await late.GetAsync("/first-admin", Ct);
        Assert.EndsWith("/login", page.Headers.Location!.OriginalString, StringComparison.Ordinal);
        Assert.Equal("/login", await SendAsync(late, "/login", SignInForms.FirstPath, ("username", "late"), ("next", NewPassword), ("confirm", NewPassword)));
        Assert.Equal("noor", Assert.Single(factory.Services.GetRequiredService<JsonUserStore>().List()).Name);
    }

    [Fact]
    public async Task ForgotPassword_AnswersEveryoneTheSame_AndItsLinkSetsThePasswordOnce()
    {
        var mail = new RecordingMail();
        using var factory = new AuthWebFactory { Mail = mail };
        using var client = Client(factory);

        string known = await SendAsync(client, "/forgot-password", SignInForms.ForgotPath, ("username", "viewer@example.test"));
        string unknown = await SendAsync(client, "/forgot-password", SignInForms.ForgotPath, ("username", "nobody@example.test"));
        Assert.Equal("/forgot-password?state=sent", known);
        Assert.Equal(known, unknown);
        Assert.Contains("data-testid=\"forgot-sent\"", await client.GetStringAsync(known, Ct), StringComparison.Ordinal);

        for (int i = 0; i < 100 && mail.Sent.Count == 0; i++)
        {
            await Task.Delay(20, Ct); // the mail goes out after the answer
        }

        Assert.Equal("viewer@example.test", Assert.Single(mail.Sent).Address);
        string link = "/set-password?token=" + mail.LastToken;
        using (var page = await client.GetAsync(link, Ct))
        {
            Assert.Equal("no-referrer", Assert.Single(page.Headers.GetValues("Referrer-Policy")));
            Assert.True(page.Headers.CacheControl!.NoStore);
        }

        // A refusal keeps the link open; the second use does not.
        Assert.StartsWith("/set-password?state=length&token=", await SendAsync(client, link, SignInForms.SetPath, ("token", mail.LastToken), ("next", "short"), ("confirm", "short")), StringComparison.Ordinal);
        Assert.Equal("/login?state=changed", await SendAsync(client, link, SignInForms.SetPath, ("token", mail.LastToken), ("next", NewPassword), ("confirm", NewPassword)));
        Assert.Contains("data-testid=\"set-gone\"", await client.GetStringAsync(link, Ct), StringComparison.Ordinal);

        Assert.NotNull(await factory.Services.GetRequiredService<UserAccounts>().SignInAsync("viewer", NewPassword, Ct));
    }

    [Fact]
    public async Task TheFormsBeforeSignIn_ShareTheLimitOnTries()
    {
        using var factory = new AuthWebFactory { Mail = new RecordingMail() };
        using var client = Client(factory);
        for (int i = 0; i < AdminPasswordGuard.PermitLimit; i++)
        {
            Assert.Equal("/forgot-password?state=sent", await SendAsync(client, "/forgot-password", SignInForms.ForgotPath, ("username", "nobody")));
        }

        Assert.StartsWith("/forgot-password?state=limit&until=", await SendAsync(client, "/forgot-password", SignInForms.ForgotPath, ("username", "nobody")), StringComparison.Ordinal);
        Assert.StartsWith("/login?state=limit&until=", await SendAsync(client, "/login", SignInForms.LoginPath, ("username", "admin"), ("password", "correct-password")), StringComparison.Ordinal);
        Assert.StartsWith("/set-password?state=limit&until=", await SendAsync(client, "/login", SignInForms.SetPath, ("token", "x"), ("next", NewPassword), ("confirm", NewPassword)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task EveryForm_IsRefused_WithoutItsAntiforgeryToken()
    {
        using var factory = new AuthWebFactory { Mail = new RecordingMail() };
        using var client = Client(factory);
        foreach (string path in new[] { SignInForms.LoginPath, SignInForms.ForgotPath, SignInForms.SetPath })
        {
            using var form = new FormUrlEncodedContent([new("username", "admin"), new("password", "correct-password"), new("token", "x"), new("next", NewPassword), new("confirm", NewPassword)]);
            using var response = await client.PostAsync(path, form, Ct);
            Assert.Contains("state=expired", response.Headers.Location!.OriginalString, StringComparison.Ordinal);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, await ApiAsync(client));
    }

    [Fact]
    public async Task ProfileEmail_NeedsThePassword_AndSaysWhichFieldWasRefused()
    {
        using var factory = new AuthWebFactory();
        using var client = Client(factory);
        Assert.Equal("/", await SignInAsync(client, "admin", "correct-password"));

        string wrong = await SendAsync(client, "/profile", SignInForms.ProfileEmailPath, ("email", "me@example.test"), ("password", "wrong"));
        Assert.Equal("/profile?state=email-wrong", wrong);
        Assert.Matches("""id="profile-error-password" role="alert" data-error-for""", await client.GetStringAsync(wrong, Ct));
        Assert.Equal("/profile?state=email-refused", await SendAsync(client, "/profile", SignInForms.ProfileEmailPath, ("email", "viewer@example.test"), ("password", "correct-password")));
        Assert.Equal("/profile?state=email", await SendAsync(client, "/profile", SignInForms.ProfileEmailPath, ("email", "me@example.test"), ("password", "correct-password")));
        Assert.Equal("me@example.test", factory.Services.GetRequiredService<JsonUserStore>().Find("admin")!.Email);
    }

    [Fact]
    public async Task AUserTurnedOff_IsOutAtTheirNextRequest()
    {
        using var factory = new AuthWebFactory();
        using var client = Client(factory);
        client.DefaultRequestHeaders.Add("Cookie", TestAdmin.CookieHeader(factory.Services, TestAdmin.Session(UserRole.Operator)));
        Assert.Equal(HttpStatusCode.OK, await ApiAsync(client));

        await factory.Services.GetRequiredService<UserAccounts>().SetEnabledAsync(TestAdmin.User, "operator", false, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, await ApiAsync(client));
        using var page = await client.GetAsync("/", Ct);
        Assert.Contains("/login", page.Headers.Location!.OriginalString, StringComparison.Ordinal);
    }

    [GeneratedRegex("""name="__RequestVerificationToken" value="([^"]+)""")]
    private static partial Regex Antiforgery();
}
