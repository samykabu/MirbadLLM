using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;

namespace MirbadLLM.Web;

/// <summary>
/// The role each <c>/api</c> route of the console needs. It is written out in full so it can be read and tested in one
/// place: <c>ApiRoleTests</c> walks the real endpoints and fails when one is missing here. A route that is missing needs
/// Admin. The anonymous <c>/api</c> routes of the router (Ollama) and <c>/v1</c>, <c>/mcp</c>, <c>/metrics</c> have their
/// own keys and are not listed.
/// </summary>
public static class ApiRoles
{
    private const UserRole V = UserRole.Viewer, O = UserRole.Operator, A = UserRole.Admin;

    public static IReadOnlyDictionary<(string Method, string Pattern), UserRole> Routes { get; } = new Dictionary<(string, string), UserRole>
    {
        [("GET", "/api/models")] = V,
        [("GET", "/api/models/{id}")] = V,
        [("GET", "/api/models/{id}/qualification")] = V,
        [("GET", "/api/models/{id}/logs")] = V,
        [("GET", "/api/models/{id}/move")] = V,
        [("GET", "/api/status")] = V,
        [("POST", "/api/models")] = O,
        [("PUT", "/api/models/{id}")] = O,
        [("DELETE", "/api/models/{id}")] = O,
        [("POST", "/api/models/{id}/start")] = O,
        [("POST", "/api/models/{id}/restart")] = O,
        [("POST", "/api/models/{id}/stop")] = O,
        // A running model's move or unplace, and every force-commit, also pass IAdminReauthenticator: Admin.
        [("POST", "/api/models/{id}/move")] = O,
        [("POST", "/api/models/{id}/move/cancel")] = O,
        [("POST", "/api/models/{id}/unplace")] = O,
        [("POST", "/api/models/{id}/move/force-commit")] = A,
        [("POST", "/api/models/{id}/qualification/{task}")] = A,

        [("GET", "/api/catalog")] = V,
        [("GET", "/api/model-folders")] = V,
        [("GET", "/api/model-folders/{folder}")] = V,
        [("GET", "/api/model-folders/{folder}/gguf")] = V,
        [("GET", "/api/downloads")] = V,
        [("GET", "/api/downloads/{folder}")] = V,
        // Asks Hugging Face with a token the caller names or sends: part of adding a model.
        [("GET", "/api/downloads/inspect")] = O,
        [("POST", "/api/downloads")] = O,
        [("DELETE", "/api/downloads/{folder}")] = O,
        [("GET", "/api/nodes/{id}/fit")] = V,
        [("POST", "/api/nodes/{id}/fit")] = V, // a calculation; it changes nothing

        [("GET", "/api/models/{id}/benchmarks")] = V,
        [("GET", "/api/models/{id}/tuning")] = V,
        [("GET", "/api/benchmark")] = V,
        [("GET", "/api/tuning")] = V,
        [("GET", "/api/jobs")] = V,
        [("GET", "/api/nodes/{id}/job")] = V,
        [("POST", "/api/models/{id}/benchmark")] = O,
        [("DELETE", "/api/benchmark")] = O,
        [("POST", "/api/models/{id}/tune")] = O,
        [("DELETE", "/api/tuning")] = O,
        [("DELETE", "/api/models/{id}/benchmarks/{runId}")] = O,
        [("DELETE", "/api/models/{id}/tuning/{runId}")] = O,
        [("POST", "/api/models/{id}/tuning/{runId}/candidates/{index:int}/apply")] = O,
        [("DELETE", "/api/nodes/{id}/job")] = O,

        [("GET", "/api/stable-names")] = V,
        [("GET", "/api/stable-names/{**name}")] = V,
        [("PUT", "/api/stable-names/{**name}")] = O,
        [("DELETE", "/api/stable-names/{**name}")] = O,

        [("GET", "/api/nodes")] = V,
        [("GET", "/api/nodes/{id}")] = V,
        [("GET", "/api/agent-updates")] = V,
        [("POST", "/api/agent-updates")] = A,
        [("PUT", "/api/agent-updates/settings")] = A,
        [("POST", "/api/nodes/{id}/agent-update")] = A,
        [("POST", "/api/nodes/join-tokens")] = A,
        [("DELETE", "/api/nodes/{id}/join-tokens")] = A,
        [("POST", "/api/nodes/{id}/approve")] = A,
        [("POST", "/api/nodes/{id}/reject")] = A,
        [("POST", "/api/nodes/{id}/drain")] = A,
        [("POST", "/api/nodes/{id}/undrain")] = A,
        [("PATCH", "/api/nodes/{id}")] = A,
        [("DELETE", "/api/nodes/{id}")] = A,
        [("GET", "/api/fencing")] = V,
        [("POST", "/api/fencing/takeover")] = A,
        [("POST", "/api/fencing/takeover/continue")] = A,

        [("GET", "/api/services")] = V,
        [("GET", "/api/services/discovered")] = V,
        [("POST", "/api/services/whitelist")] = A,
        [("PATCH", "/api/services/whitelist/{name}")] = A,
        [("DELETE", "/api/services/whitelist/{name}")] = A,
        [("POST", "/api/services/{name}/autostart")] = A,
        [("POST", "/api/services/{name}/{action}")] = A,

        [("GET", "/api/backup/status")] = V,
        // A backup file holds the whole configuration and, encrypted, every key and password hash.
        [("GET", "/api/backup/download/{token}")] = A,
        [("GET", "/api/backup/files/{name}")] = A,

        [("GET", "/api/keys")] = A,
        [("POST", "/api/keys")] = A,
        [("PUT", "/api/keys/{id}/scopes")] = A,
        [("POST", "/api/keys/{id}/revoke")] = A,
        [("DELETE", "/api/keys/{id}")] = A,

        [("GET", "/api/audit")] = A, // every line, also those about users; a node page shows its own lines
        [("GET", "/api/releases")] = V,
    };

