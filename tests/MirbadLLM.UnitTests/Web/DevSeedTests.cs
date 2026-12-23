using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Recovery;
using MirbadLLM.Web;

namespace MirbadLLM.UnitTests.Web;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The development seed (<c>MirbadLLM:DevSeed</c>) of the demo image: saved tokens, a backup run and a restore at the
/// master's start. Inert unless configured, refused outside Development, and its restore keeps every model on the node of
/// the same id and touches nothing else.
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
