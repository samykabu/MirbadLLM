using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Recovery;
using MirbadLLM.UnitTests.Orchestration.Fakes;
using MirbadLLM.UnitTests.Router.Fakes;

#pragma warning disable CA1707 // underscore test names

namespace MirbadLLM.UnitTests.Orchestration;

/// <summary>Stable names as settings: the name rules, the file and its one store, the audited saves, the registry check, and backup and restore.</summary>
public sealed class StableNameSettingsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mirbadllm-stable-names-" + Guid.NewGuid().ToString("N"));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private string FilePath(string folder = "data") => Path.Combine(_root, folder, StableNameStore.FileName);

    private static ModelDefinition Model(string id, string? servedName = null) => new() { Id = id, ServedName = servedName ?? "qwen-" + id, ModelPath = id };

    private static readonly ModelDefinition[] Models = [Model("a"), Model("b")];

    private static StableName Home(params string[] models) => new() { Name = "home", Models = models };

    // ---- The rules ----

    [Fact]
    public void AValidName_IsAccepted()
    {
        Assert.Null(StableNameRules.Refusal(Home("a", "b"), [], Models));
        Assert.Null(StableNameRules.Refusal(new StableName { Name = "team/home_2.fast", Models = ["b"] }, [Home("a")], Models));
    }

    [Fact]
    public void AnEmptyList_IsRefused()
    {
        Assert.Equal("A stable name needs at least one model in its list.", StableNameRules.Refusal(Home(), [], Models));
    }

    [Theory]
    [InlineData("qwen-a")]
    [InlineData("QWEN-A")]
    public void AModelsServedName_IsRefused_WhateverItsCase(string name)
    {
        string? refusal = StableNameRules.Refusal(new StableName { Name = name, Models = ["b"] }, [], Models);

        Assert.Contains("is the served name of model 'a'", refusal, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("home-nothink")]
    [InlineData("qwen-a-NoThink")]
    public void ANoThinkName_IsRefused(string name)
    {
        string? refusal = StableNameRules.Refusal(new StableName { Name = name, Models = ["a"] }, [], Models);

        Assert.Contains("can't end in '-nothink'", refusal, StringComparison.Ordinal);
    }

    [Fact]
    public void ASecondStableNameWithTheSameName_IsRefused_WhateverItsCase()
    {
        Assert.Equal("There is already a stable name 'HOME'.", StableNameRules.Refusal(new StableName { Name = "HOME", Models = ["a"] }, [Home("b")], Models));
    }

    [Theory]
    [InlineData("")]
    [InlineData("two words")]
    [InlineData("-leading")]
    [InlineData("home:latest")]
    public void ANameOfTheWrongShape_IsRefused(string name)
    {
        Assert.StartsWith("A stable name is 1 to 100", StableNameRules.Refusal(new StableName { Name = name, Models = ["a"] }, [], Models), StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnknownModel_OrTheSameModelTwice_IsRefused()
    {
        Assert.Equal("There is no model with the id 'gone'.", StableNameRules.Refusal(Home("a", "gone"), [], Models));
        Assert.Equal("A model can be in the list only once.", StableNameRules.Refusal(Home("a", "b", "a"), [], Models));
    }

    // ---- The file and its store ----

    [Fact]
    public void TheStore_WritesOneFileInTheDataFolder_AndReadsItBack()
    {
        var store = new StableNameStore(FilePath());
        store.Write([Home("a", "b"), new StableName { Name = "spread", Models = ["b"], Mode = StableNameMode.Balance, Balancing = StableNameBalancing.RoundRobin, KeepConversation = false }]);

        using var file = JsonDocument.Parse(File.ReadAllText(FilePath()));
        var names = file.RootElement.GetProperty("names");
        Assert.Equal("home", names[0].GetProperty("name").GetString());
        Assert.Equal(["a", "b"], names[0].GetProperty("models").EnumerateArray().Select(m => m.GetString()));
        Assert.Equal("failover", names[0].GetProperty("mode").GetString());
        Assert.Equal("leastBusy", names[0].GetProperty("balancing").GetString());
        Assert.True(names[0].GetProperty("keepConversation").GetBoolean());
        Assert.Equal(("balance", "roundRobin"), (names[1].GetProperty("mode").GetString(), names[1].GetProperty("balancing").GetString()));

        var read = new StableNameStore(FilePath()).List();
        Assert.Equal(["home", "spread"], read.Select(n => n.Name));
        Assert.Equal((StableNameMode.Balance, StableNameBalancing.RoundRobin, false), (read[1].Mode, read[1].Balancing, read[1].KeepConversation));
    }

    [Fact]
    public void AFileWrittenByHand_NeedsOnlyTheNameAndTheList_AndAppliesToTheNextRead()
    {
        var store = new StableNameStore(FilePath());
        Assert.Empty(store.List());

        Directory.CreateDirectory(Path.GetDirectoryName(FilePath())!);
        File.WriteAllText(FilePath(), """{"names":[{"name":"home","models":["a"]}]}""");

        var home = Assert.Single(store.List());
        Assert.Equal((StableNameMode.Failover, StableNameBalancing.LeastBusy, true), (home.Mode, home.Balancing, home.KeepConversation));

        File.WriteAllText(FilePath(), """{"names":[{"name":"home","models":["b"]}]}""");
        File.SetLastWriteTimeUtc(FilePath(), DateTime.UtcNow.AddSeconds(5)); // a later edit, whatever the clock's resolution
        Assert.Equal(["b"], Assert.Single(store.List()).Models);
    }

    [Fact]
    public void ABrokenFile_KeepsTheNamesReadLast()
    {
        var store = new StableNameStore(FilePath());
        store.Write([Home("a")]);

        File.WriteAllText(FilePath(), "{ not json");
        File.SetLastWriteTimeUtc(FilePath(), DateTime.UtcNow.AddSeconds(5));

        Assert.Equal("home", Assert.Single(store.List()).Name);
    }

    [Fact]
    public void WithoutADataFolder_ThereAreNoNames_AndNothingCanBeSaved()
    {
        var store = new StableNameStore(null);

        Assert.False(store.CanPersist);
        Assert.Empty(store.List());
        Assert.Throws<InvalidOperationException>(() => store.Write([Home("a")]));
    }

    // ---- Saving and deleting, audited ----

    private (StableNameSettings Settings, StableNameStore Store, RecordingAuditLog Audit) Settings()
    {
        var store = new StableNameStore(FilePath());
        var registry = new FakeModelRegistry().Add(Models[0]).Add(Models[1]);
        var audit = new RecordingAuditLog();
        return (new StableNameSettings(store, registry, audit), store, audit);
    }

    [Fact]
    public async Task Save_WritesTheName_AndAuditsIt()
    {
        var (settings, store, audit) = Settings();
        using var owned = settings;

        await settings.SaveAsync(new StableName { Name = " home ", Models = ["a", "b"] }, mustBeNew: true, "admin:abc", Ct);

        Assert.Equal("home", Assert.Single(store.List()).Name);
        var line = Assert.Single(audit.Records);
        Assert.Equal(("admin:abc", AuditActions.StableNames, "home", AuditResults.Succeeded, "saved: failover over qwen-a, qwen-b"),
            (line.Actor, line.Action, line.Target, line.Result, line.Detail));
    }

    [Fact]
    public async Task Save_ReplacesTheNameCalledTheSame_UnlessItMustBeNew()
    {
        var (settings, store, _) = Settings();
        using var owned = settings;
        await settings.SaveAsync(Home("a"), mustBeNew: true, "admin:abc", Ct);

        await settings.SaveAsync(new StableName { Name = "HOME", Models = ["b"] }, mustBeNew: false, "admin:abc", Ct);
        var again = await Assert.ThrowsAsync<ArgumentException>(() => settings.SaveAsync(Home("a"), mustBeNew: true, "admin:abc", Ct));

        Assert.Equal(["b"], Assert.Single(store.List()).Models);
        Assert.Equal("There is already a stable name 'home'.", again.Message);
    }

    [Fact]
    public async Task ARefusedSave_ChangesNothing_AndIsAuditedAsRefused()
    {
        var (settings, store, audit) = Settings();
        using var owned = settings;

        var clash = await Assert.ThrowsAsync<ArgumentException>(() => settings.SaveAsync(new StableName { Name = "qwen-a", Models = ["b"] }, mustBeNew: true, "admin:abc", Ct));
        await Assert.ThrowsAsync<ArgumentException>(() => settings.SaveAsync(Home(), mustBeNew: true, "admin:abc", Ct));

        Assert.Contains("is the served name of model 'a'", clash.Message, StringComparison.Ordinal);
        Assert.Empty(store.List());
        Assert.False(File.Exists(FilePath()));
        Assert.All(audit.Records, r => Assert.Equal(AuditResults.Refused, r.Result));
        Assert.Equal(2, audit.Records.Count);
    }

    [Fact]
    public async Task Delete_RemovesTheName_AndAuditsIt()
    {
        var (settings, store, audit) = Settings();
        using var owned = settings;
        await settings.SaveAsync(Home("a"), mustBeNew: true, "admin:abc", Ct);

        Assert.True(await settings.DeleteAsync("Home", "admin:abc", Ct));
        Assert.False(await settings.DeleteAsync("home", "admin:abc", Ct));

        Assert.Empty(store.List());
        Assert.Equal(("home", "deleted"), (audit.Records[^1].Target, audit.Records[^1].Detail));
        Assert.Equal(2, audit.Records.Count);
    }

    // ---- The other half: a model may not take a stable name ----

    [Fact]
    public async Task TheRegistry_RefusesAModelWhoseServedNameIsAStableName()
    {
        string data = Path.Combine(_root, "registry");
        var store = new StableNameStore(Path.Combine(data, StableNameStore.FileName));
        using var registry = new JsonModelRegistry(
            Options.Create(new MirbadLLMOptions { DataPath = data }), Options.Create(new RegistryMigrationOptions()),
            [new StableNameClashValidator(store)], Options.Create(new ModelRegistryOptions { SeedPolicy = ModelSeedPolicy.None }));
        await registry.UpsertAsync(Model("a"), Ct);
        store.Write([Home("a")]);

        var added = await Assert.ThrowsAsync<ArgumentException>(() => registry.UpsertAsync(Model("b", servedName: "Home"), Ct));
        var renamed = await Assert.ThrowsAsync<ArgumentException>(() => registry.UpsertAsync(Model("a", servedName: "home"), Ct));
        await registry.UpsertAsync(Model("a") with { MemoryBudgetGiB = 12 }, Ct); // any other save of a model goes through
        await registry.UpsertAsync(Model("b"), Ct);

        Assert.Contains("is the stable name 'home'", added.Message, StringComparison.Ordinal);
        Assert.Contains("is the stable name 'home'", renamed.Message, StringComparison.Ordinal);
        Assert.Equal(["qwen-a", "qwen-b"], (await registry.ListAsync(Ct)).Select(m => m.ServedName).Order());
    }

    // ---- Backup and restore ----

    [Fact]
    public async Task ABackup_CarriesTheStableNames_AndAnOlderFileHasNone()
    {
        var store = new StableNameStore(FilePath());
        store.Write([Home("a", "b")]);
        var service = new BackupService(new FakeModelRegistry().Add(Models[0]).Add(Models[1]), new FakeApiKeyStore(),
            Options.Create(new BackupOptions { HostName = "dgx" }), TimeProvider.System, stableNames: store);

        var parsed = BackupService.Parse(BackupService.Serialize(await service.CreateAsync(null, Ct)));

        var home = Assert.Single(parsed.StableNames!);
        Assert.Equal(("home", StableNameMode.Failover), (home.Name, home.Mode));
        Assert.Equal(["a", "b"], home.Models);
        Assert.Null(BackupService.Parse("""{"schemaVersion":2,"models":[],"nodes":[]}"""u8.ToArray()).StableNames);
    }

    [Fact]
    public async Task AConfigurationImport_RestoresTheStableNames_AndSkipsOneWhoseModelIsNotHere()
    {
        var (settings, store, audit) = Settings();
        using var owned = settings;
        store.Write([new StableName { Name = "local", Models = ["b"] }, Home("b")]);
        var folders = new MirbadLLM.UnitTests.Recovery.FakeCheckpointFolders();
        var job = new RestoreJobService(new FakeModelRegistry(), new FakeApiKeyStore(), new MirbadLLM.UnitTests.Router.Fakes.FakeModelRuntime(), new MirbadLLM.UnitTests.Recovery.SequencedDownloader(folders), folders,
            new RestoreJobOptions(), TimeProvider.System, NullLogger<RestoreJobService>.Instance, stableNames: settings);
        var backup = new BackupDocument
        {
            Models = [],
            StableNames = [Home("a", "b"), new StableName { Name = "lost", Models = ["not-here"] }],
        };

        job.Start(new RestoreRequest(backup, null, [], false, false, false));
        await job.Completion.WaitAsync(TimeSpan.FromSeconds(30), Ct);

        Assert.Equal(["local", "home"], store.List().Select(n => n.Name)); // the name only this master has is kept
        Assert.Equal(["a", "b"], store.List()[1].Models); // the backup's list replaced the local one
        Assert.Contains("Stable names restored: 1.", job.Current!.Notes);
        Assert.Contains("Stable name 'lost' was not restored: There is no model with the id 'not-here'.", job.Current.Notes);
        Assert.Contains(audit.Records, r => r is { Actor: AuditActors.SystemRestore, Target: "home", Result: AuditResults.Succeeded });
    }

    private sealed class RecordingAuditLog : IAuditLog
    {
        public List<AuditRecord> Records { get; } = [];

        public Task WriteAsync(AuditRecord record, CancellationToken ct = default)
        {
            Records.Add(record);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<AuditRecord>> ReadAsync(AuditQuery query, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<AuditRecord>>(Records);
    }
}
