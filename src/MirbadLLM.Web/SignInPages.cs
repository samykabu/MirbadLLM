using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;

namespace MirbadLLM.Web;

/// <summary>
/// An address inside this console, taken from a request (a return address, a referrer, a failed address). Such text
/// is written by whoever made the request, so it is used as a link or a redirect only when it is local.
/// </summary>
public static class LocalAddress
{
    /// <summary>How much of an address a page prints.</summary>
    public const int ShownLength = 120;

    /// <summary>
    /// True for a path of this console ("/models/x?tab=1"). False for anything a browser could read as another site:
    /// an absolute address, "//host", "/\host" (browsers read the backslash as a slash) and any address with a control
    /// character (browsers drop tabs and line breaks, which turns "/\t/host" into "//host").
    /// </summary>
    public static bool Is([NotNullWhen(true)] string? address) =>
        address is { Length: > 0 } && address[0] == '/' && (address.Length == 1 || (address[1] != '/' && address[1] != '\\'))
        && !address.Any(char.IsControl);

    /// <summary>The address a request came from, when its Referer header names a page of this console; else null.</summary>
    public static string? CameFrom(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!Uri.TryCreate(request.Headers.Referer.ToString(), UriKind.Absolute, out var from)
            || !string.Equals(from.Authority, request.Host.Value, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string address = from.PathAndQuery;
        return Is(address) ? address : null;
    }

    /// <summary>The address as a page prints it: cut after <see cref="ShownLength"/> characters. The page still escapes it.</summary>
    public static string Shown(string address)
    {
        ArgumentNullException.ThrowIfNull(address);
        return address.Length <= ShownLength ? address : address[..ShownLength] + "…";
    }
}

/// <summary>
/// Where the sign-in, sign-out and password endpoints send the browser, and the word that tells Sign in or Admin
/// profile which state to show (redesign changes.md 1.33 to 1.37). The word travels in the query string. Nothing
/// secret does: no password, no token, and not the length of a refused password.
/// </summary>
public static class SignInPages
{
    /// <summary>Sign in: the password was wrong. Admin profile: the current password was wrong.</summary>
    public const string Wrong = "wrong";

    /// <summary>Too many tries from this address; the password was not read.</summary>
    public const string Paused = "limit";

    /// <summary>The form's antiforgery token was not accepted; the password was not read.</summary>
    public const string Expired = "expired";

    /// <summary>Sign in, after Sign out.</summary>
    public const string SignedOut = "out";

    /// <summary>Sign in, after the user's password was changed or set.</summary>
    public const string Changed = "changed";

    /// <summary>Admin profile: the new password has fewer than 12 or more than 256 characters.</summary>
    public const string Length = "length";

    /// <summary>Admin profile: the two new-password fields differ.</summary>
    public const string NoMatch = "nomatch";

    /// <summary>Admin profile: the new password equals what was entered as the current one.</summary>
    public const string Same = "same";

    /// <summary>Forgot password, after the form was sent; the same for an address nobody has.</summary>
    public const string Sent = "sent";

    /// <summary>First Admin: the user name or the email address was refused.</summary>
    public const string Name = "name";

    /// <summary>Profile: the email address was changed.</summary>
    public const string EmailChanged = "email";

    /// <summary>Profile: the password given for a new email address was wrong.</summary>
    public const string EmailWrong = "email-wrong";

    /// <summary>Profile: the new email address is not one, or another user has it.</summary>
    public const string EmailRefused = "email-refused";

    private const string LoginPath = "/login";
    private const int MaxRejectedForm = 16 * 1024;
    private const string ProfilePath = "/profile";

    /// <summary>
    /// The Sign in page in <paramref name="state"/>. <paramref name="returnUrl"/> is kept only when it is local
    /// (<see cref="LocalAddress.Is"/>), so a crafted form or link cannot send the admin to another site after sign-in.
    /// </summary>
    public static string Login(string? state = null, string? returnUrl = null, DateTimeOffset? until = null) =>
        Page(LoginPath, state, until, LocalAddress.Is(returnUrl) ? returnUrl : null);

    /// <summary>The Forgot password page in <paramref name="state"/>.</summary>
    public static string Forgot(string? state = null, DateTimeOffset? until = null) => Page("/forgot-password", state, until, null);

    /// <summary>The first Admin page in <paramref name="state"/>.</summary>
    public static string FirstAdmin(string? state = null, DateTimeOffset? until = null) => Page("/first-admin", state, until, null);

    /// <summary>The Set password page; with <paramref name="token"/> the link is still open there.</summary>
    public static string SetPassword(string? state, string? token, DateTimeOffset? until = null)
    {
        string page = Page("/set-password", state, until, null);
        return string.IsNullOrEmpty(token) ? page : QueryHelpers.AddQueryString(page, "token", token);
    }

