using System.Globalization;
using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;

namespace MirbadLLM.Orchestration.Multinode;

/// <summary>Managed single-pack Basalt settings and server arguments.</summary>
public static class BasaltArgs
{
    public static string? Problem(ModelDefinition model)
    {
        if (model.Basalt is not { } settings)
        {
            return "Basalt needs its pack filename and delivery settings.";
        }
        if (!LlamaCppArgsBuilder.IsRelativePath(model.ModelPath) ||
            !LlamaCppArgsBuilder.IsRelativePath(settings.ModelFile) ||
            settings.ModelFile.Contains('/') || settings.ModelFile.Contains('\\') ||
            !settings.ModelFile.EndsWith(".basalt", StringComparison.OrdinalIgnoreCase))
        {
            return "Basalt needs a .basalt filename in a folder under the models root.";
        }
        if (model.ServedName.StartsWith('-') || model.ServedName.Contains('{'))
        {
            return "Choose a Basalt served name that does not start with a dash or contain an opening brace.";
        }
        if (model.MaxModelLen <= 0 || model.MaxNumSeqs is < 1 or > 64)
        {
            return "Basalt needs a positive context length and 1 to 64 request slots.";
        }
        if ((settings.Delivery == LaunchDelivery.Container) != (model.Container is not null) ||
            settings.Delivery == LaunchDelivery.Container && settings.ExecutableVersion is not null)
        {
            return "Basalt container delivery needs an image. A native executable version belongs to process delivery.";
        }
        if (model.Container?.ExtraArgs.Count > 0 || model.ExtraArgs.Count > 0 || model.Speculative is not null)
        {
            return "Use the managed Basalt settings. Extra arguments and external drafter settings are unavailable.";
        }
        if (string.IsNullOrEmpty(model.KvCacheDtype) || !model.KvCacheDtype.All(c => char.IsAsciiLetterOrDigit(c) || c == '_'))
        {
            return "Basalt KV cache type must be auto or a format name supported by the pack.";
        }
        if (settings.ShortRead is < 0 or > BasaltSettings.MaxShortRead)
        {
            return $"Basalt short read must be 0 to {BasaltSettings.MaxShortRead} tokens.";
        }
        if (settings.Vision is not null && !BasaltSettings.VisionModes.Contains(settings.Vision))
        {
            return "Basalt image input must be dynamic or cpu. Leave it unset for no image input.";
        }

        // shortcut: one GPU per model until per-GPU Basalt placement and admission are supported.
        if (model.Placement?.GpuUuids?.Count > 1 || model.Placement?.GpuIndices?.Count > 1)
        {
            return "Choose one GPU for this Basalt model.";
        }
        return null;
    }

    internal static ModelDefinition Parse(LaunchConfig launch, ModelDefinition model)
    {
        string? Value(string option)
        {
            for (int i = 0; i + 1 < launch.Argv.Count; i++)
            {
                if (launch.Argv[i] == option) return launch.Argv[i + 1];
            }
            return null;
        }

        string? path = Value("--model")?.Replace('\\', '/');
        string prefix = launch.Kind == LaunchDelivery.Container ? LogicalVolumes.ModelsTarget : LogicalVolumes.ModelsToken;
        if (path?.StartsWith(prefix + "/", StringComparison.Ordinal) == true)
        {
            path = path[(prefix.Length + 1)..];
        }
        int split = path?.LastIndexOf('/') ?? -1;
        return model with
        {
            Runtime = RuntimeKind.Basalt,
            ServedName = Value("--alias") ?? model.ServedName,
            ModelPath = split > 0 ? path![..split] : model.ModelPath,
            Basalt = new BasaltSettings
            {
                ModelFile = path is null ? model.Basalt?.ModelFile ?? "" : path[(split + 1)..],
                Delivery = launch.Kind,
                ExecutableVersion = launch.Kind == LaunchDelivery.Process ? launch.ExecutableVersion : null,
                ShortRead = int.TryParse(Value("--short-read"), NumberStyles.None, CultureInfo.InvariantCulture, out int shortRead) ? shortRead : null,
                Vision = Value("--vision"),
            },
            Container = launch.Kind == LaunchDelivery.Container
                ? (model.Container ?? new ContainerRuntimeSettings { Image = "" }) with { Image = launch.Image ?? "", ImageDigest = launch.ImageDigest }
                : null,
            MaxModelLen = int.TryParse(Value("--max-context"), out int context) ? context : model.MaxModelLen,
            MaxNumSeqs = int.TryParse(Value("--max-running"), out int slots) ? slots : model.MaxNumSeqs,
            KvCacheDtype = Value("--kv") ?? "auto",
        };
    }

    internal static IReadOnlyList<string> Build(ModelDefinition model, string port)
    {
        var settings = model.Basalt!;
        bool container = settings.Delivery == LaunchDelivery.Container;
        string root = container ? LogicalVolumes.ModelsTarget : LogicalVolumes.ModelsToken;
        return ["serve", "--model", $"{root}/{model.ModelPath}/{settings.ModelFile}", "--alias", model.ServedName,
            "--host", container ? "0.0.0.0" : LlamaCppFlags.LoopbackHost, "--port", port,
            "--max-context", model.MaxModelLen.ToString(CultureInfo.InvariantCulture),
            "--max-running", model.MaxNumSeqs.ToString(CultureInfo.InvariantCulture), "--gpu", "0",
            .. model.KvCacheDtype == "auto" ? Array.Empty<string>() : new[] { "--kv", model.KvCacheDtype },
            .. settings.ShortRead is { } shortRead ? new[] { "--short-read", shortRead.ToString(CultureInfo.InvariantCulture) } : Array.Empty<string>(),
            .. settings.Vision is { } vision ? new[] { "--vision", vision } : Array.Empty<string>(),
            .. container ? new[] { "--allowed-host", "ss-" + model.Id } : Array.Empty<string>()];
    }
}
