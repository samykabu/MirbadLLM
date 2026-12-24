using System.Globalization;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.Web.Components.Pages;

/// <summary>
/// Model settings (option C, design "model-settings", phase 5 wave 2): the three tabs, the save bar, the refusal that
/// points at its field, the failed callout, Delete in its card and the question before leaving. Add model (IsNew) keeps
/// the old markup until wave 3; everything here runs only when the page edits an existing model.
/// </summary>
public partial class ModelEditor
{
    internal const string TabWhere = "g-where";
    internal const string TabRun = "g-run";
    internal const string TabServer = "g-server";

    /// <summary>One unsaved setting: its change in the form's words, whether it waits for a restart, and its tab.</summary>
    internal sealed record PendingChange(SettingChange Change, bool Restart, string Tab);

    [Inject]
    private IJSRuntime JS { get; set; } = default!;

    private string _tab = TabWhere;
    private bool _loaded;
    private ModelDefinition? _baseline;
    private IReadOnlyList<PendingChange> _changes = [];
    private string? _savedText;
    private bool _savedWaits;
    private bool _savedHeld;
    private string? _saveErrorAt;
    private string? _saveErrorTab;
    private string? _focusField;
    private LeaveGuard? _guard;
    private bool _leaveOpen;
    private bool _leaving;
    private string? _deleteRefusal;
    private ModelStatus? _status;
    private IReadOnlyList<string>? _tokenNames;
    private IJSObjectReference? _settingsModule;

