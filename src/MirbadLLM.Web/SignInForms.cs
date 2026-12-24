using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace MirbadLLM.Web;

/// <summary>
/// The forms that carry a password or a link: sign-in, forgot password, set password, first Admin and the two of Profile.
/// All are ordinary POSTs, so no password travels over a circuit; all check the antiforgery token before anything else and
/// share the limit of <see cref="AdminPasswordGuard"/>.
/// </summary>
public static class SignInForms
{
    public const string LoginPath = "/login/submit";
    public const string ForgotPath = "/forgot-password/submit";
    public const string SetPath = "/set-password/submit";
    public const string FirstPath = "/first-admin/submit";
    public const string ProfilePasswordPath = "/profile/password";
    public const string ProfileEmailPath = "/profile/email";

    public static void MapSignInForms(this IEndpointRouteBuilder endpoints, string limiter)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        // Paths of their own: Blazor's form handling also listens for POSTs to a page's own route ("/login").
        endpoints.MapPost(LoginPath, async (HttpContext http, IAntiforgery antiforgery, UserAccounts accounts, CancellationToken ct) =>
        {
            // Read before the token is checked, for the address to return to only. SignInPages keeps it only when it is local.
            string? returnUrl = http.Request.HasFormContentType ? (await http.Request.ReadFormAsync(ct))["returnUrl"].ToString() : null;
            if (await FormAsync(http, antiforgery) is not { } form)
            {
                return Results.Redirect(SignInPages.Login(SignInPages.Expired, returnUrl));
            }

            if (await accounts.SignInAsync(form["username"].ToString(), form["password"].ToString(), ct) is not { } user)
            {
                // One answer for a wrong name, a wrong password and a user who is off.
                return Results.Redirect(SignInPages.Login(SignInPages.Wrong, returnUrl));
            }

            await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, user);
            // Only a same-app path, so a crafted returnUrl cannot turn this into an open redirect.
            return Results.Redirect(LocalAddress.Is(returnUrl) ? returnUrl : "/");
        }).AllowAnonymous().RequireRateLimiting(limiter);

        endpoints.MapPost(ForgotPath, async (HttpContext http, IAntiforgery antiforgery, UserAccounts accounts) =>
        {
            if (await FormAsync(http, antiforgery) is not { } form)
            {
                return Results.Redirect(SignInPages.Forgot(SignInPages.Expired));
            }

            _ = accounts.RequestResetAsync(form["username"].ToString()); // not awaited: the answer is the same for everyone, in the same time
            return Results.Redirect(SignInPages.Forgot(SignInPages.Sent));
        }).AllowAnonymous().RequireRateLimiting(limiter);

        endpoints.MapPost(SetPath, async (HttpContext http, IAntiforgery antiforgery, UserAccounts accounts, CancellationToken ct) =>
        {
            if (await FormAsync(http, antiforgery) is not { } form)
            {
                return Results.Redirect(SignInPages.SetPassword(SignInPages.Expired, null));
            }

            string token = form["token"].ToString(), password = form["next"].ToString();
            if (SignInPages.Refusal("", password, form["confirm"].ToString()) is { } refusal)
            {
                return Results.Redirect(SignInPages.SetPassword(refusal, token));
            }

            if (await accounts.SetPasswordAsync(token, password, ct) is null)
            {
                return Results.Redirect(SignInPages.SetPassword(null, null)); // the page says the link is no longer good
            }

            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.Redirect(SignInPages.Login(SignInPages.Changed));
        }).AllowAnonymous().RequireRateLimiting(limiter);

        endpoints.MapPost(FirstPath, async (HttpContext http, IAntiforgery antiforgery, UserAccounts accounts, CancellationToken ct) =>
        {
            if (!accounts.NeedsFirstAdmin)
            {
                return Results.Redirect(SignInPages.Login());
            }

            if (await FormAsync(http, antiforgery) is not { } form)
            {
                return Results.Redirect(SignInPages.FirstAdmin(SignInPages.Expired));
            }

            string name = form["username"].ToString(), password = form["next"].ToString();
            if (SignInPages.Refusal("", password, form["confirm"].ToString()) is { } refusal)
            {
                return Results.Redirect(SignInPages.FirstAdmin(refusal));
            }

            try
            {
                await accounts.CreateFirstAdminAsync(name, form["email"].ToString(), password, ct);
            }
            catch (UserChangeException)
            {
                return Results.Redirect(accounts.NeedsFirstAdmin ? SignInPages.FirstAdmin(SignInPages.Name) : SignInPages.Login());
            }

            if (await accounts.SignInAsync(name, password, ct) is { } user)
            {
                await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, user);
            }

            return Results.Redirect("/");
        }).AllowAnonymous().RequireRateLimiting(limiter);

        endpoints.MapPost(ProfilePasswordPath, async (HttpContext http, IAntiforgery antiforgery, UserAccounts accounts, CancellationToken ct) =>
        {
            if (await FormAsync(http, antiforgery) is not { } form)
            {
                return Results.Redirect(SignInPages.Profile(SignInPages.Expired));
            }

            string current = form["current"].ToString(), next = form["next"].ToString();
            // Profile prints each refusal on its field. The browser checks the same rules before it sends; this is the check that counts.
            string? refusal = SignInPages.Refusal(current, next, form["confirm"].ToString())
                ?? (await accounts.ChangePasswordAsync(http.User, current, next, ct) ? null : SignInPages.Wrong);
            if (refusal is not null)
            {
                return Results.Redirect(SignInPages.Profile(refusal));
            }

            // Every session of this user ended with the change; this cookie is cleared now.
            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.Redirect(SignInPages.Login(SignInPages.Changed));
        }).RequireRateLimiting(limiter);

        endpoints.MapPost(ProfileEmailPath, async (HttpContext http, IAntiforgery antiforgery, UserAccounts accounts, CancellationToken ct) =>
        {
            if (await FormAsync(http, antiforgery) is not { } form)
            {
                return Results.Redirect(SignInPages.Profile(SignInPages.Expired));
            }

            try
            {
                bool changed = await accounts.ChangeEmailAsync(http.User, form["password"].ToString(), form["email"].ToString(), ct);
                return Results.Redirect(SignInPages.Profile(changed ? SignInPages.EmailChanged : SignInPages.EmailWrong));
            }
            catch (UserChangeException)
            {
                return Results.Redirect(SignInPages.Profile(SignInPages.EmailRefused));
            }
        }).RequireRateLimiting(limiter);

        endpoints.MapPost("/logout", async (HttpContext http) =>
        {
            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.Redirect(SignInPages.AfterSignOut(http.Request));
        }).AllowAnonymous();
    }

    // Null for a stale form (open too long, or in another tab): nothing in it was looked at.
    private static async Task<IFormCollection?> FormAsync(HttpContext http, IAntiforgery antiforgery)
    {
        try
        {
            await antiforgery.ValidateRequestAsync(http);
            return await http.Request.ReadFormAsync(http.RequestAborted);
        }
        catch (AntiforgeryValidationException)
        {
            return null;
        }
    }
}