    /// <summary>The role of a route pattern as mapped; Admin when it is not listed.</summary>
    public static UserRole For(string method, string? pattern) =>
        Routes.TryGetValue((HttpMethods.IsHead(method) ? "GET" : method.ToUpperInvariant(), Normal(pattern)), out var role) ? role : UserRole.Admin;

    /// <summary>A pattern without a closing slash ("/api/keys/" is mapped that way).</summary>
    public static string Normal(string? pattern) => "/" + (pattern ?? "").Trim('/');
}

/// <summary>What a role may do, in the words of the Users and Profile pages.</summary>
public static class RoleText
{
    public static string Of(UserRole role) => role switch
    {
        UserRole.Viewer => "sees everything but keys and users, and chats with models that are Ready",
        UserRole.Operator => "also adds, changes, starts, stops, benchmarks and tunes models",
        _ => "also manages nodes, services, backups, keys, publishing and users",
    };
}

/// <summary>The fallback policy of every page and <c>/api</c> route: a current session, with the role of <see cref="ApiRoles"/> on <c>/api</c>.</summary>
public sealed class ConsoleRequirement : IAuthorizationRequirement;

public sealed class ConsoleRequirementHandler(UserAccounts accounts) : AuthorizationHandler<ConsoleRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, ConsoleRequirement requirement)
    {
        ArgumentNullException.ThrowIfNull(context);
        var http = context.Resource as HttpContext;
        // Blazor's script asks for its list of start-up modules on the sign-in pages too; a redirect there is a script error.
        if ((accounts.RoleOf(context.User) is { } role && role >= Needed(http)) || http?.Request.Path == "/_blazor/initializers")
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }

    private static UserRole Needed(HttpContext? http) =>
        http is not null && http.Request.Path.StartsWithSegments("/api")
            ? ApiRoles.For(http.Request.Method, (http.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText)
            : UserRole.Viewer;
}

/// <summary>Who is looking at this page. For what a page shows; the services check again with <see cref="RoleGate"/>.</summary>
public sealed class CurrentUser(AuthenticationStateProvider provider, UserAccounts accounts)
{
    /// <summary>The signed-in user, or null.</summary>
    public async Task<ConsoleUser?> GetAsync() => accounts.UserOf(await PrincipalAsync());

    public async Task<ClaimsPrincipal> PrincipalAsync() => (await provider.GetAuthenticationStateAsync()).User;

    /// <summary>True when the user has the role now.</summary>
    public bool Can(UserRole needed)
    {
        // Both hosts of a page (a request and a circuit) set the state before a component exists, so the task is complete.
        var state = provider.GetAuthenticationStateAsync();
        return state.IsCompletedSuccessfully && accounts.RoleOf(state.Result.User) >= needed;
    }
}