    private static readonly HashSet<string> WhereLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        "Served name", "Model path", "Checkpoint folder", "GPUs", "Per-GPU budgets", "Runtime", "GGUF file", "Projector",
        "Basalt pack", "Pack filename", "Tags", "Source", "Model family", "Advertised context", "Reasoning effort", "Thinking off sends",
        "During jobs on this node",
    };

    private static readonly HashSet<string> ServerLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        "Image", "Image digest", "Extra args", "Container image", "Container image digest", "Container extra args",
        "Registry login", "llama.cpp version", "llama.cpp extra args", "mlx-lm version", "MLX extra args", "Basalt version",
        "With MirbadLLM", "On request", "Stop after idle", "When memory is short",
    };

    /// <summary>
    /// The tab a changed setting sits on, by the name the change list gives it. A name this list does not know (the
    /// parts package renames settings to the form's names) falls on How it runs, where most settings are.
    /// </summary>
    internal static string TabOf(string label) =>
        WhereLabels.Contains(label) ? TabWhere
        : ServerLabels.Contains(label) ? TabServer
        : TabRun;

    private static string TabName(string tab) => tab switch
    {
        TabWhere => "Where and what",
        TabServer => "Server and lifecycle",
        _ => "How it runs",
    };

    private static readonly string[] Tabs = [TabWhere, TabRun, TabServer];

    private bool IsRunningNow => _runningState is ModelState.Starting or ModelState.Ready;

    private bool SettingsDirty => !_leaving && _changes.Count > 0;

    /// <summary>What the form would save now, built as Save builds it (tags included).</summary>
    private ModelDefinition? SettingsDraft()
    {
        if (_original is null || Id is null)
        {
            return null;
        }

        try
        {
            return WithPlacementEdits(Draft(Id, _original) with { Tags = EffectiveTags.ToList() });
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or InvalidOperationException or OverflowException)
        {
            return null; // a half-typed value: the list keeps what it showed until the form reads again
        }
    }

    /// <summary>Read once per render, at the top of the Settings markup.</summary>
    private IReadOnlyList<PendingChange> ComputeChanges()
    {
        if (_baseline is null || SettingsDraft() is not { } now)
        {
            return _changes;
        }

        var restart = SettingChanges.AllRestartNeeded(_baseline, now);
        var list = new List<PendingChange>(restart.Select(c => new PendingChange(c, true, TabOf(c.Label))));
        list.AddRange(AppliesNow(_baseline, now).Select(c => new PendingChange(c, false, TabOf(c.Label))));

        // A JSON text that does not parse saves as nothing: still a change the user made, and Save says what is wrong.
        if (!IsLlamaCpp && !IsMlx && !IsSharedContainer)
        {
            AddText(list, "Other compilation-config keys", "Other compilation-config keys", _baselineCompilationJson, _model.CompilationExtraJson);
            AddText(list, "Advanced speculative keys", "Speculative decoding", _baselineSpeculativeJson, _model.SpeculativeExtraJson);
        }

        return list;
    }

    private string _baselineCompilationJson = "";
    private string _baselineSpeculativeJson = "";

    private static void AddText(List<PendingChange> list, string label, string coveredBy, string before, string after)
    {
        if (!string.Equals(before.Trim(), after.Trim(), StringComparison.Ordinal) && !list.Any(c => c.Change.Label == coveredBy))
        {
            list.Add(new PendingChange(new SettingChange(label, Or(before, "none"), Or(after, "none")), true, TabRun));
        }
    }

    private static string Or(string? value, string fallback) => string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();

    /// <summary>The settings that take effect without a restart (the router, the scheduler and the catalog read them).</summary>
    internal static IReadOnlyList<SettingChange> AppliesNow(ModelDefinition before, ModelDefinition after)
    {
        var culture = CultureInfo.InvariantCulture;
        var changes = new List<SettingChange>();
        void Add(string label, string old, string @new)
        {
            if (!string.Equals(old, @new, StringComparison.Ordinal))
            {
                changes.Add(new SettingChange(label, old, @new));
            }
        }

        Add("Tags", Join(before.Tags), Join(after.Tags));
        Add("Reasoning effort", before.DefaultReasoningEffort ?? "runtime default", after.DefaultReasoningEffort ?? "runtime default");
        // The router reads it on each request (ReasoningEffort.ApplyThinkingOff), so it never waits for a restart.
        Add("Thinking off sends", ThinkingOffWords(before.ThinkingOff), ThinkingOffWords(after.ThinkingOff));
        Add("Model family", before.AlmanacFamily ?? "none", after.AlmanacFamily ?? "none");
        Add("Advertised context", before.AdvertisedContext?.ToString("N0", culture) ?? "unknown", after.AdvertisedContext?.ToString("N0", culture) ?? "unknown");
        Add("Source", Sources(before.Sources), Sources(after.Sources));
        // The router reads it on each request (no restart), and no other change list names it. A change of Model kind
        // already names the switch that carries it along.
        if (before.LlamaCpp is { Embedding: true } a && after.LlamaCpp is { Embedding: true } b)
        {
            Add("Dimensions", a.EmulatesDimensions ? "answered" : "off", b.EmulatesDimensions ? "answered" : "off");
        }

        Add("During jobs on this node", before.KeepServingDuringJobs ? "keeps serving" : "pauses", after.KeepServingDuringJobs ? "keeps serving" : "pauses");
        Add("With MirbadLLM", before.AutoStart ? "starts" : "off", after.AutoStart ? "starts" : "off");
        Add("On request", before.StartOnRequest ? "starts" : "off", after.StartOnRequest ? "starts" : "off");
        Add("Stop after idle", Minutes(before.IdleStopMinutes), Minutes(after.IdleStopMinutes));
        Add("When memory is short", before.StopToMakeRoom ? "may be stopped" : "keeps running", after.StopToMakeRoom ? "may be stopped" : "keeps running");
        return changes;

        static string ThinkingOffWords(ThinkingOffMode mode) => mode == ThinkingOffMode.LowestEffort ? "lowest effort" : "the switch";
        static string Join(IReadOnlyList<string>? tags) => tags is { Count: > 0 } ? string.Join(", ", tags) : "none";
        static string Minutes(int? minutes) => minutes is { } m ? string.Create(CultureInfo.InvariantCulture, $"{m} min") : "never";
        static string Sources(IReadOnlyList<ModelSource>? sources) => sources is { Count: > 0 }
            ? string.Join("; ", sources.Select(s => s.RepoId + (s.Revision is { } r ? "@" + r : "") + " → " + s.Folder +
                (s.AllowPatterns is { Count: > 0 } p ? " (" + string.Join(", ", p) + ")" : "")))
            : "none";
    }

    private int ChangedOn(string tab) => _changes.Count(c => c.Tab == tab);

    private bool ErrorOn(string tab) => SettingsErrors().Any(e => e.Tab == tab);

    /// <summary>The fields the form's validation refuses now, with their tab (the tab label's error mark).</summary>
    private IEnumerable<(string Tab, string Field, string Message)> SettingsErrors()
    {
        if (_form?.EditContext is not { } form)
        {
            yield break;
        }

        bool refusedFieldMarked = false;
        foreach (var (field, tab, element) in ValidatedFields())
        {
            if (form.GetValidationMessages(field).FirstOrDefault() is { } message)
            {
                refusedFieldMarked |= element == _saveErrorAt;
                yield return (tab, element, message);
            }
        }

        // A refusal that points at a field already marked is the same error, not a second one.
        if (_saveError is not null && _saveErrorTab is not null && !refusedFieldMarked)
        {
            yield return (_saveErrorTab, _saveErrorAt ?? "", _saveError);
        }
    }

    /// <summary>The validated members of the form on Settings: their tab and the element that takes the value.</summary>
    private IEnumerable<(FieldIdentifier Field, string Tab, string Element)> ValidatedFields()
    {
        FieldIdentifier F(Expression<Func<object?>> e) => FieldIdentifier.Create(e);
        yield return (F(() => _model.ServedName), TabWhere, "field-served-name");
        yield return (F(() => _model.AlmanacFamily), TabWhere, "field-almanac-family");
        yield return (F(() => _model.AdvertisedContext), TabWhere, "field-advertised-context");
        if (!IsNim)
        {
            yield return (F(() => _model.ModelPath), TabWhere, "field-model-path");
        }

        yield return (F(() => _model.MemoryBudgetGiB), TabRun, "field-memory-budget");
        if (IsTensorFold)
        {
            yield return (F(() => _model.MaxModelLen), TabRun, "field-tensorfold-context");
            yield return (F(() => _model.MaxNumSeqs), TabRun, "field-tensorfold-slots");
        }
        else if (IsBasalt)
        {
            yield return (F(() => _model.MaxModelLen), TabRun, "field-basalt-context");
            yield return (F(() => _model.MaxNumSeqs), TabRun, "field-basalt-slots");
            yield return (F(() => _model.KvCacheDtype), TabRun, "field-basalt-kv");
        }
        else if (!IsLlamaCpp && !IsMlx && !IsSharedContainer)
        {
            yield return (F(() => _model.MaxModelLen), TabRun, "field-max-model-len");
            yield return (F(() => _model.MaxNumSeqs), TabRun, "field-max-num-seqs");
            yield return (F(() => _model.KvCacheDtype), TabRun, "field-kv-cache-dtype");
        }

        if (_model.SpeculativeEnabled && (_runtime == RuntimeKind.Vllm || _runtime == RuntimeKind.Sglang))
        {
            yield return (F(() => _model.SpeculativeNumTokens), TabRun, "field-speculative-num-tokens");
        }

        yield return (F(() => _model.IdleStopMinutes), TabServer, "field-idle-stop-minutes");
    }

    /// <summary>Settings' invalid submit: the first refused field names its tab and gets the focus (changes.md 3, new 3).</summary>
    private Task OnSettingsInvalidAsync()
    {
        _saveError = null; // count this submit's errors, not the last refusal
        if (SettingsErrors().FirstOrDefault() is { Field.Length: > 0 } first)
        {
            int count = SettingsErrors().Count();
            _saveError = count == 1 ? "1 field needs fixing." : $"{count} fields need fixing.";
            _saveErrorDetails = [];
            _saveErrorTab = first.Tab;
            _saveErrorAt = first.Field;
            _saveErrorField = first.Message;
            GoToField(first.Tab, first.Field);
        }
        else
        {
            _saveError = "A setting is not valid: check the marked fields and save again.";
            _saveErrorTab = null;
        }

        return Task.CompletedTask;
    }

    /// <summary>The message of the first refused field, shown in the bar after the tab and field names.</summary>
    private string? _saveErrorField;

    /// <summary>
    /// Where a refusal of SaveAsync points (the save bar's "Go to field"): set beside every <c>_saveError</c> of an
    /// existing model. Add model ignores it.
    /// </summary>
    private void PointAt(string tab, string element)
    {
        _saveErrorTab = tab;
        _saveErrorAt = element;
    }

    private void SelectTab(string tab) => _tab = tab;

    private void GoToField(string tab, string element)
    {
        _tab = tab;
        _focusField = element;
    }

    private void GoToRefusedField()
    {
        if (_saveErrorTab is { } tab)
        {
            GoToField(tab, _saveErrorAt ?? "");
        }
    }

    /// <summary>The label a field shows, for the bar: "How it runs › Memory budget".</summary>
    private string FieldName(string element) => element switch
    {
        "field-served-name" => "Served name",
        "field-model-path" => "Model path",
        "field-almanac-family" => "Model family",
        "field-advertised-context" => "Advertised context",
        "field-memory-budget" => "Memory budget",
        "field-max-model-len" or "field-tensorfold-context" or "field-basalt-context" or "field-llama-context" or "mlx-context" => "Context per request",
        "field-max-num-seqs" or "field-tensorfold-slots" or "field-basalt-slots" or "field-llama-parallel" or "mlx-parallel" => "Concurrent requests",
        "field-kv-cache-dtype" or "field-basalt-kv" or "field-tensorfold-kv" => "KV cache type",
        "field-speculative-num-tokens" => _runtime == RuntimeKind.Sglang ? "Draft depth" : "Speculative tokens",
        "field-speculative-method" => _runtime == RuntimeKind.Vllm ? "Method" : "Algorithm",
        "field-speculative-extra" => "Advanced speculative keys",
        "field-speculative-draft-model" => "Draft model path",
        "field-compilation-config" => "Other compilation-config keys",
        "field-idle-stop-minutes" => "Stop after idle",
        "field-image-digest" => "Image digest",
        "field-extra-args" => "Extra args",
        "field-container-env" => "Environment variables",
        "field-container-secret-env" => "Secret variables",
        "field-registry-token" => "Registry login: saved token",
        "field-basalt-pack" => "Pack filename",
        "field-basalt-reasoning-effort" => "Basalt reasoning effort",
        "field-basalt-spec-depth" => "Draft depth",
        "field-thinking-off" => "Thinking off sends",
        "add-extra-source" => "Extra checkpoints",
        "placement-gpus" or "single-node-gpus" => "GPUs",
        "placement-section" => "Placement",
        "field-node-readonly" => "Node",
        "llamacpp-section" or "llamacpp-server" => "llama.cpp settings",
        "mlx-section" or "mlx-server" => "MLX settings",
        _ => "",
    };

    /// <summary>The tab and field a SaveAsync refusal points at, from the text it shows.</summary>
    private void PointRefusal(string error)
    {
        (string tab, string element) = error switch
        {
            _ when error.StartsWith("Image digest", StringComparison.Ordinal) => (TabServer, "field-image-digest"),
            _ when error.StartsWith("Tick at least one GPU", StringComparison.Ordinal) => (TabWhere, _multiNode ? "placement-gpus" : "single-node-gpus"),
            _ when error.StartsWith("Speculative decoding needs", StringComparison.Ordinal) => (TabRun, "field-speculative-method"),
            _ when error.StartsWith("Advanced speculative keys", StringComparison.Ordinal) => (TabRun, "field-speculative-extra"),
            _ when error.StartsWith("Other compilation-config keys", StringComparison.Ordinal) => (TabRun, "field-compilation-config"),
            _ when error.StartsWith("Every extra checkpoint", StringComparison.Ordinal) => (TabWhere, "add-extra-source"),
            _ when error.StartsWith("Extra args", StringComparison.Ordinal) => (TabServer, "field-extra-args"),
            // Before the pack rule: the draft depth refusal ends "the pack's default".
            _ when error.StartsWith("Basalt draft depth", StringComparison.Ordinal) => (TabRun, "field-basalt-spec-depth"),
            _ when error.StartsWith("Basalt reasoning effort", StringComparison.Ordinal) || error.Contains("reasoning effort or draft depth", StringComparison.Ordinal) =>
                (TabRun, BasaltFlagsOff is null || !string.IsNullOrEmpty(_basaltEffort) ? "field-basalt-reasoning-effort" : "field-basalt-spec-depth"),
            _ when error.Contains("Basalt", StringComparison.OrdinalIgnoreCase) && error.Contains("pack", StringComparison.OrdinalIgnoreCase) => (TabWhere, "field-basalt-pack"),
            _ when error.Contains("saved token", StringComparison.Ordinal) => (TabServer, _model.ContainerSecretEnvText.Contains('=') ? "field-container-secret-env" : "field-registry-token"),
            _ when error.Contains("is not NAME=value", StringComparison.Ordinal) => (TabRun, "field-container-env"),
            _ when error.Contains("placement", StringComparison.OrdinalIgnoreCase) || error.Contains(" holds ", StringComparison.Ordinal) => (TabWhere, _multiNode ? "placement-section" : _singleNode is { Discrete: true } ? "single-node-gpus" : "field-node-readonly"),
            _ when IsLlamaCpp => (TabRun, "llamacpp-section"),
            _ when IsMlx => (TabRun, "mlx-section"),
            _ when _runtime == RuntimeKind.Sglang && error.Contains("speculative", StringComparison.OrdinalIgnoreCase) => (TabRun, "field-speculative-method"),
            _ => (TabRun, ""),
        };
        PointAt(tab, element);
        _saveErrorField = null;
    }

    /// <summary>Called at the end of loading an existing model: what the form shows now is "no change".</summary>
    private async Task LoadSettingsAsync(ModelStatus status)
    {
        _status = status;
        string hash = new Uri(Nav.Uri).Fragment.TrimStart('#');
        if (Tabs.Contains(hash))
        {
            _tab = hash;
        }

        if (IsSharedContainer && Services.GetService<ITokenStore>() is { } store)
        {
            try
            {
                _tokenNames = [.. (await store.ListAsync()).Select(t => t.Name).Order(StringComparer.OrdinalIgnoreCase)];
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or UnauthorizedAccessException)
            {
                _tokenNames = null; // the text box stays
            }
        }

        ResetBaseline();
    }

    private void ResetBaseline()
    {
        _baseline = SettingsDraft();
        _baselineCompilationJson = _model.CompilationExtraJson ?? "";
        _baselineSpeculativeJson = _model.SpeculativeExtraJson ?? "";
        _changes = [];
    }

    /// <summary>Discard: the form reads the stored model again.</summary>
    private async Task DiscardAsync()
    {
        var stored = await Registry.GetAsync(Id!) ?? _original;
        if (stored is null)
        {
            return;
        }

        _original = stored;
        LoadForm(stored);
        _gpus = [.. stored.Placement?.GpuUuids ?? []];
        _nodeId = stored.Placement?.NodeId ?? _nodeId;
        _keepServing = stored.KeepServingDuringJobs;
        _maxModelLenCustom = !_maxModelLenPresets.Contains(_model.MaxModelLen);
        _maxNumSeqsCustom = !VllmOptionsCatalog.MaxNumSeqsPresets.Contains(_model.MaxNumSeqs);
        _saveError = null;
        _saveErrorDetails = [];
        _saveErrorTab = null;
        _saveErrorAt = null;
        _saveErrorField = null;
        _saveNotice = null;
        _savedText = null;
        _tagError = null;
        _tagInput = "";
        _form?.EditContext?.MarkAsUnmodified();
        RecomputeMlx();
        if (IsLlamaCpp)
        {
            await ReadGgufAsync();
        }

        if (_multiNode)
        {
            await RefreshFitAsync();
        }

        _form?.EditContext?.NotifyValidationStateChanged();
        ResetBaseline();
    }

    /// <summary>The text of a saved save, in the bar: what applies now and what waits for a restart (B 16).</summary>
    private string SavedText(IReadOnlyList<PendingChange> saved, bool restarting = false)
    {
        string at = SavedAt();
        var now = saved.Where(c => !c.Restart).Select(c => c.Change.Label).Distinct().ToList();
        var waiting = saved.Where(c => c.Restart).Select(c => c.Change.Label).Distinct().ToList();
        var parts = new List<string> { $"Saved {at}." };
        if (now.Count > 0)
        {
            parts.Add($"{Names(now)} {(now.Count == 1 ? "applies" : "apply")} now.");
        }

        if (waiting.Count > 0)
        {
            parts.Add(restarting
                ? $"{_model.ServedName} restarts with {Count(waiting.Count, "new setting")}: {Names(waiting)}."
                : IsRunningNow
                    ? $"{Count(waiting.Count, "setting")} {(waiting.Count == 1 ? "waits" : "wait")} for a restart: {Names(waiting)}."
                    : $"{Count(waiting.Count, "setting")} {(waiting.Count == 1 ? "applies" : "apply")} at the next start: {Names(waiting)}.");
        }
        else if (now.Count == 0)
        {
            parts.Add("Nothing had changed.");
        }

        return string.Join(" ", parts);
    }

    /// <summary>The time of a save, "14:22": a time alone, not a date (KIT rule 11).</summary>
    private string SavedAt() =>
        (Services.GetService<TimeProvider>() ?? TimeProvider.System).GetLocalNow().ToString("HH:mm", CultureInfo.InvariantCulture);

    private static string Count(int n, string noun) => n == 1 ? $"1 {noun}" : $"{n} {noun}s";

    private static string Names(List<string> names) => names.Count switch
    {
        0 => "",
        1 => names[0],
        _ => string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1],
    };

    /// <summary>One change for the bar: "Context per request 32,768 → 65,536", long values shortened.</summary>
    private static string ChangeText(SettingChange change) =>
        change.Label + " " + Short(change.Old) + " → " + Short(change.New);

    private static string Short(string value) => value.Length <= 32 ? value : value[..29] + "…";

    private string RestartLine(IReadOnlyList<PendingChange> changes)
    {
        int restart = changes.Count(c => c.Restart);
        int now = changes.Count - restart;
        var parts = new List<string>();
        if (restart > 0)
        {
            parts.Add(IsRunningNow ? $"Restart needed for {restart}" : $"{restart} apply at the next start");
        }

        if (now > 0)
        {
            var names = changes.Where(c => !c.Restart).Select(c => c.Change.Label).Distinct().ToList();
            parts.Add(names.Count <= 2 ? $"{Names(names)} {(names.Count == 1 && now == 1 ? "applies" : "apply")} at once" : $"{now} apply at once");
        }

        return string.Join("; ", parts) + ".";
    }

    private void AskToLeave(string? target)
    {
        _ = target;
        _leaveOpen = true;
    }

    private async Task<Outcome?> LeaveSettingsAsync()
    {
        if (_guard is not null)
        {
            await _guard.LeaveAsync();
        }

        return null;
    }

    private Task OpenPendingApplyAsync() =>
        _apply is not null && _original is not null ? _apply.OpenForPendingAsync(_original) : Task.CompletedTask;

    /// <summary>The failed model's cause, above the tabs (changes.md 3, new 5; MO-11).</summary>
    private bool ShowFailure => _status?.State == ModelState.Failed;

    private string FailureTitle
    {
        get
        {
            string where = _original?.Placement?.NodeId is { } node ? $" on {node}" : "";
            string? error = _status?.Error;
            return string.IsNullOrWhiteSpace(error)
                ? $"{_model.ServedName} failed{where}"
                : $"{_model.ServedName} failed{where}: {UiFormat.FailureSummary(error, 160)}";
        }
    }

    /// <summary>The settings on this page that decide a failure like this one, with their tabs.</summary>
    private string FailureSettings
    {
        get
        {
            string where = _original?.Placement?.GpuUuids is { Count: > 0 } ? "GPUs (Where and what), " : "";
            string context = IsNim ? "" : " and Context per request";
            return $"The settings that decide this are on this page: {where}Memory budget{context} (How it runs).";
        }
    }

    /// <summary>Once the form is drawn: text fields commit as they are typed, so the leave question sees the change.</summary>
    private async Task CommitOnInputAsync()
    {
        _commitOnInput = true;
        try
        {
            _settingsModule ??= await JS.InvokeAsync<IJSObjectReference>("import", "./Components/Pages/ModelEditor.razor.js");
            if (_settingsModule is not null)
            {
                await _settingsModule.InvokeVoidAsync("commitOnInput");
            }
        }
        catch (Exception ex) when (ex is JSException or InvalidOperationException or TaskCanceledException or JSDisconnectedException)
        {
            // Without it a text field commits when it loses the focus, as it did before.
        }
    }

    private bool _commitOnInput;

    private async Task FocusPendingFieldAsync()
    {
        if (_focusField is not { Length: > 0 } field)
        {
            _focusField = null;
            return;
        }

        _focusField = null;
        try
        {
            _settingsModule ??= await JS.InvokeAsync<IJSObjectReference>("import", "./Components/Pages/ModelEditor.razor.js");
            if (_settingsModule is not null)
            {
                await _settingsModule.InvokeVoidAsync("focusField", field);
            }
        }
        catch (Exception ex) when (ex is JSException or InvalidOperationException or TaskCanceledException or JSDisconnectedException)
        {
            // Focus is a convenience: the tab is open and the message sits under the field.
        }
    }
}
