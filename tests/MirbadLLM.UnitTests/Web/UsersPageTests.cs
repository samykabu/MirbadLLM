using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Pages;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>Access › Users, and the two parts that hide a control from a role: ActionButton's Needs and RoleOnly.</summary>
public sealed class UsersPageTests : IDisposable
{
    private readonly BunitContext _ctx = new();
    private readonly BunitAuthorizationContext _auth;

    public UsersPageTests()
    {
        _ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        _auth = _ctx.SignIn();
        _ctx.Services.AddSingleton<Toasts>();
    }

    public void Dispose() => _ctx.Dispose();

    private UserAccounts Accounts => _ctx.Services.GetRequiredService<UserAccounts>();

    private static string Text(IRenderedComponent<Users> cut, string testId) => cut.Find($"[data-testid={testId}]").TextContent.Trim();

    [Fact]
    public void TheList_ShowsEachUser_AndNoActionOnYourself()
    {
        var cut = _ctx.Render<Users>();

        Assert.Equal(3, cut.FindAll("[data-testid=users-table] tbody tr").Count);
        Assert.Equal("Operator", Text(cut, "user-role-operator"));
        Assert.Contains("(you)", Text(cut, "user-row-admin"), StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=user-change-role-admin], [data-testid=user-toggle-admin]"));
        Assert.Equal("profile", cut.Find("[data-testid=user-own]").GetAttribute("href"));
    }

    [Fact]
    public void AddingAUser_WithoutMail_ShowsTheLinkOnce()
    {
        var cut = _ctx.Render<Users>();
        cut.Find("[data-testid=add-user]").Click();
        cut.Find("[data-testid=user-name]").Change("omar");
        cut.Find("[data-testid=user-email]").Change("omar@example.test");
        cut.Find("[data-testid=user-role]").Change("Operator");
        cut.Find("[data-testid=user-form]").Submit();

        string url = Text(cut, "user-link-text");
        Assert.StartsWith("http://localhost/set-password?token=", url, StringComparison.Ordinal);
        Assert.Equal("omar", Accounts.FindLink(url.Split("token=")[1])?.Name);
        Assert.Contains("Invited", Text(cut, "user-row-omar"), StringComparison.Ordinal);
        cut.Find("[data-testid=user-link-done]").Click();
        Assert.Empty(cut.FindAll("[data-testid=user-link]"));
        Assert.DoesNotContain("token=", _ctx.Render<Users>().Markup, StringComparison.Ordinal); // another visit does not have it
    }

    [Fact]
    public void ARefusal_StaysInTheDialog()
    {
        var cut = _ctx.Render<Users>();
        cut.Find("[data-testid=add-user]").Click();
        cut.Find("[data-testid=user-name]").Change("viewer");
        cut.Find("[data-testid=user-email]").Change("other@example.test");
        cut.Find("[data-testid=user-form]").Submit();

        Assert.Contains("The user name viewer is taken.", Text(cut, "user-form-error"), StringComparison.Ordinal);
        Assert.Equal("true", cut.Find("[data-testid=user-dialog]").GetAttribute("data-open"));
    }

    [Fact]
    public void ARoleChange_AndTurningOff_AskFirst()
    {
        var cut = _ctx.Render<Users>();
        cut.Find("[data-testid=user-change-role-viewer]").Click();
        cut.Find("[data-testid=user-new-role]").Change("Operator");
        Assert.Equal("Viewer", Text(cut, "user-role-viewer"));
        cut.Find("[data-testid=user-confirm-confirm]").Click();
        Assert.Equal("Operator", Text(cut, "user-role-viewer"));

        cut.Find("[data-testid=user-toggle-operator]").Click();
        cut.Find("[data-testid=user-confirm-confirm]").Click();
        Assert.Contains("Off", Text(cut, "user-row-operator"), StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[data-testid=user-send-operator]")); // no link for a user who is off
    }

    [Fact]
    public void AnAdminWhoLostTheRole_WithThePageOpen_ChangesNothing()
    {
        var cut = _ctx.Render<Users>();
        cut.Find("[data-testid=user-toggle-viewer]").Click();
        _auth.SetClaims([.. TestAdmin.Session(UserRole.Operator).Claims]);
        cut.Find("[data-testid=user-confirm-confirm]").Click();

        Assert.Contains("Needs the Admin role", cut.Find("[data-testid=user-confirm-refusal]").TextContent, StringComparison.Ordinal);
        Assert.True(Accounts.UserOf(TestAdmin.Session(UserRole.Viewer))!.Enabled);
    }

    // ---------- controls by role ----------

    [Theory]
    [InlineData(UserRole.Admin, true)]
    [InlineData(UserRole.Operator, false)]
    public void AButtonForAnAdmin_IsOffWithItsReason_WhenItIsTheMainAction_AndLeftOutOtherwise(UserRole role, bool may)
    {
        _auth.SetClaims([.. TestAdmin.Session(role).Claims]);
        int clicks = 0;
        var main = _ctx.Render<ActionButton>(p => p.Add(b => b.Needs, UserRole.Admin).Add(b => b.Kind, ButtonKind.Primary).Add(b => b.TestId, "main")
            .Add(b => b.OnClick, EventCallback.Factory.Create<Microsoft.AspNetCore.Components.Web.MouseEventArgs>(this, () => clicks++)).AddChildContent("Go"));
        var other = _ctx.Render<ActionButton>(p => p.Add(b => b.Needs, UserRole.Admin).Add(b => b.TestId, "other").AddChildContent("Go"));
        var link = _ctx.Render<ActionButton>(p => p.Add(b => b.Needs, UserRole.Admin).Add(b => b.Kind, ButtonKind.Primary).Add(b => b.Href, "backup").Add(b => b.TestId, "link").AddChildContent("Go"));
        var raw = _ctx.Render<RoleOnly>(p => p.Add(r => r.Needs, UserRole.Admin).Add(r => r.Why, true).AddChildContent("<i>control</i>"));

        Assert.Equal(!may, main.Find("[data-testid=main]").HasAttribute("disabled"));
        Assert.Equal(!may, main.Markup.Contains("Needs the Admin role", StringComparison.Ordinal));
        Assert.Equal(may, other.FindAll("[data-testid=other]").Count == 1);
        Assert.Equal(may, link.FindAll("a[href=backup]").Count == 1);
        Assert.Equal(may, raw.FindAll("i").Count == 1);
        Assert.Equal(!may, raw.Markup.Contains("Needs the Admin role", StringComparison.Ordinal));
        if (may)
        {
            main.Find("[data-testid=main]").Click();
        }

        Assert.Equal(may ? 1 : 0, clicks);
    }
}
