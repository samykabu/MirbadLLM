using System.Diagnostics;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Recovery;
using MirbadLLM.Web;
using MirbadLLM.Web.Demo;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The seed of the demo image (<c>MirbadLLM:DevSeed</c>, set only by deploy/demo/demo.sh): saved tokens, a backup run and
/// a restore at the master's start. Added to the master only when configured in Development, refused (the master does not
/// start) when configured anywhere else, and its restore keeps every model on the node of the same id and touches nothing else.
/// </summary>
public sealed class DevSeedTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("mirbad-devseed-").FullName;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void InertUnlessConfigured_AndRefusedOutsideDevelopment()
    {
        Assert.False(DevSeed.IsEnabled(new DevSeedOptions()));
        DevSeed.Validate(new DevSeedOptions(), new Environment("Production"));

        foreach (var options in new[]
        {
            new DevSeedOptions { BackUp = true },
            new DevSeedOptions { UserPassword = "demo-password" },
            new DevSeedOptions { Restore = "mirbadllm-backup-demo-20261221-030000.json" },
            new DevSeedOptions { Tokens = new() { ["huggingface"] = "demo-not-a-secret" } },
        })
        {
            Assert.True(DevSeed.IsEnabled(options));
            DevSeed.Validate(options, new Environment("Development"));
            var refused = Assert.Throws<InvalidOperationException>(() => DevSeed.Validate(options, new Environment("Production")));
            Assert.Contains("development-only", refused.Message, StringComparison.Ordinal);
        }

        Assert.Throws<InvalidOperationException>(() => DevSeed.Validate(new DevSeedOptions { Restore = "../etc/passwd" }, new Environment("Development")));
        Assert.Throws<InvalidOperationException>(() => DevSeed.Validate(new DevSeedOptions { Tokens = new() { ["empty"] = " " } }, new Environment("Development")));
    }

    [Fact]
    public void TheDemoStart_AddsTheSeedOnlyWhenConfiguredInDevelopment_AndRefusesItAnywhereElse()
    {
        static IServiceCollection Add(string environment, params string[] settings) => new ServiceCollection().AddMirbadLLMDevSeed(
            new ConfigurationBuilder().AddInMemoryCollection(settings.Select(s => KeyValuePair.Create(s.Split('=')[0], (string?)s.Split('=')[1]))).Build(),
            new Environment(environment));
        static bool HasSeed(IServiceCollection services) => services.Any(d => d.ImplementationType == typeof(DevSeedService));

        // The master's normal start, in production or in plain Development: no seed at all.
        Assert.False(HasSeed(Add("Production")));
        Assert.False(HasSeed(Add("Development")));
        Assert.False(HasSeed(Add("Development", "MirbadLLM:DevSeed:BackUp=false")));

        // The demo start: demo.sh sets it, in Development.
        Assert.True(HasSeed(Add("Development", "MirbadLLM:DevSeed:BackUp=true")));
        Assert.True(HasSeed(Add("Development", "MirbadLLM:DevSeed:Tokens:huggingface=demo-not-a-secret")));

        // Anywhere else it is refused before the master is built.
        foreach (string environment in new[] { "Production", "Staging" })
        {
            var refused = Assert.Throws<InvalidOperationException>(() => Add(environment, "MirbadLLM:DevSeed:Restore=mirbadllm-backup-demo-20261221-030000.json"));
            Assert.Contains("development-only", refused.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task TheUsers_AreOnePerRole_SignIn_AndAreNeverAddedToAMasterThatHasUsers()
    {
        var options = Options.Create(new MirbadLLMOptions { DataPath = _dir });
        using var users = new JsonUserStore(options, NullLogger<JsonUserStore>.Instance);
        await using var services = new ServiceCollection().AddSingleton(users).BuildServiceProvider();
        async Task SeedAsync(string password)
        {
            using var seed = new DevSeedService(services, Options.Create(new DevSeedOptions { UserPassword = password }), new Environment("Development"),
                TimeProvider.System, NullLogger<DevSeedService>.Instance);
            await seed.StartAsync(Ct);
            await seed.StopAsync(Ct);
        }

        await SeedAsync("demo-password");
        await SeedAsync("another-password");

        var accounts = TestAdmin.Accounts(adminPassword: null, _dir);
        foreach (var role in Enum.GetValues<UserRole>())
        {
            Assert.Equal(role, accounts.RoleOf(await accounts.SignInAsync(TestAdmin.Id(role), "demo-password", Ct)));
            Assert.Null(await accounts.SignInAsync(TestAdmin.Id(role), "another-password", Ct));
        }

        Assert.Equal(3, users.List().Count);
    }

    [Fact]
    public void TheDemosMail_IsLogged_AndOnlyWithTheDemosUsers()
    {
        static Type? Sender(params string[] settings)
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings.Select(s => KeyValuePair.Create(s.Split('=')[0], (string?)s.Split('=')[1]))).Build();
            var services = new ServiceCollection().AddMirbadLLMDevSeed(configuration, new Environment("Development"));
            services.AddConsoleUsers(configuration);
            return Assert.Single(services, d => d.ServiceType == typeof(IMailSender)).ImplementationType;
        }

        Assert.Equal(typeof(LogMailSender), Sender("MirbadLLM:DevSeed:UserPassword=demo-password"));
        Assert.Equal(typeof(SmtpMailSender), Sender("MirbadLLM:DevSeed:BackUp=true"));
        Assert.Equal(typeof(SmtpMailSender), Sender());
    }

    [Fact]
    public async Task TheMaster_DoesNotStart_WhenTheSeedIsSetInProduction()
    {
        // The real master process, configured the way a deployment is (its environment): a test host's settings reach
        // Program.cs only once the host is built, after the seed's check.
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = _dir };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "MirbadLLM.Web.dll"));
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";
        start.Environment["ASPNETCORE_URLS"] = "http://127.0.0.1:0";
        start.Environment["MirbadLLM__DataPath"] = _dir;
        start.Environment["MirbadLLM__DevSeed__Tokens__huggingface"] = "demo-hf-not-a-secret";
        using var master = Process.Start(start)!;
        var output = master.StandardOutput.ReadToEndAsync(Ct);
        var errors = master.StandardError.ReadToEndAsync(Ct);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(90));
        try
        {
            await master.WaitForExitAsync(timeout.Token);
        }
        finally
        {
            if (!master.HasExited)
            {
                master.Kill(entireProcessTree: true);
            }
        }

        string printed = await output + await errors;
        Assert.NotEqual(0, master.ExitCode);
        Assert.Contains("MirbadLLM:DevSeed adds users, saves tokens, backs up and restores without an operator; it is a development-only setting", printed, StringComparison.Ordinal);
        Assert.DoesNotContain("not-a-secret", printed, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(_dir, "tokens.json")));
    }

    [Fact]
    public void TheRestore_TicksEveryModel_KeepsEachOnTheNodeOfTheSameId_AndTouchesNothingElse()
    {
        var backup = new BackupDocument
        {
            SchemaVersion = BackupDocument.MultiNodeSchemaVersion,
            HostName = "demo",
            Models =
            [
                Model("fake-a", new ModelPlacement("demo-pc", ["GPU-0"])),
                Model("fake-b", new ModelPlacement("demo-dgx")),
                Model("fake-c", new ModelPlacement("old-pc")),
                Model("fake-d", null),
            ],
        };

        var request = DevSeed.RestoreRequest(backup, ["demo-pc", "demo-dgx"]);

        Assert.Equal(["fake-a", "fake-b", "fake-c", "fake-d"], request.ModelIds);
        Assert.Equal(
            [("fake-a", "demo-pc", "GPU-0"), ("fake-b", "demo-dgx", (string?)null)],
            request.Targets!.Select(t => (t.ModelId, t.TargetNodeId, t.GpuUuids?.Single())));
        Assert.False(request.ReplaceExisting);
        Assert.False(request.ImportApiKeys || request.ImportHostServices || request.ImportHistory || request.ApplyNodeSettings);
        Assert.Null(request.Secrets);
        Assert.Null(request.ApplyDestination);
        Assert.Null(request.HuggingFaceToken);
    }

    [Fact]
    public async Task TokensAreSavedOnce_AndNoneIsReplaced()
    {
        using var tokens = new JsonTokenStore(Options.Create(new MirbadLLMOptions { DataPath = _dir }), new EphemeralDataProtectionProvider(), TimeProvider.System);
        await tokens.AddAsync("ngc", "kept-value", Ct);
        var services = new ServiceCollection().AddSingleton<ITokenStore>(tokens).BuildServiceProvider();
        var options = new DevSeedOptions { Tokens = new() { ["huggingface"] = "demo-hf-not-a-secret", ["NGC"] = "other-value" } };

        for (int start = 0; start < 2; start++)
        {
            using var seed = new DevSeedService(services, Options.Create(options), new Environment("Development"), TimeProvider.System, NullLogger<DevSeedService>.Instance);
            await seed.StartAsync(Ct);
            await seed.ExecuteTask!;
        }

        var saved = await tokens.ListAsync(Ct);
        Assert.Equal(["huggingface", "ngc"], saved.Select(t => t.Name));
        Assert.Equal("demo-hf-not-a-secret", await tokens.GetValueAsync(saved[0].Id, Ct));
        Assert.Equal("kept-value", await tokens.GetValueAsync(saved[1].Id, Ct));
    }

    [Fact]
    public async Task OutsideDevelopment_TheMasterDoesNotStart()
    {
        using var seed = new DevSeedService(new ServiceCollection().BuildServiceProvider(), Options.Create(new DevSeedOptions { BackUp = true }),
            new Environment("Production"), TimeProvider.System, NullLogger<DevSeedService>.Instance);
        await Assert.ThrowsAsync<InvalidOperationException>(() => seed.StartAsync(Ct));
    }

    private static ModelDefinition Model(string id, ModelPlacement? placement) => new()
    {
        Id = id, ServedName = id, ModelPath = "fake-model", MemoryBudgetGiB = 4, Placement = placement,
    };

    private sealed class Environment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;

        public string ApplicationName { get; set; } = "test";

        public string ContentRootPath { get; set; } = "";

        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
