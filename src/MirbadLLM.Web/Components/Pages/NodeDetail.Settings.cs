using System.Globalization;
using System.Text.RegularExpressions;
using MirbadLLM.Core;
using MirbadLLM.Web.Api;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.Web.Components.Pages;

/// <summary>
/// The node's Settings form (changes.md 6.21 to 6.24): it saves exactly what the earlier page saved for the same input
/// (NodesPageFullTests.SettingsParity), sends only the changed fields as one PATCH, checks a value as it is typed, and
/// reports beside the form. Concurrent starts is read-only: the agent's own setting is the one that takes effect (D-19).
/// </summary>
public partial class NodeDetail
{
    private SettingsForm? _form;
    private string? _formNodeId;
    private bool _saving;
    private Outcome? _saveOutcome;

    private sealed class SettingsForm
    {
        public string DisplayName { get; set; } = "";

        public string Address { get; set; } = "";

        public string AltAddresses { get; set; } = "";

        public string MemoryReserve { get; set; } = "";

        public Dictionary<string, string> GpuReserves { get; } = new(StringComparer.Ordinal);

        public string VllmImage { get; set; } = "";

        public string VllmDigest { get; set; } = "";

        public string LlamaImage { get; set; } = "";

        public string LlamaDigest { get; set; } = "";

        public string Labels { get; set; } = "";
    }

    private static SettingsForm FormOf(NodeRecord record, NodeCapabilities? caps)
    {
        var form = new SettingsForm
        {
            DisplayName = record.DisplayName ?? "",
            Address = record.Address,
            // One line, separated by spaces (changes.md 6.24); the save still splits on spaces, commas and line breaks.
            AltAddresses = string.Join(" ", record.AltAddresses),
            MemoryReserve = record.MemoryReserveGiB.ToString("0.###", CultureInfo.InvariantCulture),
            VllmImage = record.DefaultVllmImage ?? "",
            VllmDigest = record.DefaultVllmImageDigest ?? "",
            LlamaImage = record.DefaultLlamaCppImage ?? "",
            LlamaDigest = record.DefaultLlamaCppImageDigest ?? "",
            Labels = string.Join(" ", record.Labels),
        };
        foreach (var gpu in (caps?.Gpus ?? []).Where(g => !g.SharesHostMemory))
        {
            form.GpuReserves[gpu.Uuid] = record.GpuReserveGiB.TryGetValue(gpu.Uuid, out double v) ? v.ToString("0.###", CultureInfo.InvariantCulture) : "";
        }

        return form;
    }

    private SettingsForm FormFor(NodeRecord record, NodeCapabilities? caps)
    {
        if (_form is null || _formNodeId != record.Id)
        {
            _form = FormOf(record, caps);
            _formNodeId = record.Id;
        }

        return _form;
    }

    /// <summary>
    /// What is wrong with a field as typed (changes.md 6.22, missed 21), keyed by the field's test id: the reserves, a GPU
    /// reserve, and the two image digests. The master checks the same again when it saves.
    /// </summary>
    private static Dictionary<string, string> FieldErrors(SettingsForm form, IEnumerable<GpuCapability> gpus)
    {
        var errors = new Dictionary<string, string>(StringComparer.Ordinal);
        if (form.MemoryReserve.Trim().Length == 0)
        {
            errors["node-settings-reserve"] = "Memory reserve is required (0 for none).";
        }
        else if (!IsGiB(form.MemoryReserve))
        {
            errors["node-settings-reserve"] = "Memory reserve must be a number of GiB, e.g. 8 or 4.5.";
        }

        foreach (var gpu in gpus)
        {
            if (form.GpuReserves.GetValueOrDefault(gpu.Uuid) is { } text && text.Trim().Length > 0 && !IsGiB(text))
            {
                errors[$"node-settings-gpu-{gpu.Index}"] = "A GPU reserve must be a number of GiB, e.g. 8 or 4.5.";
            }
        }

        if (DigestError(form.VllmDigest) is { } vllm)
        {
            errors["node-settings-vllm-digest"] = vllm;
        }

        if (DigestError(form.LlamaDigest) is { } llama)
        {
            errors["node-settings-llama-digest"] = llama;
        }

        return errors;
    }

