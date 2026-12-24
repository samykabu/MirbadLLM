using Bunit;
using Bunit.TestDoubles;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Core;
using MirbadLLM.Web;

namespace MirbadLLM.UnitTests;

internal static class TestUser
{
    /// <summary>Signs the component test in as the seeded user of this role, with the console's own role checks.</summary>
    internal static BunitAuthorizationContext SignIn(this BunitContext ctx, UserRole role = UserRole.Admin, BunitAuthorizationContext? auth = null)
    {
        auth ??= ctx.AddAuthorization();
        auth.SetAuthorized(TestAdmin.Id(role));
        auth.SetClaims([.. TestAdmin.Session(role).Claims]);
        ctx.Services.AddSingleton(TestAdmin.Accounts());
        ctx.Services.AddScoped<CurrentUser>();
        return auth;
    }
}
