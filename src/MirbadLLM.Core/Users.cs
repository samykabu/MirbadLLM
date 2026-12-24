using System.Security.Claims;

namespace MirbadLLM.Core;

/// <summary>What a console user may do. Each role includes the ones before it.</summary>
public enum UserRole
{
    /// <summary>Looks at everything but secrets, and chats with models that are Ready.</summary>
    Viewer,

    /// <summary>Also adds, changes, starts, stops, benchmarks and tunes models.</summary>
    Operator,

    /// <summary>Everything: nodes, services, backups, keys, tokens, publishing and users.</summary>
    Admin,
}

/// <summary>What a one-time link was made for.</summary>
public enum UserLinkKind
{
    Invite,
    Reset,
}

/// <summary>The one open link of a user to set a password. Only the token's SHA-256 is kept.</summary>
public sealed record UserLink(UserLinkKind Kind, string TokenHash, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt);

/// <summary>One console user, as kept in <c>users.json</c>.</summary>
public sealed record ConsoleUser
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public string? Email { get; init; }

    public UserRole Role { get; init; }

    public bool Enabled { get; init; } = true;

    /// <summary>Null until the user set a password. For the <see cref="First"/> user it means "the admin password".</summary>
    public string? PasswordHash { get; init; }

    /// <summary>Changes with the role, the password and turning off, so every session made before that ends.</summary>
    public required string Stamp { get; init; }

    /// <summary>The first Admin: the one the admin password (configuration or <c>admin-password.hash</c>) signs in.</summary>
    public bool First { get; init; }

    public UserLink? Link { get; init; }

    public DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset? LastSignInAt { get; init; }

    /// <summary>Records print every member otherwise; a hash or a link must not reach a log.</summary>
    public override string ToString() => $"ConsoleUser {{ Id = {Id}, Name = {Name}, Role = {Role}, Enabled = {Enabled} }}";
}

/// <summary>The claims of a console session. API keys (<c>/mcp</c>) never carry them.</summary>
public static class ConsoleClaims
{
    public const string UserId = "mirbad-user";

    /// <summary><see cref="ConsoleUser.Stamp"/> at sign-in.</summary>
    public const string Stamp = "mirbad-stamp";

    /// <summary>Present when the admin password signed the user in: that password's stamp.</summary>
    public const string AdminPassword = "admin-credential";

    public static string? UserIdOf(ClaimsPrincipal? user) =>
        user?.Identity?.IsAuthenticated == true ? user.FindFirst(UserId)?.Value : null;
}

/// <summary>A console user asked for something their role does not allow.</summary>
public sealed class RoleRequiredException(UserRole needed, string? what = null)
    : UnauthorizedAccessException((what is null ? RoleGate.Reason(needed) : $"{what} needs the {needed} role") + ". Nothing was changed.")
{
    public UserRole Needed { get; } = needed;
}

/// <summary>
/// The role check below the pages and the API. Pages call the services directly, so a check on the endpoints alone would
/// leave the console open. The scope is opened for every signed-in request and every event of a page, with the role the
/// user has at that moment; it flows into the work the action starts.
/// <para>With no scope there is no console user: background work, <c>/v1</c> and <c>/mcp</c>, which have their own rules.</para>
/// </summary>
public static class RoleGate
{
    private static readonly AsyncLocal<Caller?> Ambient = new();

    private sealed record Caller(UserRole? Role);

    /// <summary>Runs what follows as a console user. A null role (signed out, turned off) is refused everywhere.</summary>
    public static IDisposable Enter(UserRole? role)
    {
        var previous = Ambient.Value;
        Ambient.Value = new Caller(role);
        return new Scope(previous);
    }

    public static bool Allows(UserRole needed) => Ambient.Value is not { } caller || caller.Role >= needed;

    /// <param name="what">What needs the role, when it is less than the whole action ("Changing the image").</param>
    /// <exception cref="RoleRequiredException">The console user of this action does not have the role.</exception>
    public static void Demand(UserRole needed, string? what = null)
    {
        if (!Allows(needed))
        {
            throw new RoleRequiredException(needed, what);
        }
    }

    /// <summary>"Needs the Admin role": the one wording for buttons, pages and refusals.</summary>
    public static string Reason(UserRole needed) => $"Needs the {needed} role";

    private sealed class Scope(Caller? previous) : IDisposable
    {
        public void Dispose() => Ambient.Value = previous;
    }
}
