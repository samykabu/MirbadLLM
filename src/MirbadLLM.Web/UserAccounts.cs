using System.Net.Mail;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;

namespace MirbadLLM.Web;

/// <summary>Why a change to a user was refused, in words for the page.</summary>
public sealed class UserChangeException(string message) : Exception(message);

/// <summary>What happened to a new link: it was mailed, or it is handed to the Admin to pass on, once.</summary>
/// <param name="Token">The token to show, when no mail went out.</param>
/// <param name="MailProblem">Why no mail went out.</param>
public sealed record LinkOutcome(ConsoleUser User, string? Token, string? MailProblem)
{
    public override string ToString() => $"LinkOutcome {{ User = {User.Id}, Mailed = {Token is null} }}";
}

/// <summary>
/// The rules of the console users: who signs in, what a session may do right now, and every change to a user. The pages
/// and the form endpoints only call this. Changes by an Admin check the caller here, whatever the page showed.
/// </summary>
public sealed partial class UserAccounts(
    JsonUserStore store,
    AdminCredential credential,
    IMailSender mail,
    IOptions<MailOptions> mailOptions,
    IAuditLog audit,
    TimeProvider time,
    ILogger<UserAccounts> logger)
{
    public const int MinPassword = 12;
    public const int MaxPassword = 256;

    /// <summary>The user id of a session opened with the admin password while the users cannot be read.</summary>
    public const string EmergencyId = "emergency";

    public static readonly TimeSpan InviteLife = TimeSpan.FromHours(24);
    public static readonly TimeSpan ResetLife = TimeSpan.FromMinutes(30);

    /// <summary>A second "forgot password" within this time sends nothing, so the form cannot fill a mailbox.</summary>
    public static readonly TimeSpan ResetPause = TimeSpan.FromMinutes(10);

    private static readonly PasswordHasher<string> Hasher = new();

    // Checked when there is no such user, so the answer takes as long as for a wrong password.
    private static readonly string NoUserHash = Hasher.HashPassword("", Guid.NewGuid().ToString("N"));

    /// <summary>True only on a new master: nobody was ever added and there is no admin password to make the first Admin from.</summary>
    public bool NeedsFirstAdmin => store.IsEmpty && !credential.Exists;

    /// <summary>True while <c>users.json</c> cannot be read: only the admin password signs in.</summary>
    public bool UsersUnreadable => store.LoadError is not null;

    /// <summary>True when invites and reset links go out by mail.</summary>
    public bool MailReady => mailOptions.Value.Missing is null;

    // ------------------------------------------------------------------------------------------------ sessions

    /// <summary>The user a session belongs to, or null when the session is no longer good.</summary>
    public ConsoleUser? UserOf(ClaimsPrincipal? principal)
    {
        if (ConsoleClaims.UserIdOf(principal) is not { } id || !SessionCookieValidation.HasSessionId(principal!))
        {
            return null;
        }

        string? adminStamp = principal!.FindFirst(ConsoleClaims.AdminPassword)?.Value;
        if (adminStamp is not null && !credential.IsCurrent(adminStamp))
        {
            return null;
        }

        if (id == EmergencyId)
        {
            return store.LoadError is not null && adminStamp is not null ? Emergency : null;
        }

        return store.Get(id) is { Enabled: true } user && principal.FindFirst(ConsoleClaims.Stamp)?.Value == user.Stamp ? user : null;
    }

    /// <summary>The role a session has now; null when it is no longer good.</summary>
    public UserRole? RoleOf(ClaimsPrincipal? principal) => UserOf(principal)?.Role;

    /// <summary>Checks a sign-in. Null for every kind of failure: nothing says which part was wrong.</summary>
    public async Task<ClaimsPrincipal?> SignInAsync(string nameOrEmail, string password, CancellationToken ct = default)
    {
        if (store.LoadError is not null)
        {
            if (credential.Authenticate(password) is not { } stamp)
            {
                return null;
            }

            await AuditAsync(AuditActors.User(EmergencyId), AuditActions.UserEmergencySignIn, EmergencyId, $"{JsonUserStore.FileName} cannot be read").ConfigureAwait(false);
            return Principal(Emergency, stamp);
        }

        var user = store.Find(nameOrEmail);
        if (!Check(user, password, out string? adminStamp))
        {
            return null;
        }

        if (adminStamp is not null && user!.PasswordHash is not null)
        {
            await AuditAsync(AuditActors.User(user.Id), AuditActions.UserEmergencySignIn, user.Id, "signed in with the admin password").ConfigureAwait(false);
        }

        try
        {
            await ChangeAsync(user!.Id, u => u with { LastSignInAt = time.GetUtcNow() }, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogNotSaved(logger, ex.Message); // a full disk must not keep an Admin out
        }

        return Principal(user!, adminStamp);
    }

    // ------------------------------------------------------------------------------------------------ first Admin

    /// <summary>At start: on a master without users, the admin password becomes the first Admin's.</summary>
    public async Task EnsureFirstAdminAsync(CancellationToken ct = default)
    {
        if (store.IsEmpty && credential.Exists)
        {
            var admin = NewUser("admin", null, UserRole.Admin) with { First = true };
            await store.ChangeAsync(users => { users.Add(admin); return true; }, ct).ConfigureAwait(false);
            await AuditAsync(AuditActors.Config, AuditActions.UserCreate, admin.Id, "first Admin, from the admin password").ConfigureAwait(false);
        }

        if (store.LoadError is null && !NeedsFirstAdmin && !store.List().Any(u => u is { Role: UserRole.Admin, Enabled: true } && (u.PasswordHash is not null || (u.First && credential.Exists))))
        {
            LogNobodyCanSignIn(logger);
        }
    }

    /// <summary>The first visit of a new master. Refused as soon as any user exists.</summary>
    public async Task CreateFirstAdminAsync(string name, string? email, string password, CancellationToken ct = default)
    {
        if (!NeedsFirstAdmin)
        {
            throw new UserChangeException("The first Admin exists already. Sign in.");
        }

        RequirePassword(password);
        var admin = NewUser(CleanName(name), CleanEmail(email), UserRole.Admin) with { First = true, PasswordHash = Hash(password) };
        await store.ChangeAsync(
            users =>
            {
                if (users.Count > 0)
                {
                    throw new UserChangeException("The first Admin exists already. Sign in.");
                }

                users.Add(admin);
                return true;
            },
            ct).ConfigureAwait(false);
        await AuditAsync(AuditActors.User(admin.Id), AuditActions.UserCreate, admin.Id, "first Admin, on the first visit").ConfigureAwait(false);
    }

    // ------------------------------------------------------------------------------------------------ by an Admin

    public IReadOnlyList<ConsoleUser> List(ClaimsPrincipal? caller)
    {
        RequireAdmin(caller);
        return store.List();
    }

    /// <summary>Adds a user and sends the invite.</summary>
    public async Task<LinkOutcome> AddAsync(ClaimsPrincipal? caller, string name, string email, UserRole role, CancellationToken ct = default)
    {
        var admin = RequireAdmin(caller);
        RequireRole(role);
        var user = NewUser(CleanName(name), CleanEmail(email) ?? throw new UserChangeException("Enter an email address."), role);
        await store.ChangeAsync(
            users =>
            {
                RequireFree(users, user.Name, user.Email, exceptId: null);
                users.Add(user);
                return true;
            },
            ct).ConfigureAwait(false);
        await AuditAsync(AuditActors.User(admin.Id), AuditActions.UserCreate, user.Id, $"{user.Name}, {role}").ConfigureAwait(false);
        return await SendLinkAsync(caller, user.Id, ct).ConfigureAwait(false);
    }

    /// <summary>Changes a role and ends the user's sessions.</summary>
    public async Task SetRoleAsync(ClaimsPrincipal? caller, string id, UserRole role, CancellationToken ct = default)
    {
        var admin = RequireAdmin(caller);
        RequireRole(role);
        var before = await ChangeAsync(
            id,
            u =>
            {
                RequireNotOwn(admin, u, "change your own role");
                return u.Role == role ? u : u with { Role = role, Stamp = NewStamp() };
            },
            ct).ConfigureAwait(false);
        await AuditAsync(AuditActors.User(admin.Id), AuditActions.UserRole, id, $"{before.Name}: {before.Role} to {role}").ConfigureAwait(false);
    }

    /// <summary>Turns a user off (which ends their sessions and their open link) or on.</summary>
    public async Task SetEnabledAsync(ClaimsPrincipal? caller, string id, bool enabled, CancellationToken ct = default)
    {
        var admin = RequireAdmin(caller);
        var before = await ChangeAsync(
            id,
            u =>
            {
                RequireNotOwn(admin, u, "turn yourself off");
                return u.Enabled == enabled ? u : u with { Enabled = enabled, Stamp = NewStamp(), Link = null };
            },
            ct).ConfigureAwait(false);
        await AuditAsync(AuditActors.User(admin.Id), AuditActions.UserEnabled, id, $"{before.Name}: {(enabled ? "on" : "off")}").ConfigureAwait(false);
    }

    /// <summary>
    /// A new link to set a password: an invite while the user has none, else a reset. It replaces the link before it. It is
    /// mailed; when mail is not set up or fails, the token comes back so the Admin can pass the link on.
    /// </summary>
    public async Task<LinkOutcome> SendLinkAsync(ClaimsPrincipal? caller, string id, CancellationToken ct = default)
    {
        var admin = RequireAdmin(caller);
        (var user, string token) = await NewLinkAsync(id, invite: null, ct).ConfigureAwait(false);
        string? problem = !MailReady ? "Mail is not set up on this master." : user.Email is null ? $"{user.Name} has no email address." : null;
        if (problem is null)
        {
            try
            {
                await MailLinkAsync(user, token, ct).ConfigureAwait(false);
            }
            catch (MailNotSentException ex)
            {
                LogMailFailed(logger, user.Id, ex.Message);
                problem = ex.Message;
            }
        }

        await AuditAsync(AuditActors.User(admin.Id), AuditActions.UserLink, id,
            $"{user.Name}: {(user.Link!.Kind == UserLinkKind.Invite ? "invite" : "reset")} {(problem is null ? "mailed" : "shown to the Admin")}").ConfigureAwait(false);
        return new LinkOutcome(user, problem is null ? null : token, problem);
    }

    // ------------------------------------------------------------------------------------------------ links

    /// <summary>
    /// "Forgot password". The work runs after the answer, so neither the answer nor its time says whether the address
    /// belongs to a user. The returned task is for tests.
    /// </summary>
    public Task RequestResetAsync(string? nameOrEmail) => Task.Run(async () =>
    {
        try
        {
            if (!MailReady || store.Find(nameOrEmail) is not { Enabled: true, Email: not null } user ||
                // Anyone can ask: an open invite is kept, and a mailed link stays good for a while before another replaces it.
                (user.Link is { } open && time.GetUtcNow() is var now && (open.Kind == UserLinkKind.Invite ? now < open.ExpiresAt : now - open.CreatedAt < ResetPause)))
            {
                return;
            }

            (user, string token) = await NewLinkAsync(user.Id, invite: false, CancellationToken.None).ConfigureAwait(false);
            await AuditAsync(AuditActors.User(user.Id), AuditActions.UserLink, user.Id, $"{user.Name}: reset asked for on the sign-in page").ConfigureAwait(false);
            await MailLinkAsync(user, token, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            LogMailFailed(logger, "forgot password", ex is MailNotSentException or UserChangeException ? ex.Message : ex.GetType().Name);
        }
    });

    /// <summary>The user an open link belongs to; null when it is unknown, used, too old or its user is off.</summary>
    public ConsoleUser? FindLink(string? token) => FindLink(store.List(), token);

    /// <summary>Sets the password of a link's user. The link works once; every session of the user ends.</summary>
    /// <returns>The user, or null when the link is no longer good.</returns>
    public async Task<ConsoleUser?> SetPasswordAsync(string token, string password, CancellationToken ct = default)
    {
        RequirePassword(password);
        if (FindLink(token) is null)
        {
            return null;
        }

        string hash = Hash(password);
        var user = await store.ChangeAsync(
            users =>
            {
                // Looked up again under the lock: two requests with one link cannot both use it.
                if (FindLink(users, token) is not { } found)
                {
                    return null;
                }

                var changed = found with { PasswordHash = hash, Stamp = NewStamp(), Link = null };
                users[users.FindIndex(u => u.Id == found.Id)] = changed;
                return changed;
            },
            ct).ConfigureAwait(false);
        if (user is not null)
        {
            await AuditAsync(AuditActors.User(user.Id), AuditActions.UserPassword, user.Id, $"{user.Name}: set with a link").ConfigureAwait(false);
        }

        return user;
    }

    // ------------------------------------------------------------------------------------------------ own profile

    /// <summary>Changes the caller's own password and ends all their sessions. False when the current one is wrong.</summary>
    public async Task<bool> ChangePasswordAsync(ClaimsPrincipal? caller, string current, string next, CancellationToken ct = default)
    {
        RequirePassword(next);
        if (UserOf(caller) is not { } user || user.Id == EmergencyId || !Check(user, current, out _))
        {
            return false;
        }

        string hash = Hash(next);
        await ChangeAsync(user.Id, u => u with { PasswordHash = hash, Stamp = NewStamp(), Link = null }, ct).ConfigureAwait(false);
        await AuditAsync(AuditActors.User(user.Id), AuditActions.UserPassword, user.Id, $"{user.Name}: changed by themselves").ConfigureAwait(false);
        return true;
    }

    /// <summary>Changes the caller's own email. It asks for the password, because reset links go to this address.</summary>
    /// <returns>False when the password is wrong.</returns>
    public async Task<bool> ChangeEmailAsync(ClaimsPrincipal? caller, string password, string email, CancellationToken ct = default)
    {
        if (UserOf(caller) is not { } user || user.Id == EmergencyId || !Check(user, password, out _))
        {
            return false;
        }

        string address = CleanEmail(email) ?? throw new UserChangeException("Enter an email address.");
        await store.ChangeAsync(
            users =>
            {
                RequireFree(users, null, address, user.Id);
                int index = users.FindIndex(u => u.Id == user.Id);
                users[index] = users[index] with { Email = address, Link = null };
                return true;
            },
            ct).ConfigureAwait(false);
        await AuditAsync(AuditActors.User(user.Id), AuditActions.UserEmail, user.Id, $"{user.Name}: changed by themselves").ConfigureAwait(false);
        return true;
    }

    // ------------------------------------------------------------------------------------------------ names

    /// <summary>The name to show for an audit actor's user id; null when there is no such user (any more).</summary>
    public string? NameOf(string userId) => userId == EmergencyId ? "Emergency admin" : store.Get(userId)?.Name;

    /// <summary>The path of the page a link opens.</summary>
    public static string LinkPath(string token) => QueryHelpers.AddQueryString("set-password", "token", token);

    // ------------------------------------------------------------------------------------------------ helpers

    private static ConsoleUser Emergency { get; } = new() { Id = EmergencyId, Name = "admin", Role = UserRole.Admin, Stamp = EmergencyId, First = true };

    private static ClaimsPrincipal Principal(ConsoleUser user, string? adminStamp)
    {
        List<Claim> claims =
        [
            new(ConsoleClaims.UserId, user.Id),
            new(ConsoleClaims.Stamp, user.Stamp),
            new(ClaimTypes.Name, user.Name),
            // A random id per session: the rate limiter's key, and never the cookie itself.
            new(ClaimTypes.Sid, Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16))),
        ];
        if (adminStamp is not null)
        {
            claims.Add(new Claim(ConsoleClaims.AdminPassword, adminStamp));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }

    // The user's own password, else (first Admin only) the admin password, whose stamp comes back.
    private bool Check(ConsoleUser? user, string password, out string? adminStamp)
    {
        adminStamp = null;
        bool usable = user is { Enabled: true };
        bool own = Hasher.VerifyHashedPassword("", usable ? user!.PasswordHash ?? NoUserHash : NoUserHash, password) != PasswordVerificationResult.Failed;
        string? admin = credential.Authenticate(password); // always, so the time says nothing about who the first Admin is
        if (!usable)
        {
            return false;
        }

        if (own && user!.PasswordHash is not null)
        {
            return true;
        }

        adminStamp = user is { First: true, Role: UserRole.Admin } ? admin : null;
        return adminStamp is not null;
    }

    private ConsoleUser RequireAdmin(ClaimsPrincipal? caller)
    {
        RoleGate.Demand(UserRole.Admin);
        return UserOf(caller) is { Role: UserRole.Admin } admin ? admin : throw new RoleRequiredException(UserRole.Admin);
    }

    /// <summary>Changes one user under the lock and returns them as they were. The last Admin who can sign in is kept.</summary>
    private Task<ConsoleUser> ChangeAsync(string id, Func<ConsoleUser, ConsoleUser> change, CancellationToken ct) =>
        store.ChangeAsync(
            users =>
            {
                int index = users.FindIndex(u => u.Id == id);
                if (index < 0)
                {
                    throw new UserChangeException("This user is not here any more.");
                }

                var before = users[index];
                users[index] = change(before);
                if (IsAdmin(before) && !users.Exists(IsAdmin))
                {
                    throw new UserChangeException($"{before.Name} is the last Admin. Give another user the Admin role first.");
                }

                return before;
            },
            ct);

    private static bool IsAdmin(ConsoleUser user) => user is { Role: UserRole.Admin, Enabled: true };

    private async Task<(ConsoleUser User, string Token)> NewLinkAsync(string id, bool? invite, CancellationToken ct)
    {
        string token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var now = time.GetUtcNow();
        ConsoleUser? changed = null;
        await ChangeAsync(
            id,
            u =>
            {
                if (!u.Enabled)
                {
                    throw new UserChangeException($"{u.Name} is turned off. Turn them on first.");
                }

                // The first Admin without a password of their own signs in with the admin password: not an invite.
                bool isInvite = invite ?? (u.PasswordHash is null && !u.First);
                return changed = u with
                {
                    Link = new UserLink(isInvite ? UserLinkKind.Invite : UserLinkKind.Reset, TokenHash(token), now, now + (isInvite ? InviteLife : ResetLife)),
                };
            },
            ct).ConfigureAwait(false);
        return (changed!, token);
    }

    private ConsoleUser? FindLink(IEnumerable<ConsoleUser> users, string? token)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 128)
        {
            return null;
        }

        string hash = TokenHash(token);
        var now = time.GetUtcNow();
        return users.FirstOrDefault(u => u is { Enabled: true, Link: { } link } && link.ExpiresAt > now && ConstantTimeCompare.Equals(link.TokenHash, hash));
    }

    private Task MailLinkAsync(ConsoleUser user, string token, CancellationToken ct)
    {
        string link = new Uri(mailOptions.Value.PublicBase!, LinkPath(token)).AbsoluteUri;
        bool invite = user.Link!.Kind == UserLinkKind.Invite;
        string text = invite
            ? $"Hello,\n\nYou were added to MirbadLLM as {user.Role}. Your user name is {user.Name}.\n\nOpen this link to choose your password:\n{link}\n\nThe link works once, for 24 hours. After that, ask an Admin for a new one.\n"
            : $"Hello,\n\nA new password was asked for the MirbadLLM user {user.Name}.\n\nOpen this link to choose it:\n{link}\n\nThe link works once, for 30 minutes. If you did not ask for it, ignore this mail: your password stays as it is.\n";
        return mail.SendAsync(user.Email!, invite ? "Your MirbadLLM account" : "Choose a new MirbadLLM password", text, ct);
    }

    private ConsoleUser NewUser(string name, string? email, UserRole role) =>
        new() { Id = Guid.NewGuid().ToString("N")[..12], Name = name, Email = email, Role = role, Stamp = NewStamp(), CreatedAt = time.GetUtcNow() };

    private static string NewStamp() => Guid.NewGuid().ToString("N");

    internal static string Hash(string password) => Hasher.HashPassword("", password);

    private static string TokenHash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static void RequirePassword(string password)
    {
        if (password is not { Length: >= MinPassword and <= MaxPassword })
        {
            throw new UserChangeException($"Use {MinPassword} to {MaxPassword} characters.");
        }
    }

    private static void RequireRole(UserRole role)
    {
        if (!Enum.IsDefined(role))
        {
            throw new UserChangeException("Choose a role.");
        }
    }

    private static void RequireNotOwn(ConsoleUser admin, ConsoleUser user, string what)
    {
        if (admin.Id == user.Id)
        {
            throw new UserChangeException($"You can't {what}. Ask another Admin.");
        }
    }

    private static void RequireFree(List<ConsoleUser> users, string? name, string? email, string? exceptId)
    {
        if (name is not null && users.Exists(u => u.Id != exceptId && string.Equals(u.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new UserChangeException($"The user name {name} is taken.");
        }

        if (email is not null && users.Exists(u => u.Id != exceptId && string.Equals(u.Email, email, StringComparison.OrdinalIgnoreCase)))
        {
            throw new UserChangeException("Another user has this email address.");
        }
    }

    // No "@": a user name can then never be someone else's email address at sign-in.
    private static string CleanName(string? name) =>
        NameRule().IsMatch(name?.Trim() ?? "") ? name!.Trim() : throw new UserChangeException("A user name has 2 to 40 letters, digits, dots, dashes or underscores.");

    private static string? CleanEmail(string? email)
    {
        string value = email?.Trim() ?? "";
        return value.Length == 0 ? null
            : value.Length <= 254 && !value.Any(c => char.IsControl(c) || char.IsWhiteSpace(c)) && MailAddress.TryCreate(value, out var address) && address.Address == value ? value
            : throw new UserChangeException("This is not an email address.");
    }

    private async Task AuditAsync(string actor, string action, string userId, string detail) =>
        await audit.WriteAsync(new AuditRecord { Time = time.GetUtcNow(), Actor = actor, Action = action, Target = userId, Result = AuditResults.Succeeded, Detail = detail })
            .ConfigureAwait(false);

    [GeneratedRegex(@"^[\p{L}\p{Nd}._-]{2,40}\z")]
    private static partial Regex NameRule();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Mail for {Subject} did not go out: {Cause}")]
    private static partial void LogMailFailed(ILogger logger, string subject, string cause);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The time of a sign-in was not saved: {Cause}")]
    private static partial void LogNotSaved(ILogger logger, string cause);

    [LoggerMessage(Level = LogLevel.Error, Message = "No Admin can sign in: none has a password and this master has no admin password. Set MirbadLLM__AdminPassword and restart MirbadLLM; it signs in the first Admin.")]
    private static partial void LogNobodyCanSignIn(ILogger logger);
}
