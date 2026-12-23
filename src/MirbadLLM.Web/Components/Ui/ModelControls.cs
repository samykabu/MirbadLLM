using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.Orchestration.Multinode;

namespace MirbadLLM.Web.Components.Ui;

/// <summary>What decides whether a model's Start, Stop, Restart, Delete and Chat are on.</summary>
public sealed record ModelControlFacts
{
    /// <summary>The model's state; null when it was not read.</summary>
    public ModelState? State { get; init; }

    /// <summary>The benchmark or tuning job that measures the model now.</summary>
    public JobKind? Job { get; init; }

    /// <summary>What else holds the model: a move, a restore or a placement change (a job is <see cref="Job"/>).</summary>
    public OwnershipKind? HeldBy { get; init; }

    /// <summary>A start of this model waits behind another start on its node.</summary>
    public bool Queued { get; init; }

    /// <summary>The served name of the model the queued start waits for, when known.</summary>
    public string? QueuedBehind { get; init; }

    /// <summary>A start or stop request of this model is not answered yet.</summary>
    public bool Busy { get; init; }

    /// <summary>The fleet has several nodes and the model is on none of them.</summary>
    public bool NotPlaced { get; init; }
}

/// <summary>
/// Why a model's control is off (changes.md 0.5 and 2.12): one place, used by the model header and offered to the
/// Models rows. Each method returns null when the control is on, else the reason in a few words, to be printed beside
/// the control (<c>ActionButton</c> with <c>DisabledReason</c>).
/// </summary>
public static class ModelControls
{
    /// <summary>The reason shown while the state was not read: a running model must never be offered Start by mistake.</summary>
    public const string NotRead = "Needs a state reading";

    /// <summary>Why Start is off.</summary>
    public static string? StartOff(ModelControlFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        return facts.State is null ? NotRead
            : Held(facts)
            ?? (facts.NotPlaced ? "Place it on a node to start it"
            : facts.Queued ? (facts.QueuedBehind is { Length: > 0 } other ? $"Starts when {other} is Ready" : "Queued behind another start on its node")
            : facts.Busy ? "Its start is sent"
            : facts.State switch
            {
                ModelState.Stopping => "Stopping: wait until it reads Stopped",
                ModelState.Ready or ModelState.Starting => "It is already running",
                _ => null,
            });
    }

    /// <summary>Why Stop is off.</summary>
    public static string? StopOff(ModelControlFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        return facts.State is null ? NotRead
            : Held(facts)
            ?? (facts.Busy ? "Its last request is not answered yet"
            : facts.State switch
            {
                ModelState.Stopping => "It is stopping already",
                ModelState.Stopped or ModelState.Failed => "It is not running",
                _ => null,
            });
    }

    /// <summary>Why Restart is off. A Ready or Starting model can be restarted.</summary>
    public static string? RestartOff(ModelControlFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        return facts.State is null ? NotRead
            : Held(facts)
            ?? (facts.Busy ? "Its last request is not answered yet"
            : facts.State switch
            {
                ModelState.Stopping => "Stopping: wait until it reads Stopped",
                ModelState.Stopped or ModelState.Failed => "It is not running: start it",
                _ => null,
            });
    }

    /// <summary>Why Delete is off. Only a model that is not running can be deleted.</summary>
    public static string? DeleteOff(ModelControlFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        return facts.State is null ? NotRead
            : facts.State is ModelState.Ready or ModelState.Starting or ModelState.Stopping ? "Stop the model first"
            : Held(facts) ?? (facts.Queued || facts.Busy ? "Cancel its start first" : null);
    }

    /// <summary>Why Chat is off.</summary>
    public static string? ChatOff(ModelControlFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        return facts.State == ModelState.Ready ? null : "Chat opens once the model is Ready";
    }

    /// <summary>The job, move, restore or placement change that holds the model, as a reason; null when nothing does.</summary>
    public static string? Held(ModelControlFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        return facts.Job switch
        {
            JobKind.Tuning => "A tuning run is measuring it",
            not null => "A benchmark is measuring it",
            null => facts.HeldBy switch
            {
                OwnershipKind.Move => "A move holds it",
                OwnershipKind.Restore => "A restore holds it",
                OwnershipKind.Edit => "A placement change holds it",
                OwnershipKind.Job => "A job holds it",
                _ => null,
            },
        };
    }

    /// <summary>
    /// The served name of the model whose start a queued start of <paramref name="model"/> waits for: another model that
    /// is Starting on the same node (starts on one node run one after the other). Null when there is none.
    /// </summary>
    public static string? StartingBefore(
        ModelDefinition model, IEnumerable<ModelDefinition> models, IReadOnlyDictionary<string, ModelStatus>? statuses)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(models);
        if (statuses is null)
        {
            return null;
        }

        string? node = model.Placement?.NodeId;
        return models.FirstOrDefault(m => !string.Equals(m.Id, model.Id, StringComparison.Ordinal)
            && string.Equals(m.Placement?.NodeId, node, StringComparison.Ordinal)
            && statuses.GetValueOrDefault(m.Id)?.State == ModelState.Starting)?.ServedName;
    }
}

