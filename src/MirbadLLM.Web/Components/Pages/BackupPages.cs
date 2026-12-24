using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Recovery;

namespace MirbadLLM.Web.Components.Pages;

/// <summary>
/// What Backups (<c>/backup</c>) and Restore (<c>/restore</c>) share: the name of the controller's node, the documentation
/// they link, and the Backups address that opens the destination form filled from a backup file.
/// </summary>
public static class BackupPages
{
    /// <summary>The product's documentation site (Help › Docs and website opens the same address).</summary>
    public const string DocsSite = "https://mirbadllm.vektragrid.com/docs/";

    /// <summary>The documents a Setup item or a reason points at, by the repository file the site is built from.</summary>
    public const string BackupDoc = "backup-and-restore.md";

    public const string ConfigurationDoc = "configuration.md";

    public const string SetupDoc = "setup.md";

    public const string HostServicesDoc = "host-services.md";

    /// <summary>
    /// The link of a documentation page. shortcut: the site's page addresses were not checked from here, so every link opens
    /// the docs home (with search) and the link text names the page; change this one line when the page addresses are known.
    /// </summary>
    public static string DocsLink(string page) => DocsSite;

    /// <summary>The node MirbadLLM (the controller) runs on: its display name when the registry has one, else its id.</summary>
    public static async Task<string> HostNodeAsync(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);
        string id = services.GetService<IOptions<RegistryMigrationOptions>>()?.Value.EffectiveBootstrapNodeId
            ?? RegistryMigrationOptions.DefaultBootstrapNodeId;
        if (services.GetService<INodeRegistry>() is { } nodes)
        {
            try
            {
                if (await nodes.GetAsync(id) is { DisplayName: { Length: > 0 } name })
                {
                    return name;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // The id still names the node.
            }
        }

        return id;
    }

    /// <summary>
    /// Backups with its destination form filled from a backup file's share (Restore's "Use these settings in Backups"). Only
    /// the settings a backup file records in the clear travel in the address; never a password.
    /// </summary>
    public static string DestinationPrefill(BackupDestinationInfo info)
    {
        ArgumentNullException.ThrowIfNull(info);
        var pairs = new List<string> { $"dest={(info.Type == "nfs" ? "nfs" : "smb")}", $"server={Uri.EscapeDataString(info.Server)}", $"share={Uri.EscapeDataString(info.Share)}" };
        Add("sub", info.Subfolder);
        Add("user", info.Username);
        Add("domain", info.Domain);
        Add("version", info.Version);
        return "backup?" + string.Join("&", pairs) + "#dest";

        void Add(string key, string? value)
        {
            if (!string.IsNullOrEmpty(value))
            {
                pairs.Add($"{key}={Uri.EscapeDataString(value)}");
            }
        }
    }

    /// <summary>A backup file's size: "2.4 KiB" under a mebibyte (a backup of a few models is that small), else as everywhere ("2.4 MiB").</summary>
    public static string FileSize(long bytes) =>
        bytes < 1_048_576 ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{bytes / 1024.0:0.0} KiB") : UiFormat.Bytes(bytes);
}