    private static bool IsGiB(string text) =>
        double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out _);

    /// <summary>
    /// Why a typed image digest is not one, or null (empty is fine: no pinned digest). The rule is the master's
    /// (NodeApiEndpoints.DigestPattern): "sha256:" and 64 lower-case hex digits.
    /// </summary>
    public static string? DigestError(string? typed)
    {
        string text = (typed ?? "").Trim();
        if (text.Length == 0 || DigestPattern().IsMatch(text))
        {
            return null;
        }

        if (!text.StartsWith("sha256:", StringComparison.Ordinal))
        {
            return "Not a digest: it starts with \"sha256:\", then 64 lower-case hex digits.";
        }

        string hex = text["sha256:".Length..];
        return hex.All(c => c is (>= '0' and <= '9') or (>= 'a' and <= 'f'))
            ? string.Create(CultureInfo.InvariantCulture, $"Not a digest: after \"sha256:\" it needs 64 hex digits and this has {hex.Length}.")
            : "Not a digest: after \"sha256:\" only the digits 0-9 and the lower-case letters a-f.";
    }

    [GeneratedRegex("^sha256:[0-9a-f]{64}$", RegexOptions.CultureInvariant)]
    private static partial Regex DigestPattern();

    private bool SettingsDirty(Nodes.NodeRow row)
    {
        if (_form is null || row.Record is null)
        {
            return false;
        }

        try
        {
            return !IsEmpty(BuildPatch(_form, row.Record));
        }
        catch (FormatException)
        {
            return true;
        }
    }

    private void ResetForm()
    {
        _form = null;
        _saveOutcome = new Outcome(Tone.Idle, "Changes discarded. The form shows what is saved.");
    }

    /// <summary>Sends only the fields that differ from the stored record (absent = keep), as one PATCH.</summary>
    private async Task SaveAsync()
    {
        if (_admin is null || _caller is null || _form is not { } form || _row?.Record is not { } record)
        {
            return;
        }

        var gpus = (_row.Capabilities?.Gpus ?? []).Where(g => !g.SharesHostMemory).ToList();
        if (FieldErrors(form, gpus) is { Count: > 0 } errors)
        {
            _saveOutcome = Outcome.Fail(errors.Count == 1 ? "1 field needs fixing; it says why under it." : $"{errors.Count} fields need fixing; each says why under it.");
            return;
        }

        NodePatchRequest patch;
        try
        {
            patch = BuildPatch(form, record);
        }
        catch (FormatException ex)
        {
            _saveOutcome = Outcome.Fail(ex.Message);
            return;
        }

        if (IsEmpty(patch))
        {
            _saveOutcome = new Outcome(Tone.Idle, "Nothing to save: the settings are unchanged.");
            return;
        }

        var changes = Changes(patch, record, gpus);
        _saving = true;
        _saveOutcome = null;
        try
        {
            await _admin.PatchAsync(record.Id, patch, _caller);
            _saveOutcome = Outcome.Ok($"Saved the settings of {_row.Name} at {_time.GetLocalNow().ToString("HH:mm:ss", CultureInfo.InvariantCulture)}: {string.Join("; ", changes)}.");
            _form = null;
            await ReloadAsync();
        }
        catch (NodeApiException ex)
        {
            // The node API's own sentence for the operator (the actions package keeps them as written).
            _saveOutcome = Outcome.Fail(ex.Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or TimeoutException)
        {
            LogSaveFailed(Log, ex, record.Id);
            _saveOutcome = Outcome.Fail($"The settings of {record.Id} were not saved: the master could not write its node registry. Nothing changed.");
        }
        finally
        {
            _saving = false;
        }
    }

    private static NodePatchRequest BuildPatch(SettingsForm form, NodeRecord record)
    {
        static string? Changed(string value, string? stored) =>
            string.Equals(value.Trim(), stored ?? "", StringComparison.Ordinal) ? null : value.Trim();

        static double ParseGiB(string text, string field) =>
            double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v)
                ? v
                : throw new FormatException($"{field} must be a number of GiB, e.g. 8 or 4.5.");

        var alt = form.AltAddresses.Split(['\n', '\r', ',', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        var labels = form.Labels.Split([' ', ',', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

        double? reserve = null;
        if (form.MemoryReserve.Trim().Length == 0)
        {
            throw new FormatException("Memory reserve is required (0 for none).");
        }

        double parsedReserve = ParseGiB(form.MemoryReserve, "Memory reserve");
        if (parsedReserve != record.MemoryReserveGiB)
        {
            reserve = parsedReserve;
        }

        Dictionary<string, double>? gpuReserves = null;
        if (form.GpuReserves.Count > 0)
        {
            var map = new Dictionary<string, double>(record.GpuReserveGiB, StringComparer.Ordinal);
            foreach ((string uuid, string text) in form.GpuReserves)
            {
                if (text.Trim().Length == 0)
                {
                    map.Remove(uuid);
                }
                else
                {
                    map[uuid] = ParseGiB(text, "A GPU reserve");
                }
            }

            bool same = map.Count == record.GpuReserveGiB.Count && map.All(kv => record.GpuReserveGiB.TryGetValue(kv.Key, out double v) && v == kv.Value);
            gpuReserves = same ? null : map;
        }

        // Concurrent starts is never sent: the master saved it and nothing applied it (D-19).
        return new NodePatchRequest
        {
            DisplayName = Changed(form.DisplayName, record.DisplayName),
            Address = Changed(form.Address, record.Address),
            AltAddresses = alt.SequenceEqual(record.AltAddresses, StringComparer.Ordinal) ? null : alt,
            MemoryReserveGiB = reserve,
            GpuReserveGiB = gpuReserves,
            DefaultVllmImage = Changed(form.VllmImage, record.DefaultVllmImage),
            DefaultVllmImageDigest = Changed(form.VllmDigest, record.DefaultVllmImageDigest),
            DefaultLlamaCppImage = Changed(form.LlamaImage, record.DefaultLlamaCppImage),
            DefaultLlamaCppImageDigest = Changed(form.LlamaDigest, record.DefaultLlamaCppImageDigest),
            Labels = labels.SequenceEqual(record.Labels, StringComparer.Ordinal) ? null : labels,
        };
    }

    private static bool IsEmpty(NodePatchRequest patch) =>
        patch is
        {
            DisplayName: null, Address: null, AltAddresses: null, MemoryReserveGiB: null, GpuReserveGiB: null, MaxConcurrentStarts: null,
            DefaultVllmImage: null, DefaultVllmImageDigest: null, DefaultLlamaCppImage: null, DefaultLlamaCppImageDigest: null, Labels: null,
        };

    /// <summary>What a save would change, in the form's words: "Host RAM reserve 4 → 6.5 GiB", "Labels" (changes.md 6.23).</summary>
    private static List<string> Changes(NodePatchRequest patch, NodeRecord record, IReadOnlyList<GpuCapability> gpus)
    {
        static string Gib(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        static string Shown(string? v) => string.IsNullOrEmpty(v) ? "empty" : v;
        var list = new List<string>();
        if (patch.DisplayName is { } name)
        {
            list.Add($"Display name {Shown(record.DisplayName)} → {Shown(name)}");
        }

        if (patch.Labels is not null)
        {
            list.Add("Labels");
        }

        if (patch.Address is not null)
        {
            list.Add("Agent address");
        }

        if (patch.AltAddresses is not null)
        {
            list.Add("Other addresses");
        }

        if (patch.MemoryReserveGiB is { } reserve)
        {
            list.Add($"Memory reserve {Gib(record.MemoryReserveGiB)} → {Gib(reserve)} GiB");
        }

        if (patch.GpuReserveGiB is { } map)
        {
            foreach (var gpu in gpus)
            {
                double? was = record.GpuReserveGiB.TryGetValue(gpu.Uuid, out double w) ? w : null;
                double? now = map.TryGetValue(gpu.Uuid, out double n) ? n : null;
                if (was != now)
                {
                    list.Add(string.Create(CultureInfo.InvariantCulture,
                        $"GPU {gpu.Index} reserve {(was is { } a ? Gib(a) : "none")} → {(now is { } b ? Gib(b) + " GiB" : "none")}"));
                }
            }
        }

        if (patch.DefaultVllmImage is not null)
        {
            list.Add("Default vLLM image");
        }

        if (patch.DefaultVllmImageDigest is not null)
        {
            list.Add("Approved vLLM image digest");
        }

        if (patch.DefaultLlamaCppImage is not null)
        {
            list.Add("llama.cpp image");
        }

        if (patch.DefaultLlamaCppImageDigest is not null)
        {
            list.Add("Approved llama.cpp image digest");
        }

        return list;
    }
}
