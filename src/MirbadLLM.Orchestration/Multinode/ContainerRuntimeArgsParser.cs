using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;

namespace MirbadLLM.Orchestration.Multinode;

/// <summary>
/// Reads shared container runtime settings from a recorded launch for the Apply dialog.
/// </summary>
public static class ContainerRuntimeArgsParser
{
    /// <summary>Reads <paramref name="launch"/> onto <paramref name="template"/>, the saved definition.</summary>
    public static ModelDefinition Parse(LaunchConfig launch, ModelDefinition template)
    {
        ArgumentNullException.ThrowIfNull(launch);
        ArgumentNullException.ThrowIfNull(template);
        var launched = template with
        {
            Runtime = launch.Runtime,
            // Keeps the saved variables and login: a launch doesn't report secrets, and they show through the fingerprint.
            Container = (template.Container ?? new ContainerRuntimeSettings { Image = "" }) with
            {
                Image = launch.Image ?? "",
                ImageDigest = launch.ImageDigest,
                // NIM's Cmd can be the image's own command, which the spec never set, so it can't show what was asked for.
                ExtraArgs = template.Container?.ExtraArgs ?? [],
            },
        };
        if (launch.Runtime == RuntimeKind.Nim && launch.Env.TryGetValue(LaunchSpecBuilder.NimServedNameVariable, out string? served) && served is { Length: > 0 })
        {
            launched = launched with { ServedName = served };
        }

        return launch.Runtime switch
        {
            RuntimeKind.Sglang => ParseSglang(launch.Argv, launched),
            RuntimeKind.TensorFold => ParseTensorFold(launch.Argv, launched),
            _ => launched,
        };
    }

    private static ModelDefinition ParseTensorFold(IReadOnlyList<string> argv, ModelDefinition model)
    {
        int serve = argv.Count > 0 && argv[0] is TensorFoldArgs.Binary or TensorFoldArgs.NemoChonkBinary ? 1 : 0;
        if (argv.Count < serve + 2 || argv[serve] != "serve")
        {
            return model;
        }

        var extra = new List<string>();
        for (int i = serve + 2; i < argv.Count; i++)
        {
            if (argv[i] == "--no-drafts")
            {
                continue;
            }

            if (TensorFoldArgs.OwnedFlags.Contains(argv[i], StringComparer.Ordinal))
            {
                i++;
            }
            else
            {
                extra.Add(argv[i]);
            }
        }

        string modelPath = argv[serve + 1];
        string prefix = LogicalVolumes.ModelsTarget + "/";
        string? kv = ValueOf(argv, "--kv-cache");
        string? draft = ValueOf(argv, "--drafter");
        string? method = draft is null ? null : draft == modelPath ? "dspark" : "dflash2";
        if (method is not null && string.Equals(method, model.Speculative?.Method, StringComparison.OrdinalIgnoreCase))
        {
            method = model.Speculative!.Method;
        }

        return model with
        {
            ServedName = ValueOf(argv, "--name") ?? model.ServedName,
            ModelPath = modelPath.StartsWith(prefix, StringComparison.Ordinal) ? modelPath[prefix.Length..] : model.ModelPath,
            KvCacheDtype = kv == "fp8" && model.KvCacheDtype == "auto" ? "auto" : kv ?? model.KvCacheDtype,
            MaxModelLen = int.TryParse(ValueOf(argv, "--context"), out int context) ? context : model.MaxModelLen,
            MaxNumSeqs = int.TryParse(ValueOf(argv, "--parallel"), out int slots) ? slots : model.MaxNumSeqs,
            Speculative = method is null ? null : new SpeculativeDecoding(method, 0)
            {
                DraftModel = draft == modelPath ? null : draft,
            },
            Container = model.Container! with { ExtraArgs = extra },
        };
    }

    private static ModelDefinition ParseSglang(IReadOnlyList<string> argv, ModelDefinition model)
    {
        string? algorithm = ValueOf(argv, "--speculative-algorithm");
        string[] owned =
        [
            "--model-path", "--served-model-name", "--host", "--port", "--speculative-algorithm", "--speculative-draft-model-path",
            .. algorithm is null ? Array.Empty<string>() : [SglangSpeculativeArgs.DepthFlag(algorithm)],
            // The builder adds this from the GPU count unless the saved arguments set it.
            .. LaunchSpecBuilder.SetsSglangTpSize(model.Container!.ExtraArgs) ? Array.Empty<string>() : ["--tp-size"],
        ];

        var extra = new List<string>();
        int start = argv.ToList().IndexOf("sglang.launch_server") + 1;
        // The builder adds this flag itself unless the saved arguments do; it takes no value.
        bool metricsAreOurs = !model.Container!.ExtraArgs.Contains(LaunchSpecBuilder.SglangEnableMetrics, StringComparer.Ordinal);
        for (int i = start; i < argv.Count; i++)
        {
            if (owned.Contains(argv[i], StringComparer.Ordinal))
            {
                i++;
            }
            else if (metricsAreOurs && argv[i] == LaunchSpecBuilder.SglangEnableMetrics)
            {
                continue;
            }
            else
            {
                extra.Add(argv[i]);
            }
        }

        string prefix = LogicalVolumes.ModelsTarget + "/";
        string? path = ValueOf(argv, "--model-path");
        return model with
        {
            ServedName = ValueOf(argv, "--served-model-name") ?? model.ServedName,
            ModelPath = path is not null && path.StartsWith(prefix, StringComparison.Ordinal) ? path[prefix.Length..] : model.ModelPath,
            Speculative = algorithm is null ? null : ParseSpeculative(argv, algorithm, model.Speculative),
            Container = model.Container! with { ExtraArgs = extra },
        };
    }

    private static SpeculativeDecoding ParseSpeculative(IReadOnlyList<string> argv, string algorithm, SpeculativeDecoding? saved)
    {
        // The builder upper-cases the algorithm, so "dflash" saved and DFLASH launched is no change.
        string method = string.Equals(saved?.Method, algorithm, StringComparison.OrdinalIgnoreCase) ? saved!.Method : algorithm;
        int tokens = int.TryParse(ValueOf(argv, SglangSpeculativeArgs.DepthFlag(algorithm)), out int depth) ? depth : 0;
        return new SpeculativeDecoding(method, tokens) { DraftModel = ValueOf(argv, "--speculative-draft-model-path") };
    }

    private static string? ValueOf(IReadOnlyList<string> argv, string flag)
    {
        for (int i = 0; i + 1 < argv.Count; i++)
        {
            if (string.Equals(argv[i], flag, StringComparison.Ordinal))
            {
                return argv[i + 1];
            }
        }

        return null;
    }
}
