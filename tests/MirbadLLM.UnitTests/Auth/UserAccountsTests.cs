using System.Security.Claims;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.UnitTests.Agent;
using MirbadLLM.UnitTests.Multinode.Fakes;
using MirbadLLM.Web;

namespace MirbadLLM.UnitTests.Auth;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>The rules of the console users (<see cref="UserAccounts"/>), over a real <c>users.json</c> and a fake mail sender.</summary>
public sealed class UserAccountsTests : IDisposable
{
    private const string AdminPassword = "the-admin-password";
    private const string NewPassword = "a-new-long-password";

    private readonly DirectoryInfo _data = Directory.CreateTempSubdirectory("mirbadllm-accounts-");
    private readonly ManualClock _time = new(new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero));
    private readonly RecordingMail _mail = new();
    private readonly RecordingAudit _audit = new();
    private readonly CapturedLogs _logs = new();
    private MailOptions _mailOptions = new() { Host = "mail.example.test", From = "mirbad@example.test", PublicUrl = "https://mirbad.example.test" };
    private JsonUserStore _store = null!;
    private UserAccounts _accounts = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string UsersFile => Path.Combine(_data.FullName, JsonUserStore.FileName);

    public UserAccountsTests() => Open();

    public void Dispose()
    {
        _store.Dispose();
        _data.Delete(recursive: true);
    }

    // The same files again: what a restart of the master sees.
    private void Open(string? adminPassword = AdminPassword)
    {
        _store?.Dispose();
        var options = Options.Create(new MirbadLLMOptions { DataPath = _data.FullName });
        using var loggers = new LoggerFactory([_logs]);
        _store = new JsonUserStore(options, NullLogger<JsonUserStore>.Instance);
        _accounts = new UserAccounts(_store, new AdminCredential(Options.Create(new AuthOptions { AdminPassword = adminPassword }), options),
            _mail, Options.Create(_mailOptions), _audit, _time, loggers.CreateLogger<UserAccounts>());
    }

    private async Task<ClaimsPrincipal> AdminAsync()
    {
        await _accounts.EnsureFirstAdminAsync(Ct);
        return (await _accounts.SignInAsync("admin", AdminPassword, Ct))!;
    }

    // Adds a user who has chosen a password, and signs them in.
    private async Task<ClaimsPrincipal> UserAsync(ClaimsPrincipal admin, string name, UserRole role)
    {
        await _accounts.AddAsync(admin, name, name + "@example.test", role, Ct);
        await _accounts.SetPasswordAsync(_mail.LastToken, NewPassword, Ct);
        return (await _accounts.SignInAsync(name, NewPassword, Ct))!;
    }

    private string IdOf(string name) => _store.Find(name)!.Id;

    // ---------- the first Admin and the admin password ----------

    [Fact]
    public async Task TheAdminPassword_MakesTheFirstAdmin_Once_AndSignsThemIn()
    {
        Assert.False(_accounts.NeedsFirstAdmin); // there is a password, so the first-visit page never opens
        await _accounts.EnsureFirstAdminAsync(Ct);
        Open();
        await _accounts.EnsureFirstAdminAsync(Ct);

        var user = Assert.Single(_store.List());
        Assert.Equal(("admin", UserRole.Admin, true), (user.Name, user.Role, user.First));
        Assert.Null(await _accounts.SignInAsync("admin", "wrong", Ct));
        Assert.Equal(UserRole.Admin, _accounts.RoleOf(await _accounts.SignInAsync("ADMIN", AdminPassword, Ct)));
        Assert.DoesNotContain(_audit.Lines, l => l.Action == AuditActions.UserEmergencySignIn); // it is their password until they set one
    }

    [Fact]
    public async Task AfterTheFirstAdminSetsAPassword_TheAdminPasswordIsTheEmergencySignIn_AndEachUseIsAudited()
    {
        var admin = await AdminAsync();
        Assert.True(await _accounts.ChangePasswordAsync(admin, AdminPassword, NewPassword, Ct));
        Assert.Null(_accounts.RoleOf(admin)); // their sessions ended

        Assert.NotNull(await _accounts.SignInAsync("admin", NewPassword, Ct));
        Assert.DoesNotContain(_audit.Lines, l => l.Action == AuditActions.UserEmergencySignIn);
        var emergency = await _accounts.SignInAsync("admin", AdminPassword, Ct);
        Assert.Equal(UserRole.Admin, _accounts.RoleOf(emergency));
        Assert.Single(_audit.Lines, l => l.Action == AuditActions.UserEmergencySignIn);

        // The master's password was changed (it needs a restart): the sessions it opened end.
        Open("another-admin-password");
        Assert.Null(_accounts.RoleOf(emergency));
    }

    [Fact]
    public async Task TheAdminPassword_SignsInNobodyButTheFirstAdmin()
    {
        var admin = await AdminAsync();
        await UserAsync(admin, "second", UserRole.Admin);

        Assert.Null(await _accounts.SignInAsync("second", AdminPassword, Ct));
        Assert.Null(await _accounts.SignInAsync("nobody", AdminPassword, Ct));
        Assert.Null(await _accounts.SignInAsync("", AdminPassword, Ct));
    }

    [Fact]
    public async Task ANewMasterWithoutAPassword_LetsTheFirstVisitCreateOneAdmin_AndThenCloses()
    {
        Open(adminPassword: null);
        await _accounts.EnsureFirstAdminAsync(Ct);
        Assert.True(_accounts.NeedsFirstAdmin);

        await _accounts.CreateFirstAdminAsync("noor", null, NewPassword, Ct);

        Assert.False(_accounts.NeedsFirstAdmin);
        await Assert.ThrowsAsync<UserChangeException>(() => _accounts.CreateFirstAdminAsync("late", null, NewPassword, Ct));
        Assert.Equal(UserRole.Admin, _accounts.RoleOf(await _accounts.SignInAsync("noor", NewPassword, Ct)));
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("""{"Version":1,"Users":[]}""")]
    public async Task UsersThatCannotBeRead_AreNeverOverwritten_AndOnlyTheAdminPasswordSignsIn(string content)
    {
        await File.WriteAllTextAsync(UsersFile, content, Ct);
        Open();
        await _accounts.EnsureFirstAdminAsync(Ct);

        Assert.True(_accounts.UsersUnreadable);
        Assert.False(_accounts.NeedsFirstAdmin); // damage is not "nobody yet"
        Assert.Null(await _accounts.SignInAsync("admin", "wrong", Ct));
        var emergency = await _accounts.SignInAsync("admin", AdminPassword, Ct);
        Assert.Equal(UserRole.Admin, _accounts.RoleOf(emergency));
        Assert.Single(_audit.Lines, l => l.Action == AuditActions.UserEmergencySignIn);
        await Assert.ThrowsAsync<InvalidOperationException>(() => _accounts.AddAsync(emergency, "x-user", "x@example.test", UserRole.Viewer, Ct));
        Assert.Equal(content, await File.ReadAllTextAsync(UsersFile, Ct));

        // Without an admin password a damaged file must not open the console to the first visitor either.
        Open(adminPassword: null);
        Assert.False(_accounts.NeedsFirstAdmin);
    }

    // ---------- invites and links ----------

    [Fact]
    public async Task AnInvite_IsMailed_WorksOnceWithin24Hours_AndIsKeptAsAHashOnly()
    {
        var admin = await AdminAsync();
        var outcome = await _accounts.AddAsync(admin, "omar", "omar@example.test", UserRole.Operator, Ct);

        Assert.Null(outcome.Token); // mailed, so not shown
        var mail = Assert.Single(_mail.Sent);
        Assert.Equal("omar@example.test", mail.Address);
        Assert.Contains("https://mirbad.example.test/set-password?token=", mail.Text, StringComparison.Ordinal);
        string token = _mail.LastToken;
        Assert.DoesNotContain(token, await File.ReadAllTextAsync(UsersFile, Ct), StringComparison.Ordinal);
        Assert.DoesNotContain(_audit.Lines, l => (l.Detail + l.Target).Contains(token, StringComparison.Ordinal));

        Assert.Null(await _accounts.SignInAsync("omar", "", Ct));
        _time.Advance(TimeSpan.FromHours(23.9));
        Assert.Equal("omar", _accounts.FindLink(token)?.Name);
        Assert.NotNull(await _accounts.SetPasswordAsync(token, NewPassword, Ct));
        Assert.Null(await _accounts.SetPasswordAsync(token, NewPassword + "2", Ct));
        Assert.Equal(UserRole.Operator, _accounts.RoleOf(await _accounts.SignInAsync("omar@example.test", NewPassword, Ct)));
    }

    [Fact]
    public async Task ALink_EndsWithItsTime_WithANewerOne_AndWhenItsUserIsTurnedOff()
    {
        var admin = await AdminAsync();
        await _accounts.AddAsync(admin, "omar", "omar@example.test", UserRole.Viewer, Ct);
        string first = _mail.LastToken;
        await _accounts.SendLinkAsync(admin, IdOf("omar"), Ct);
        string second = _mail.LastToken;

        Assert.Null(_accounts.FindLink(first));
        Assert.NotNull(_accounts.FindLink(second));
        _time.Advance(UserAccounts.InviteLife);
        Assert.Null(_accounts.FindLink(second));

        await _accounts.SendLinkAsync(admin, IdOf("omar"), Ct);
        string third = _mail.LastToken;
        await _accounts.SetEnabledAsync(admin, IdOf("omar"), false, Ct);
        Assert.Null(await _accounts.SetPasswordAsync(third, NewPassword, Ct));
        await Assert.ThrowsAsync<UserChangeException>(() => _accounts.SendLinkAsync(admin, IdOf("omar"), Ct));
        Assert.Null(_accounts.FindLink(null));
        Assert.Null(_accounts.FindLink(new string('x', 5000)));
    }

    [Fact]
    public async Task TwoRequestsWithOneLink_CannotBothUseIt()
    {
        var admin = await AdminAsync();
        await _accounts.AddAsync(admin, "omar", "omar@example.test", UserRole.Viewer, Ct);
        string token = _mail.LastToken;

        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(i => Task.Run(() => _accounts.SetPasswordAsync(token, NewPassword + i, Ct))));

        Assert.Single(results, r => r is not null);
    }

    [Fact]
    public async Task WhenMailIsNotSetUp_OrFails_TheAdminGetsTheLinkToPassOn_AndNothingSecretIsLogged()
    {
        var admin = await AdminAsync();
        _mail.Fails = true;
        var failed = await _accounts.AddAsync(admin, "omar", "omar@example.test", UserRole.Viewer, Ct);
        Assert.NotNull(_accounts.FindLink(failed.Token));
        Assert.Contains("not sent", failed.MailProblem, StringComparison.Ordinal);
        Assert.DoesNotContain(failed.Token!, failed.ToString(), StringComparison.Ordinal);

        _mailOptions = new MailOptions();
        Open();
        var unset = await _accounts.SendLinkAsync(admin, IdOf("omar"), Ct);
        Assert.NotNull(_accounts.FindLink(unset.Token));
        Assert.Contains("not set up", unset.MailProblem, StringComparison.Ordinal);

        string logged = string.Join('\n', _logs.Messages) + string.Join('\n', _audit.Lines.Select(l => l.Detail));
        Assert.DoesNotContain(failed.Token!, logged, StringComparison.Ordinal);
        Assert.DoesNotContain(unset.Token!, logged, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ForgotPassword_MailsAUserOnce_AndSaysNothingAboutAnyoneElse()
    {
        var admin = await AdminAsync();
        await UserAsync(admin, "omar", UserRole.Viewer);
        _mail.Sent.Clear();

        await _accounts.RequestResetAsync("nobody@example.test");
        await _accounts.RequestResetAsync("admin"); // no email address
        await _accounts.RequestResetAsync(null);
        Assert.Empty(_mail.Sent);

        await _accounts.RequestResetAsync("OMAR@example.test");
        await _accounts.RequestResetAsync("omar"); // within the pause: the form cannot fill a mailbox
        Assert.Single(_mail.Sent);
        string token = _mail.LastToken;
        Assert.NotNull(await _accounts.SignInAsync("omar", NewPassword, Ct)); // asking changes nothing yet

        _time.Advance(UserAccounts.ResetLife);
        Assert.Null(_accounts.FindLink(token)); // 30 minutes
        await _accounts.RequestResetAsync("omar");
        Assert.Equal(2, _mail.Sent.Count);
        Assert.NotNull(await _accounts.SetPasswordAsync(_mail.LastToken, "yet-another-password", Ct));
        Assert.Null(await _accounts.SignInAsync("omar", NewPassword, Ct));
    }

    [Fact]
    public async Task ForgotPassword_LeavesAnOpenInviteAsItIs()
    {
        var admin = await AdminAsync();
        await _accounts.AddAsync(admin, "omar", "omar@example.test", UserRole.Viewer, Ct);
        string invite = _mail.LastToken;
        _time.Advance(TimeSpan.FromHours(1));

        await _accounts.RequestResetAsync("omar");
        Assert.Single(_mail.Sent);
        Assert.NotNull(_accounts.FindLink(invite));

        _time.Advance(UserAccounts.InviteLife); // an invite that ended no longer stands in the way
        await _accounts.RequestResetAsync("omar");
        Assert.Equal(2, _mail.Sent.Count);
    }

    // ---------- changes by an Admin ----------

    [Fact]
    public async Task ARoleChange_AndTurningOff_EndTheUsersSessions()
    {
        var admin = await AdminAsync();
        var omar = await UserAsync(admin, "omar", UserRole.Viewer);
        Assert.Equal(UserRole.Viewer, _accounts.RoleOf(omar));

        await _accounts.SetRoleAsync(admin, IdOf("omar"), UserRole.Operator, Ct);
        Assert.Null(_accounts.RoleOf(omar));
        omar = (await _accounts.SignInAsync("omar", NewPassword, Ct))!;
        Assert.Equal(UserRole.Operator, _accounts.RoleOf(omar));

        await _accounts.SetEnabledAsync(admin, IdOf("omar"), false, Ct);
        Assert.Null(_accounts.RoleOf(omar));
        Assert.Null(await _accounts.SignInAsync("omar", NewPassword, Ct));
        await _accounts.SetEnabledAsync(admin, IdOf("omar"), true, Ct);
        Assert.Null(_accounts.RoleOf(omar)); // the old session does not come back
        Assert.NotNull(await _accounts.SignInAsync("omar", NewPassword, Ct));
        Assert.All(_audit.Lines, l => Assert.True(l.Actor == AuditActors.Config || l.Actor.StartsWith("user:", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task AnAdmin_CannotLowerOrTurnOffThemselves_AndOneAdminAlwaysStays()
    {
        var admin = await AdminAsync();
        await Assert.ThrowsAsync<UserChangeException>(() => _accounts.SetRoleAsync(admin, IdOf("admin"), UserRole.Viewer, Ct));
        await Assert.ThrowsAsync<UserChangeException>(() => _accounts.SetEnabledAsync(admin, IdOf("admin"), false, Ct));

        var second = await UserAsync(admin, "second", UserRole.Admin);
        // Each lowers the other at the same moment: one of the two must fail.
        var both = await Task.WhenAll(
            Attempt(() => _accounts.SetRoleAsync(admin, IdOf("second"), UserRole.Viewer, Ct)),
            Attempt(() => _accounts.SetRoleAsync(second, IdOf("admin"), UserRole.Viewer, Ct)));
        Assert.Contains(false, both);
        Assert.Contains(_store.List(), u => u is { Role: UserRole.Admin, Enabled: true });

        static async Task<bool> Attempt(Func<Task> change)
        {
            try
            {
                await change();
                return true;
            }
            catch (Exception ex) when (ex is UserChangeException or RoleRequiredException)
            {
                return false;
            }
        }
    }

    [Theory]
    [InlineData(UserRole.Viewer)]
    [InlineData(UserRole.Operator)]
    public async Task NoOneButAnAdmin_ReadsOrChangesUsers(UserRole role)
    {
        var admin = await AdminAsync();
        var user = await UserAsync(admin, "omar", role);
        string id = IdOf("admin");

        Assert.Throws<RoleRequiredException>(() => _accounts.List(user));
        await Assert.ThrowsAsync<RoleRequiredException>(() => _accounts.AddAsync(user, "new", "new@example.test", UserRole.Admin, Ct));
        await Assert.ThrowsAsync<RoleRequiredException>(() => _accounts.SetRoleAsync(user, IdOf("omar"), UserRole.Admin, Ct));
        await Assert.ThrowsAsync<RoleRequiredException>(() => _accounts.SetEnabledAsync(user, id, false, Ct));
        await Assert.ThrowsAsync<RoleRequiredException>(() => _accounts.SendLinkAsync(user, id, Ct));
        await Assert.ThrowsAsync<RoleRequiredException>(() => _accounts.SendLinkAsync(null, id, Ct));
        Assert.Equal(2, _store.List().Count);
    }

    [Theory]
    [InlineData("a", "a@example.test")]
    [InlineData("two words", "a@example.test")]
    [InlineData("mail@name", "a@example.test")]
    [InlineData("good", "not-an-address")]
    [InlineData("good", "")]
    [InlineData("good", "a@example.test\r\nBcc: b@example.test")]
    [InlineData("good", "Name <a@example.test>")]
    [InlineData("ADMIN", "a@example.test")]
    [InlineData("good", "OMAR@example.test")]
    public async Task ANameOrAddress_ThatCannotBeUsed_IsRefused(string name, string email)
    {
        var admin = await AdminAsync();
        await _accounts.AddAsync(admin, "omar", "omar@example.test", UserRole.Viewer, Ct);

        await Assert.ThrowsAsync<UserChangeException>(() => _accounts.AddAsync(admin, name, email, UserRole.Viewer, Ct));
        Assert.Equal(2, _store.List().Count);
    }

    // ---------- own profile ----------

    [Fact]
    public async Task AUser_ChangesTheirOwnPasswordAndEmail_WithTheCurrentPassword()
    {
        var admin = await AdminAsync();
        var omar = await UserAsync(admin, "omar", UserRole.Viewer);

        Assert.False(await _accounts.ChangeEmailAsync(omar, "wrong", "new@example.test", Ct));
        await Assert.ThrowsAsync<UserChangeException>(() => _accounts.ChangeEmailAsync(omar, NewPassword, "nonsense", Ct));
        Assert.True(await _accounts.ChangeEmailAsync(omar, NewPassword, "new@example.test", Ct));
        Assert.Equal("new@example.test", _store.Find("omar")!.Email);
        Assert.Equal(UserRole.Viewer, _accounts.RoleOf(omar));

        Assert.False(await _accounts.ChangePasswordAsync(omar, "wrong", "another-long-password", Ct));
        await Assert.ThrowsAsync<UserChangeException>(() => _accounts.ChangePasswordAsync(omar, NewPassword, "short", Ct));
        Assert.True(await _accounts.ChangePasswordAsync(omar, NewPassword, "another-long-password", Ct));
        Assert.Null(_accounts.RoleOf(omar));
        Assert.Null(await _accounts.SignInAsync("omar", NewPassword, Ct));
    }

    [Fact]
    public void ARecordOfAUser_PrintsNoHashAndNoLink()
    {
        var user = new ConsoleUser { Id = "1", Name = "omar", Stamp = "secret-stamp", PasswordHash = "secret-hash", Link = new(UserLinkKind.Reset, "secret-token", default, default) };
        Assert.DoesNotContain("secret", user.ToString(), StringComparison.Ordinal);
    }

    // ---------- mail settings ----------

    [Theory]
    [InlineData(null, "a@example.test", "https://x.test", "Host")]
    [InlineData("h", null, "https://x.test", "From")]
    [InlineData("h", "a@example.test", null, "PublicUrl")]
    [InlineData("h", "a@example.test", "file:///etc", "PublicUrl")]
    [InlineData("h", "a@example.test", "https://x.test/base/", null)]
    public void MailOptions_NameTheSettingThatIsMissing(string? host, string? from, string? url, string? missing) =>
        Assert.Equal(missing, new MailOptions { Host = host, From = from, PublicUrl = url }.Missing);

    [Fact]
    public async Task TheMailSender_WithoutSettings_SaysWhichOneIsMissing()
    {
        var sender = new SmtpMailSender(Options.Create(new MailOptions { Password = "secret-mail-password" }));
        var refused = await Assert.ThrowsAsync<MailNotSentException>(() => sender.SendAsync("a@example.test", "s", "t", Ct));
        Assert.Contains("MirbadLLM:Mail:Host", refused.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", refused.ToString(), StringComparison.Ordinal);
    }

    private sealed class RecordingAudit : IAuditLog
    {
        public System.Collections.Concurrent.ConcurrentQueue<AuditRecord> Lines { get; } = new();

        public Task WriteAsync(AuditRecord record, CancellationToken ct = default)
        {
            Lines.Enqueue(record);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<AuditRecord>> ReadAsync(AuditQuery query, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<AuditRecord>>([.. Lines]);
    }
}

/// <summary>Keeps what would have been mailed.</summary>
internal sealed class RecordingMail : IMailSender
{
    public List<(string Address, string Subject, string Text)> Sent { get; } = [];

    public bool Fails { get; set; }

    /// <summary>The token of the link in the last mail.</summary>
    public string LastToken => Sent[^1].Text.Split("token=")[1].Split('\n')[0].Trim();

    public Task SendAsync(string address, string subject, string text, CancellationToken ct = default)
    {
        if (Fails)
        {
            throw new MailNotSentException("The mail was not sent: the mail server did not answer.");
        }

        lock (Sent)
        {
            Sent.Add((address, subject, text));
        }

        return Task.CompletedTask;
    }
}
