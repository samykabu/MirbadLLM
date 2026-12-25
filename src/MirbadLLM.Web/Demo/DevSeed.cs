using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Recovery;

namespace MirbadLLM.Web.Demo;

/// <summary>
/// Settings of the demo image's seed (section <see cref="SectionName"/>), for the demo states that need what only a page's
/// button does: users, saved tokens, a backup run and a restore. Each acts once, when the master starts. Only deploy/demo/demo.sh
/// sets it (the demo start): the master registers the seed only then, in the Development environment, and refuses to
/// start when it is set in any other environment, like <c>MirbadLLM:DevJoinTokens</c>.
/// <code>
/// "MirbadLLM": { "DevSeed": { "Tokens": { "huggingface": "demo-…" }, "BackUp": true, "Restore": "mirbadllm-backup-demo-20261221-030000.json" } }
/// </code>
/// </summary>
public sealed class DevSeedOptions
{
    /// <summary>Configuration section.</summary>
    public const string SectionName = "MirbadLLM:DevSeed";

    /// <summary>
    /// The password of three users to add on a master without users, one per role: "admin", "operator" and "viewer". With it,
    /// mail is written to the log instead of sent (<see cref="LogMailSender"/>). A demo password only: it is public.
    /// </summary>
    public string? UserPassword { get; set; }

    /// <summary>Saved tokens to add, name to value, unless a token of that name is saved already. Fake values only.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "CA2227:Collection properties should be read only", Justification = "Bound from configuration.")]
    public Dictionary<string, string>? Tokens { get; set; }

    /// <summary>Run one backup into the backup directory, as Back up now does (its result is the Backups page's Last run).</summary>
    public bool BackUp { get; set; }

    /// <summary>
    /// A backup file in the backup directory to restore, as the Restore page does with every model ticked, each kept on the
    /// node of the same id here (the operator's target) and nothing else (no keys, Services, history or node settings).
    /// </summary>
    public string? Restore { get; set; }

    /// <summary>A saved token the restore picks, by name, as the Restore page does (Tokens then lists the running restore).</summary>
    public string? RestoreToken { get; set; }
}

/// <summary>Registration, guard and the restore request of the development seed.</summary>
public static class DevSeed
{
    /// <summary>
    /// The demo start: adds <see cref="DevSeedService"/> only when the seed is configured, which only the demo's script does,
    /// in the Development environment. Configured in any other environment, it throws, so the master does not start; not
    /// configured, nothing is added and the master's start path has no seed.
    /// </summary>
    public static IServiceCollection AddMirbadLLMDevSeed(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        var section = configuration.GetSection(DevSeedOptions.SectionName);
        var options = section.Get<DevSeedOptions>() ?? new DevSeedOptions();
        Validate(options, environment);
        if (!IsEnabled(options))
        {
            return services;
        }

        services.AddOptions<DevSeedOptions>().Bind(section);
        services.AddHostedService<DevSeedService>();
        if (!string.IsNullOrEmpty(options.UserPassword))
        {
            services.AddSingleton<IMailSender, LogMailSender>();
        }

        return services;
    }

    /// <summary>True when any part of the seed is configured.</summary>
    public static bool IsEnabled(DevSeedOptions options) =>
        options is not null && (!string.IsNullOrEmpty(options.UserPassword) || options.Tokens is { Count: > 0 } || options.BackUp || !string.IsNullOrWhiteSpace(options.Restore));

    /// <summary>Throws <see cref="InvalidOperationException"/> when the configured seed must not run.</summary>
    public static void Validate(DevSeedOptions options, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(environment);
        if (!IsEnabled(options))
        {
            return;
        }

        if (!environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                $"{DevSeedOptions.SectionName} adds users, saves tokens, backs up and restores without an operator; it is a development-only setting " +
                $"and the environment is '{environment.EnvironmentName}'. Remove it.");
        }