public static class CurrentUserExtensions
{
    /// <summary>
    /// What the page may offer. A component test without the console's user services shows everything; the console always
    /// registers them, and what an action may do is decided by the service it calls.
    /// </summary>
    public static bool Can(this IServiceProvider services, UserRole needed) => services.GetService<CurrentUser>()?.Can(needed) ?? true;

    /// <summary>The reason to turn a control off, or null when the user has the role.</summary>
    public static string? Lacks(this IServiceProvider services, UserRole needed) => services.Can(needed) ? null : RoleGate.Reason(needed);
}

/// <summary>Opens the <see cref="RoleGate"/> for every event of a page's circuit, with the role the user has at that moment.</summary>
public sealed class RoleGateCircuitHandler(AuthenticationStateProvider provider, UserAccounts accounts) : CircuitHandler
{
    public override Func<CircuitInboundActivityContext, Task> CreateInboundActivityHandler(Func<CircuitInboundActivityContext, Task> next) =>
        async context =>
        {
            var state = await provider.GetAuthenticationStateAsync();
            using (RoleGate.Enter(accounts.RoleOf(state.User)))
            {
                await next(context);
            }
        };
}

/// <summary>
/// A circuit keeps the user it was opened with. This one lets go of them as soon as the users change and the session is no
/// longer good (role or password changed, turned off), so an open page goes to Sign in without waiting for its next request.
/// </summary>
public sealed class ConsoleAuthenticationStateProvider : ServerAuthenticationStateProvider, IDisposable
{
    private readonly JsonUserStore _store;
    private readonly UserAccounts _accounts;

    public ConsoleAuthenticationStateProvider(JsonUserStore store, UserAccounts accounts)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
        _accounts = accounts;
        _store.Changed += OnUsersChanged;
    }

    public void Dispose() => _store.Changed -= OnUsersChanged;

    private void OnUsersChanged() => _ = CheckAsync();

    private async Task CheckAsync()
    {
        try
        {
            var user = (await GetAuthenticationStateAsync().ConfigureAwait(false)).User;
            if (user.Identity?.IsAuthenticated == true && _accounts.UserOf(user) is null)
            {
                SetAuthenticationState(Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()))));
            }
        }
        catch (InvalidOperationException)
        {
            // No state was set yet: this scope has no page.
        }
    }
}

public static class ConsoleRolesExtensions
{
    public static IServiceCollection AddConsoleUsers(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<MailOptions>().Bind(configuration.GetSection(MailOptions.SectionName));
        services.TryAddSingleton<IMailSender, SmtpMailSender>(); // the demo's seed adds its own first
        services.AddSingleton<UserAccounts>();
        services.AddSingleton<IAuthorizationHandler, ConsoleRequirementHandler>();
        services.AddScoped<AuthenticationStateProvider, ConsoleAuthenticationStateProvider>();
        services.AddScoped<CurrentUser>();
        services.AddScoped<CircuitHandler, RoleGateCircuitHandler>();
        return services;
    }

    /// <summary>
    /// Opens the <see cref="RoleGate"/> for a console request, and answers a refusal of a service with 403. Endpoints that
    /// allow anonymous callers (<c>/v1</c>, Ollama, <c>/metrics</c>) and <c>/mcp</c> have no console user, also when a
    /// browser happens to send its cookie along.
    /// </summary>
    public static void UseRoleGate(this WebApplication app)
    {
        app.Use(async (http, next) =>
        {
            bool console = http.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is null && !http.Request.Path.StartsWithSegments("/mcp");
            if (!console || http.User.Identity?.IsAuthenticated != true)
            {
                await next(http);
                return;
            }

            try
            {
                using (RoleGate.Enter(http.RequestServices.GetRequiredService<UserAccounts>().RoleOf(http.User)))
                {
                    await next(http);
                }
            }
            catch (RoleRequiredException ex) when (!http.Response.HasStarted && http.Request.Path.StartsWithSegments("/api"))
            {
                await ForbiddenAsync(http, ex.Needed, ex.Message);
            }
        });
    }

    /// <summary>The 403 of <c>/api</c>, next to its 401.</summary>
    public static Task ForbiddenAsync(HttpContext http, UserRole needed, string? detail = null)
    {
        http.Response.StatusCode = StatusCodes.Status403Forbidden;
        return http.Response.WriteAsJsonAsync(new { error = "forbidden", needs = needed.ToString(), detail = detail ?? RoleGate.Reason(needed) + "." });
    }
}
