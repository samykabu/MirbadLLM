using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Pki;
using MirbadLLM.Orchestration.Recovery;
using MirbadLLM.UnitTests.Downloads.Fakes;
using MirbadLLM.UnitTests.Router.Fakes;
using MirbadLLM.UnitTests.Web.Fakes;
using FakeModelRuntime = MirbadLLM.UnitTests.Web.Fakes.FakeModelRuntime;

#pragma warning disable CA1707, xUnit1051 // underscore test names; the hand-written fakes need no token.

namespace MirbadLLM.UnitTests.Recovery;

/// <summary>The console users in a backup: only in its encrypted part, as hashes and without links, and back again.</summary>
public sealed class BackupUsersTests : IDisposable
{
    private const string Passphrase = "correct horse battery staple";
    private const string AdminPassword = "the-admin-password";
    private const string UserPassword = "a-new-long-password";

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("mirbadllm-backup-users-");
    private readonly FakeModelRegistry _models = new();
    private readonly FakeApiKeyStore _keys = new();

    public void Dispose() => _root.Delete(recursive: true);

    private string Data(string name) => Directory.CreateDirectory(Path.Combine(_root.FullName, name)).FullName;

    private static IOptions<MirbadLLMOptions> At(string data) => Options.Create(new MirbadLLMOptions { DataPath = data });

    private static JsonUserStore Store(string data) => new(At(data), NullLogger<JsonUserStore>.Instance);

    // A master with the first Admin (who signs in with the admin password) and "viewer", who has a password and an open link.
    private async Task<(BackupDocument Backup, string Text)> BackupAsync(string? passphrase)
    {
        string data = Data("old-" + Guid.NewGuid().ToString("N"));
        TestAdmin.Seed(data);
        var accounts = TestAdmin.Accounts(AdminPassword, data);
        await accounts.SetPasswordAsync((await accounts.SendLinkAsync(TestAdmin.User, "viewer")).Token!, UserPassword);
        await accounts.SendLinkAsync(TestAdmin.User, "viewer");
        using var users = Store(data);
        var backups = new BackupService(_models, _keys, Options.Create(new BackupOptions { HostName = "dgx" }), TimeProvider.System, users: users,
            adminPassword: new AdminCredential(Options.Create(new AuthOptions { AdminPassword = AdminPassword }), At(data)));
        byte[] file = BackupService.Serialize(await backups.CreateAsync(passphrase));
        return (BackupService.Parse(file), System.Text.Encoding.UTF8.GetString(file));
    }

    [Fact]
    public async Task TheUsers_AreInTheEncryptedPartOnly_WithoutLinks()
    {
        var (backup, text) = await BackupAsync(Passphrase);
        Assert.DoesNotContain("viewer", text, StringComparison.Ordinal);

        var users = BackupService.DecryptSecrets(backup, Passphrase)!.Users!;
        Assert.Equal(3, users.Count);
        Assert.All(users, u => Assert.Null(u.Link));
        Assert.All(users.Where(u => u.Id != "operator"), u => Assert.NotNull(u.PasswordHash));
        Assert.DoesNotContain(users, u => u.PasswordHash?.Contains(AdminPassword, StringComparison.Ordinal) == true);

        var (plain, plainText) = await BackupAsync(null);
        Assert.Null(plain.Secrets);
        Assert.DoesNotContain("viewer", plainText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FleetRecovery_OnANewMaster_BringsTheUsersBack_AndTheySignInWithTheirPasswords()
    {
        var (backup, _) = await BackupAsync(Passphrase);
        string data = Data("new");
        File.WriteAllBytes(Path.Combine(data, RecoveryOptions.MarkerFileName), []);
        using var recovery = new FleetRecovery(At(data), Options.Create(new RecoveryOptions()), Options.Create(new MasterPkiOptions()),
            TimeProvider.System, NullLogger<FleetRecovery>.Instance, bootstrapNodeId: "dgx");

        using var ca = CertificateAuthority.Create(TimeProvider.System);
        var secrets = BackupService.DecryptSecrets(backup, Passphrase)! with { Pki = new BackupPkiSecrets { CaCertPem = ca.CertificatePem, CaKeyPem = ca.ExportPrivateKeyPem() } };
        var result = await recovery.InstallAsync(backup with { Nodes = [], Master = new BackupMasterInfo(Guid.NewGuid().ToString("N"), 1) }, secrets);

        Assert.Contains(result.Notes, n => n.StartsWith("Console users restored: 3.", StringComparison.Ordinal));
        var accounts = TestAdmin.Accounts(adminPassword: null, data); // this master has no admin password
        Assert.False(accounts.NeedsFirstAdmin);
        Assert.Equal(UserRole.Admin, accounts.RoleOf(await accounts.SignInAsync("admin", AdminPassword)));
        Assert.Equal(UserRole.Viewer, accounts.RoleOf(await accounts.SignInAsync("viewer", UserPassword)));
        Assert.Null(accounts.RoleOf(TestAdmin.User)); // a session of the old master ends
    }

    [Fact]
    public async Task ARestoreOfTheConfiguration_AddsTheUsersThatAreMissing_AndChangesNobody()
    {
        var (backup, _) = await BackupAsync(Passphrase);
        string data = Data("running");
        var accounts = TestAdmin.Accounts(AdminPassword, data);
        await accounts.EnsureFirstAdminAsync();
        using var users = Store(data);
        var restores = new RestoreJobService(_models, _keys, new FakeModelRuntime(), new FakeHuggingFaceDownloader(), new FakeCheckpointFolders(),
            new RestoreJobOptions { PollInterval = TimeSpan.FromMilliseconds(1) }, TimeProvider.System, NullLogger<RestoreJobService>.Instance, users: users);
        string own = users.Find("admin")!.Id;

        restores.Start(new RestoreRequest(backup, null, [], false, false, false) { Users = BackupService.DecryptSecrets(backup, Passphrase)!.Users });
        await restores.Completion.WaitAsync(TimeSpan.FromSeconds(20));

        Assert.Equal(RestoreJobState.Completed, restores.Current!.State);
        Assert.Equal(["admin", "operator", "viewer"], users.List().Select(u => u.Name).Order());
        Assert.Equal(own, users.Find("admin")!.Id); // the name is taken here, so the backup's Admin is left out
        Assert.Single(users.List(), u => u.First);
    }
}