        if (!string.IsNullOrWhiteSpace(options.Restore) && !BackupDirectory.IsBackupFileName(options.Restore))
        {
            throw new InvalidOperationException($"{DevSeedOptions.SectionName}:Restore: '{options.Restore}' is not a backup file name.");
        }

        if (options.UserPassword is { Length: > 0 and < UserAccounts.MinPassword })
        {
            throw new InvalidOperationException($"{DevSeedOptions.SectionName}:UserPassword needs {UserAccounts.MinPassword} characters.");
        }

        if (options.Tokens?.FirstOrDefault(t => string.IsNullOrWhiteSpace(t.Key) || string.IsNullOrWhiteSpace(t.Value)) is { Key: { } name })
        {
            throw new InvalidOperationException($"{DevSeedOptions.SectionName}:Tokens: '{name}' needs a name and a value.");
        }
    }

    /// <summary>
    /// The restore of every model of <paramref name="backup"/>: a model placed on a node registered here (<paramref name="nodeIds"/>)
    /// goes to that node with its GPUs, as an operator's target; any other model is left to the product's rule (unplaced
    /// without a uid match). Existing models are kept; keys, Services, history, node settings and the destination are not touched.
    /// </summary>
    public static RestoreRequest RestoreRequest(BackupDocument backup, IReadOnlyCollection<string> nodeIds)
    {
        ArgumentNullException.ThrowIfNull(backup);
        ArgumentNullException.ThrowIfNull(nodeIds);
        return new RestoreRequest(
            backup,
            Secrets: null,
            ModelIds: [.. backup.Models.Select(m => m.Id)],
            ReplaceExisting: false,
            ImportApiKeys: false,
            ImportHostServices: false,
            Targets: [.. backup.Models
                .Where(m => m.Placement is { } p && nodeIds.Contains(p.NodeId))
                .Select(m => new RestoreTarget(m.Id, m.Placement!.NodeId, m.Placement.GpuUuids))],
            ApplyNodeSettings: false,
            ImportHistory: false);
    }
}