    /// <summary>The Profile page in <paramref name="state"/>.</summary>
    public static string Profile(string state, DateTimeOffset? until = null) => Page(ProfilePath, state, until, null);

    /// <summary>
    /// Why a password change is refused before the saved password is read, or null. It is decided from what was sent
    /// alone, so the answer says nothing about the saved password.
    /// </summary>
    public static string? Refusal(string current, string next, string confirm)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(next);
        ArgumentNullException.ThrowIfNull(confirm);
        return next.Length is < 12 or > 256 ? Length
            : !string.Equals(next, confirm, StringComparison.Ordinal) ? NoMatch
            : string.Equals(next, current, StringComparison.Ordinal) ? Same
            : null;
    }

    /// <summary>
    /// The whole seconds left of a pause that ends at <paramref name="until"/> (Unix seconds, as <see cref="Login"/>
    /// writes it): 0 when it is over or unreadable, and never more than the limiter's window, so a crafted link
    /// cannot switch a form off for longer than a real pause lasts.
    /// </summary>
    public static int SecondsLeft(string? until, DateTimeOffset now)
    {
        if (!long.TryParse(until, NumberStyles.None, CultureInfo.InvariantCulture, out long end))
        {
            return 0;
        }

        return (int)Math.Clamp(end - now.ToUnixTimeSeconds(), 0, (long)AdminPasswordGuard.Window.TotalSeconds);
    }

    /// <summary>
    /// What a page before sign-in shows for the words in its address: the state and the seconds left of a pause. A pause
    /// that ended is no state; one that runs keeps the status the limiter answers with.
    /// </summary>
    public static (string? State, int Left) Open(string? state, string? until, HttpContext? http)
    {
        int left = SecondsLeft(until, DateTimeOffset.UtcNow);
        if (state != Paused)
        {
            return (state, 0);
        }

        if (left > 0 && http is { Response.HasStarted: false })
        {
            http.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        }

        return left > 0 ? (Paused, left) : (null, 0);
    }

    /// <summary>
    /// Where a request the password limiter rejected is sent: the page of its form, in the "too many tries" state with
    /// the moment the pause ends. Null for any other request (it keeps the plain 429). The form is read only for the
    /// address to return to.
    /// </summary>
    public static async Task<string?> PausedPageAsync(HttpContext http, RateLimitLease lease, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(lease);
        string path = http.Request.Path.Value?.ToLowerInvariant() ?? "";
        if (!HttpMethods.IsPost(http.Request.Method))
        {
            return null;
        }

        var wait = lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan retry) && retry > TimeSpan.Zero ? retry : AdminPasswordGuard.Window;
        // A second more than the limiter says, so the page never turns its form on before the limiter does.
        var until = DateTimeOffset.UtcNow + wait + TimeSpan.FromSeconds(1);
        switch (path)
        {
            case SignInForms.ProfilePasswordPath or SignInForms.ProfileEmailPath:
                return Profile(Paused, until);
            case SignInForms.ForgotPath:
                return Forgot(Paused, until);
            case SignInForms.FirstPath:
                return FirstAdmin(Paused, until);
            case SignInForms.SetPath:
                return SetPassword(Paused, null, until); // the form was not read, so the user opens their link again
            case SignInForms.LoginPath:
                break;
            default:
                return null;
        }

        string? returnUrl = null;
        // A rejected request is not worth reading a large body for: the sign-in form is a few hundred bytes.
        if (http.Request.HasFormContentType && http.Request.ContentLength is > 0 and <= MaxRejectedForm)
        {
            try
            {
                returnUrl = (await http.Request.ReadFormAsync(ct).ConfigureAwait(false))["returnUrl"].ToString();
            }
            catch (Exception e) when (e is InvalidDataException or IOException)
            {
                // A form that cannot be read has no address to return to.
            }
        }

        return Login(Paused, returnUrl, until);
    }

    /// <summary>
    /// The Sign in page after Sign out, with the page the admin was on as the address to return to (never Sign in
    /// itself, and not the Overview, which is where sign-in leads anyway).
    /// </summary>
    public static string AfterSignOut(HttpRequest request)
    {
        string? from = LocalAddress.CameFrom(request);
        bool worthKeeping = from is not null && from != "/" && !from.StartsWith(LoginPath, StringComparison.OrdinalIgnoreCase);
        return Login(SignedOut, worthKeeping ? from : null);
    }

    private static string Page(string path, string? state, DateTimeOffset? until, string? returnUrl)
    {
        var query = new List<KeyValuePair<string, string?>>(3);
        if (!string.IsNullOrEmpty(state))
        {
            query.Add(new("state", state));
        }

        if (until is { } end)
        {
            query.Add(new("until", end.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)));
        }

        if (returnUrl is not null)
        {
            query.Add(new("returnUrl", returnUrl));
        }

        return QueryHelpers.AddQueryString(path, query);
    }
}