/// <summary>The result of the fit preview before a start or a restart: its tone and the sentence.</summary>
public sealed record ModelFitNote(Tone Tone, string Text);

/// <summary>What the lifecycle dialogs say and read that is the same for a start, a restart and an apply.</summary>
public static class ModelLifecycleWords
{
    /// <summary>
    /// The fit preview of <paramref name="model"/> on its node (<see cref="PlacementFit"/>: the node's last telemetry;
    /// it never refuses, the node decides when it starts the model). Without node services the host's own probe
    /// answers. Null when nothing can be said.
    /// </summary>
    public static async Task<ModelFitNote?> FitAsync(IServiceProvider services, ModelDefinition model, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(model);
        var nodes = services.GetService<INodeRegistry>();
        var models = services.GetService<IModelRegistry>();
        var fit = services.GetService<PlacementFit>() ?? (nodes is null || models is null ? null
            : new PlacementFit(nodes, models, services.GetService<INodeTelemetry>(), services.GetService<INodeStatusCache>(), services.GetService<TimeProvider>()));
        try
        {
            string nodeId = model.Placement?.NodeId
                ?? services.GetService<IOptions<RegistryMigrationOptions>>()?.Value.EffectiveBootstrapNodeId
                ?? RegistryMigrationOptions.DefaultBootstrapNodeId;
            if (fit is not null && await fit.CheckAsync(nodeId, new NodeFitRequest { Definition = model }, ct).ConfigureAwait(false) is { } result)
            {
                return new ModelFitNote(result.Fits switch { true => Tone.Ready, false => Tone.Failed, null => Tone.Busy }, Sentence(result.Message));
            }

            if (services.GetService<IMemoryProbe>() is { } probe)
            {
                double reserve = services.GetService<IOptions<MirbadLLMOptions>>()?.Value.MemoryReserveGiB ?? new MirbadLLMOptions().MemoryReserveGiB;
                double free = Math.Max(0, (await probe.GetAsync(ct).ConfigureAwait(false)).AvailableGiB - reserve);
                bool fits = model.MemoryBudgetGiB <= free;
                return new ModelFitNote(fits ? Tone.Ready : Tone.Failed,
                    $"{(fits ? "Fits" : "Does not fit")}: needs {UiFormat.GiB(model.MemoryBudgetGiB)}, {UiFormat.GiB(free)} free after the {UiFormat.GiB(reserve)} reserve.");
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            // The preview is advice; without it the node still checks at launch.
        }

        return null;
    }

    /// <summary>
    /// A start, stop or restart that did not happen, in plain words: what was asked, why not, and the next step. The
    /// product's own refusals (a held model, a node that takes no command) carry their sentence; a transport error
    /// becomes "did not answer"; no other exception text reaches the page.
    /// </summary>
    /// <param name="ex">What the call threw.</param>
    /// <param name="name">The model's served name.</param>
    /// <param name="action">"start", "stop" or "restart".</param>
    public static string Refusal(Exception ex, string name, string action)
    {
        ArgumentNullException.ThrowIfNull(ex);
        return ex switch
        {
            ModelBusyException busy => EditorRefusals.Runtime(busy, name, action),
            ModelStartConflictException conflict =>
                $"Couldn't {action} {name}: {(string.IsNullOrEmpty(conflict.StartingModelId) ? "another model" : conflict.StartingModelId)} is still starting on its node, " +
                "and two models loading together can both fail. Try again once it is Ready.",
            ModelMemoryAdmissionException => $"Couldn't {action} {name}: the node refused it for memory, also when asked to skip the check. Free memory on the node, then try again.",
            KeyNotFoundException => $"Couldn't {action} {name}: it no longer exists. Go back to Models.",
            TimeoutException or HttpRequestException or IOException or TaskCanceledException or MirbadLLM.Agent.Contracts.AgentUnreachableException =>
                $"Couldn't {action} {name}: its node did not answer. Check the node under Operate, then try again.",
            // The product writes these sentences for the operator (the node is offline or draining, the agent's refusal).
            InvalidOperationException or ArgumentException => $"Couldn't {action} {name}: {ex.Message}",
            _ => $"Couldn't {action} {name}: the request failed before its node answered. Try again.",
        };
    }

    /// <summary>"about 3 min (the last start took 2m 48s)", or that no start was measured.</summary>
    public static string StartTime(TimeSpan? lastStart) => lastStart is { } last
        ? $"{UiFormat.About(last)} (the last start took {UiFormat.Duration(last)})"
        : "not measured yet for this model";

    private static string Sentence(string text)
    {
        text = (text ?? "").Trim();
        if (text.Length == 0)
        {
            return text;
        }

        text = char.ToUpperInvariant(text[0]) + text[1..];
        return text[^1] is '.' or '!' or '?' ? text : text + ".";
    }
}