/// <summary>
/// The demo image's seed (<see cref="DevSeedOptions"/>): before the master answers, adds the users; then saves the configured tokens, runs one backup, then, once
/// the restore's target nodes are connected, starts the configured restore. Registered only by the demo start
/// (<see cref="DevSeed.AddMirbadLLMDevSeed"/>), and checks the environment again when it starts. Never logs a token value.
/// </summary>
public sealed partial class DevSeedService(
    IServiceProvider services,
    IOptions<DevSeedOptions> settings,
    IHostEnvironment environment,
    TimeProvider time,
    ILogger<DevSeedService> logger) : BackgroundService
{
    /// <summary>How long the restore waits for its target nodes to connect before it starts anyway.</summary>
    public static readonly TimeSpan NodeWait = TimeSpan.FromMinutes(3);

    private readonly DevSeedOptions _options = settings.Value;

    /// <summary>Refuses to start (and so stops the master) when the seed is configured where it must not run.</summary>
    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!DevSeed.IsEnabled(_options))
        {
            return;
        }

        DevSeed.Validate(_options, environment);
        if (!string.IsNullOrEmpty(_options.UserPassword) && services.GetService<JsonUserStore>() is { IsEmpty: true } users)
        {
            await users.ChangeAsync(
                list =>
                {
                    list.AddRange(Enum.GetValues<UserRole>().Select(role =>
                    {
                        string name = role.ToString().ToLowerInvariant();
                        return new ConsoleUser
                        {
                            Id = name,
                            Name = name,
                            Email = name + "@demo.invalid",
                            Role = role,
                            PasswordHash = UserAccounts.Hash(_options.UserPassword),
                            Stamp = Guid.NewGuid().ToString("N"),
                            CreatedAt = time.GetUtcNow(),
                        };
                    }));
                    return true;
                },
                cancellationToken).ConfigureAwait(false);
        }

        await base.StartAsync(cancellationToken).ConfigureAwait(false);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_options.Tokens is { Count: > 0 } wanted && services.GetService<ITokenStore>() is { } tokens)
        {
            var saved = await tokens.ListAsync(stoppingToken).ConfigureAwait(false);
            foreach (var (name, value) in wanted.Where(t => !saved.Any(s => string.Equals(s.Name, t.Key, StringComparison.OrdinalIgnoreCase))))
            {
                await tokens.AddAsync(name, value, stoppingToken).ConfigureAwait(false);
                LogTokenSaved(logger, name);
            }
        }

        if (_options.BackUp && services.GetService<BackupScheduler>() is { } scheduler)
        {
            var run = await scheduler.RunNowAsync(stoppingToken).ConfigureAwait(false);
            LogBackedUp(logger, run.Succeeded);
        }

        if (!string.IsNullOrWhiteSpace(_options.Restore) && services.GetService<RestoreJobService>() is { } restores)
        {
            await RestoreAsync(restores, _options.Restore, stoppingToken).ConfigureAwait(false);
        }
    }

    private async Task RestoreAsync(RestoreJobService restores, string name, CancellationToken ct)
    {
        if (services.GetService<BackupDirectory>() is not { } directory || directory.Resolve(name) is null)
        {
            LogRestoreFileMissing(logger, name);
            return;
        }

        // The Restore page's reader: no link, at most BackupService.MaxFileBytes.
        var backup = BackupService.Parse(await directory.ReadAsync(name, ct).ConfigureAwait(false));
        IReadOnlyList<string> nodeIds = services.GetService<INodeRegistry>() is { } registry
            ? [.. (await registry.ListAsync(ct).ConfigureAwait(false)).Where(n => n.Approved && !n.Revoked).Select(n => n.Id)]
            : [];
        var request = DevSeed.RestoreRequest(backup, nodeIds);
        if (services.GetService<ITokenStore>() is { } tokens &&
            (await tokens.ListAsync(ct).ConfigureAwait(false)).FirstOrDefault(t => t.Name == _options.RestoreToken) is { } picked)
        {
            request = request with { HuggingFaceToken = await tokens.GetValueAsync(picked.Id, ct).ConfigureAwait(false), HuggingFaceTokenName = picked.Name };
        }

        // A download or start on a node the master has not reached yet would fail: wait until each target node is connected.
        var cache = services.GetService<INodeStatusCache>();
        var deadline = time.GetUtcNow() + NodeWait;
        while (cache is not null && time.GetUtcNow() < deadline &&
            request.Targets!.Any(t => cache.GetNode(t.TargetNodeId!)?.State is not (NodeState.Online or NodeState.Degraded)))
        {
            await Task.Delay(TimeSpan.FromSeconds(1), time, ct).ConfigureAwait(false);
        }

        var started = restores.Start(request);
        LogRestoreStarted(logger, name, started.Id, request.ModelIds.Count);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Development seed: saved the token '{Name}'.")]
    private static partial void LogTokenSaved(ILogger logger, string name);

    [LoggerMessage(Level = LogLevel.Information, Message = "Development seed: ran a backup (succeeded: {Succeeded}).")]
    private static partial void LogBackedUp(ILogger logger, bool succeeded);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Development seed: the backup file '{Name}' is not in the backup directory; nothing restored.")]
    private static partial void LogRestoreFileMissing(ILogger logger, string name);

    [LoggerMessage(Level = LogLevel.Information, Message = "Development seed: restoring '{Name}' (job {JobId}, {Models} model(s)).")]
    private static partial void LogRestoreStarted(ILogger logger, string name, string jobId, int models);
}

/// <summary>The demo's mail: written to the log, link included, and sent to nobody. Added only with the demo's users.</summary>
public sealed partial class LogMailSender(ILogger<LogMailSender> logger) : IMailSender
{
    public Task SendAsync(string address, string subject, string text, CancellationToken ct = default)
    {
        LogMail(logger, address, subject, text);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo mail to {Address}: {Subject}\n{Text}")]
    private static partial void LogMail(ILogger logger, string address, string subject, string text);
}
