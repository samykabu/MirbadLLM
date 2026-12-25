using System.Collections.Concurrent;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Web;

namespace MirbadLLM.UnitTests;

/// <summary>
/// The console users of the tests. <see cref="Seed"/> writes one user per role with fixed ids and stamps, so the
/// principals made here are real sessions on a host that was seeded, and in <see cref="Accounts"/>.
/// </summary>
internal static class TestAdmin
{
    /// <summary>The admin password of the hosts that sign every request in (<see cref="AddTestSignIn"/>).</summary>
    internal const string Password = "test-admin-password";

    internal static ClaimsPrincipal User => Session(UserRole.Admin);

    /// <summary>A session of the seeded user with this role; ids are "admin", "operator" and "viewer".</summary>
    internal static ClaimsPrincipal Session(UserRole role, string sid = "test-admin-session") => Session(Id(role), Stamp(role), sid);

    private static ClaimsPrincipal Session(string id, string stamp, string sid) => new(new ClaimsIdentity(
        [new Claim(ClaimTypes.NameIdentifier, id), new Claim(ClaimTypes.Name, id), new Claim(ConsoleClaims.UserId, id), new Claim(ConsoleClaims.Stamp, stamp), new Claim(ClaimTypes.Sid, sid)],
        CookieAuthenticationDefaults.AuthenticationScheme));

    internal static string Id(UserRole role) => role.ToString().ToLowerInvariant();

    private static string Stamp(UserRole role) => "stamp-" + Id(role);

    /// <summary>Writes the three users; the Admin is the first one, so the admin password of the host signs them in.</summary>
    internal static void Seed(string dataPath)
    {
        Directory.CreateDirectory(dataPath);
        var users = Enum.GetValues<UserRole>().Reverse().Select(role => new
        {
            Id = Id(role),
            Name = Id(role),
            Email = Id(role) + "@example.test",
            Role = role.ToString(),
            Stamp = Stamp(role),
            First = role == UserRole.Admin,
        });
        File.WriteAllText(Path.Combine(dataPath, JsonUserStore.FileName), JsonSerializer.Serialize(new { Version = 1, Users = users }));
    }

    private static readonly ConcurrentBag<DirectoryInfo> Folders = [];

    /// <summary>The account rules over a store with the three seeded users.</summary>
    internal static UserAccounts Accounts(string? adminPassword = Password, string? dataPath = null)
    {
        if (dataPath is null)
        {
            var folder = Directory.CreateTempSubdirectory("mirbadllm-users-");
            Folders.Add(folder);
            dataPath = folder.FullName;
            Seed(dataPath);
        }

        var options = Options.Create(new MirbadLLMOptions { DataPath = dataPath });
        return new UserAccounts(new JsonUserStore(options, NullLogger<JsonUserStore>.Instance),
            new AdminCredential(Options.Create(new AuthOptions { AdminPassword = adminPassword }), options),
            new NoMail(), Options.Create(new MailOptions()), new NullAuditLog(), TimeProvider.System, NullLogger<UserAccounts>.Instance);
    }

    static TestAdmin() => AppDomain.CurrentDomain.ProcessExit += (_, _) =>
    {
        foreach (var folder in Folders)
        {
            try
            {
                folder.Delete(recursive: true);
            }
            catch (IOException)
            {
                // Best effort: a temp folder.
            }
        }
    };

    internal static AdminReauthenticator Reauth(string? adminPassword = Password) => new(Accounts(adminPassword));

    /// <summary>A session of the first enabled user with this role on a running host, whoever that is.</summary>
    internal static ClaimsPrincipal SessionOn(IServiceProvider services, UserRole role = UserRole.Admin)
    {
        var user = services.GetRequiredService<JsonUserStore>().List().First(u => u.Role == role && u.Enabled);
        return Session(user.Id, user.Stamp, "test-admin-session");
    }

    /// <summary>The Cookie header a browser with this session sends.</summary>
    internal static string CookieHeader(IServiceProvider services, ClaimsPrincipal session)
    {
        const string Scheme = CookieAuthenticationDefaults.AuthenticationScheme;
        var options = services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(Scheme);
        var ticket = new AuthenticationTicket(session,
            new AuthenticationProperties { IssuedUtc = DateTimeOffset.UtcNow, ExpiresUtc = DateTimeOffset.UtcNow.AddHours(1) }, Scheme);
        return $"{options.Cookie.Name}={options.TicketDataFormat.Protect(ticket)}";
    }

    /// <summary>A request that <see cref="AddTestSignIn"/> leaves alone: its session cookie is no session.</summary>
    internal static HttpRequestMessage Anonymous(HttpMethod method, string path) =>
        new(method, path) { Headers = { { "Cookie", ".AspNetCore.Cookies=none" } } };

    /// <summary>Signs every request without a session in as the host's first user of the role: for tests that are not about sign-in.</summary>
    internal static void AddTestSignIn(this IServiceCollection services, UserRole role = UserRole.Admin) =>
        services.AddSingleton<IStartupFilter>(new SignInFilter(role));

    private sealed class SignInFilter(UserRole role) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((http, continueWith) =>
            {
                var options = http.RequestServices.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(CookieAuthenticationDefaults.AuthenticationScheme);
                if (!http.Request.Cookies.ContainsKey(options.Cookie.Name!) &&
                    http.RequestServices.GetRequiredService<JsonUserStore>().List().Any(u => u.Role == role && u.Enabled))
                {
                    string cookie = CookieHeader(http.RequestServices, SessionOn(http.RequestServices, role));
                    http.Request.Headers.Cookie = http.Request.Headers.Cookie.Count == 0 ? cookie : $"{http.Request.Headers.Cookie}; {cookie}";
                }

                return continueWith(http);
            });
            next(app);
        };
    }

    private sealed class NoMail : IMailSender
    {
        public Task SendAsync(string address, string subject, string text, CancellationToken ct = default) => Task.CompletedTask;
    }
}
