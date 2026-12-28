using System.Globalization;
using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;

namespace MirbadLLM.Orchestration.Multinode;

/// <summary>Launch arguments for TensorFold's native CUDA server.</summary>
public static class TensorFoldArgs
{
    public const string Binary = "tensorfold-native";
    public const string NemoChonkBinary = "tensorfold-nemochonk";

    public static IReadOnlyList<string> Methods { get; } = ["dflash2", "dspark"];

    internal static IReadOnlyList<string> OwnedFlags { get; } =
        ["--name", "--host", "--port", "-p", "--context", "--parallel", "--kv-cache", "--drafter", "--no-drafts", "--backend"];

    internal static IReadOnlyList<string> Build(ModelDefinition model, int port)
    {
        string modelPath = $"{LogicalVolumes.ModelsTarget}/{model.ModelPath}";
        string[] draftArgs = model.Speculative switch
        {
            null => ["--no-drafts"],
            { DraftModel: { } draftModel } => ["--drafter", draftModel],
            _ => ["--drafter", modelPath],
        };

        // Mia's image provides tensorfold-native as ENTRYPOINT; other profiles supply the binary in CMD.
        // 1.4.10 ships NemoChonk CUDA as a standalone build target outside the default CUDA registry.
        bool nemoChonk = model.Container?.Image == NemoChonkRecipe.Image &&
            model.Sources.Any(s => s.Folder == model.ModelPath &&
                s.RepoId.Equals("mistralai/NemoChonk-Nano-95B-A7B-Preview", StringComparison.OrdinalIgnoreCase));
        string binary = nemoChonk ? NemoChonkBinary : Binary;
        bool imageEntrypoint = model.InstallRecipeId is "qwen4-35b-fp8-tensorfold-v1" or "qwen4-35b-fp8-tensorfold-v150";
        return [.. !imageEntrypoint ? new[] { binary } : Array.Empty<string>(), "serve", modelPath,
            "--name", model.ServedName, "--host", "0.0.0.0", "--port", port.ToString(CultureInfo.InvariantCulture),
            "--context", model.MaxModelLen.ToString(CultureInfo.InvariantCulture),
            "--parallel", model.MaxNumSeqs.ToString(CultureInfo.InvariantCulture),
            "--kv-cache", model.KvCacheDtype == "auto" ? "fp8" : model.KvCacheDtype,
            .. !imageEntrypoint ? Array.Empty<string>() : new[] { "--backend", "cuda" },
            .. draftArgs, .. model.Container!.ExtraArgs];
    }

    public static string? Problem(ModelDefinition model)
    {
        if (model.MaxModelLen <= 0 || model.MaxNumSeqs <= 0)
        {
            return "TensorFold needs a positive context length and slot count.";
        }

        if (model.KvCacheDtype is not ("auto" or "fp8" or "bf16"))
        {
            return "TensorFold KV cache must be fp8 or bf16 (auto uses fp8).";
        }

        if (model.Speculative is not { } speculative)
        {
            return null;
        }

        if (speculative.NumSpeculativeTokens != 0 || !speculative.Extra.IsEmpty)
        {
            return "TensorFold uses the selected drafter's draft depth and does not take speculative configuration keys.";
        }

        string? draft = speculative.DraftModel;
        string prefix = LogicalVolumes.ModelsTarget + "/";
        return speculative.Method?.ToLowerInvariant() switch
        {
            "dspark" when draft is null => null,
            "dspark" => "TensorFold DSpark uses the checkpoint's bundled draft head. Clear the draft model path.",
            "dflash2" when draft is not null && draft.StartsWith(prefix, StringComparison.Ordinal) &&
                LlamaCppArgsBuilder.IsRelativePath(draft[prefix.Length..]) && draft != prefix + model.ModelPath => null,
            "dflash2" => "TensorFold DFlash2 needs a separate draft model folder under /models.",
            _ => "TensorFold speculative decoding needs dflash2 or dspark.",
        };
    }
}
