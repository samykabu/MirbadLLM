using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Agent.Contracts;
using MirbadLLM.Core;
using MirbadLLM.Web.Components.Ui;

namespace MirbadLLM.Web;

/// <summary>An image attached to a message: its file name and size for the label, and the <c>data:</c> URL that is sent.</summary>
public sealed record ChatImage(string Name, long Size, string DataUrl);

/// <summary>
/// Why a reply did not arrive, in plain words (redesign changes.md 2.44, review XC-05): never the exception text.
/// The Playground prints "{model} did not reply: {Cause}", then <see cref="Detail"/>, then Retry and the link.
/// </summary>
/// <param name="Cause">The end of the title: "the API is paused for a benchmark", "it is Stopped".</param>
/// <param name="Detail">What that means and what to do next.</param>
/// <param name="LinkHref">Where the next step is (the job, the model, its log), or null.</param>
/// <param name="LinkLabel">The link's words.</param>
/// <param name="Until">When the pause that caused it is expected to end, if a pause caused it and the job gave an estimate.</param>
public sealed record ChatFailure(string Cause, string Detail, string? LinkHref = null, string? LinkLabel = null, DateTimeOffset? Until = null);

/// <summary>One message of the Playground's conversation.</summary>
public sealed class ChatTurn
{
    public required string Role { get; init; }

    /// <summary>The served name that wrote the reply (a reply only). Regenerate sets it to the model asked again.</summary>
    public string? Model { get; set; }

    public string Content { get; set; } = "";

    public string? Reasoning { get; set; }

    public bool ReasoningCollapsed { get; set; }

    public bool IsStreaming { get; set; }

    /// <summary>The user pressed Stop while this reply arrived; what had arrived is kept.</summary>
    public bool Stopped { get; set; }

    /// <summary>Set when the request failed; the user's message before it is kept and Retry asks again.</summary>
    public ChatFailure? Failure { get; set; }

    public string? FinishReason { get; set; }

    public int? PromptTokens { get; set; }

    public int? CompletionTokens { get; set; }

    public TimeSpan? TimeToFirstToken { get; set; }

    public double? OutputTokensPerSecond { get; set; }

    public IReadOnlyList<ChatImage> Images { get; init; } = [];
}

/// <summary>What a request needs besides the session's own settings: the model, how its runtime takes a reasoning effort, and who explains a failure.</summary>
public sealed record ChatSend(string Model, RuntimeKind Runtime, string? Effort, Func<Exception, Task<ChatFailure>> Explain,
    ThinkingOffMode ThinkingOff = ThinkingOffMode.Switch);

/// <summary>
/// The Playground's conversation and settings for one browser tab (redesign changes.md 2.42, review MO-26). Registered
/// scoped, so it lives as long as the tab's circuit: the conversation is still there after a visit to another page,
/// and is gone after New chat, a reload of the tab, or when the circuit ends.
/// <para>The session streams the reply itself, so <b>a reply that is still arriving keeps arriving while the user is
/// on another page</b> and is complete (or still growing) when they come back. It stops when the user presses Stop,
/// starts a new chat, or the circuit ends.</para>
/// </summary>
public sealed class ChatSession : IDisposable
{
    private static readonly TimeSpan NotifyEvery = TimeSpan.FromMilliseconds(50);
    private CancellationTokenSource? _cts;

    // shortcut: sent images stay in memory as data URLs for the life of the tab (4 of 8 MB a message); keep only thumbnails if that grows too large.
    public List<ChatTurn> Messages { get; } = [];

    /// <summary>Images waiting to go with the next message.</summary>
    public List<ChatImage> Attachments { get; } = [];

    /// <summary>The chosen served name (a model's or a stable name's), or null when none is chosen.</summary>
    public string? Model { get; set; }

    /// <summary>True once the page chose its first model (or decided to choose none), so that happens once per tab.</summary>
    public bool ModelDecided { get; set; }

    public double Temperature { get; set; } = 0.7;

    public int MaxTokens { get; set; } = 1024;

    public bool Thinking { get; set; }

    /// <summary>A reasoning effort level, or empty for the model's default.</summary>
    public string Effort { get; set; } = "";

    public string SystemPrompt { get; set; } = "";

    /// <summary>The text in the message box.</summary>
    public string Draft { get; set; } = "";

    /// <summary>A reply is arriving.</summary>
    public bool Sending { get; private set; }

    /// <summary>What a screen reader hears once a reply is complete; null while one arrives.</summary>
    public string? Announcement { get; private set; }

    /// <summary>Raised when the conversation changed (at most every 50 ms while a reply arrives). Not on the renderer's thread by contract: marshal with InvokeAsync.</summary>
    public event Action? Changed;

    /// <summary>Adds the user's message (the text and the waiting images) and streams the reply to it.</summary>
    public Task SendAsync(IChatClient client, ChatSend send, string text)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(send);
        if (Sending)
        {
            return Task.CompletedTask;
        }

        Messages.Add(new ChatTurn { Role = "user", Content = (text ?? "").Trim(), Images = [.. Attachments] });
        Draft = "";
        Attachments.Clear();
        var reply = new ChatTurn { Role = "assistant" };
        Messages.Add(reply);
        return StreamAsync(client, send, reply);
    }

    /// <summary>
    /// Asks again for <paramref name="reply"/> (Regenerate, and Retry after a failure): the conversation before it is sent
    /// to the model of <paramref name="send"/>, and the new reply takes the old one's place from its first token.
    /// </summary>
    public Task AskAgainAsync(IChatClient client, ChatSend send, ChatTurn reply)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(send);
        ArgumentNullException.ThrowIfNull(reply);
        return Sending || reply.Role != "assistant" || !Messages.Contains(reply) ? Task.CompletedTask : StreamAsync(client, send, reply);
    }

    /// <summary>Stops the reply that is arriving; what arrived stays and is marked.</summary>
    public void Stop() => _cts?.Cancel();

    /// <summary>New chat: stops a reply that is arriving and clears the messages and the waiting images. The model, the settings and the draft stay.</summary>
    public void Clear()
    {
        var running = _cts;
        _cts = null; // the stopped stream no longer owns the session's state
        running?.Cancel();
        Messages.Clear();
        Attachments.Clear();
        Sending = false;
        Announcement = null;
        Changed?.Invoke();
    }

    private async Task StreamAsync(IChatClient client, ChatSend send, ChatTurn reply)
    {
        // Everything before the reply, as the model saw it the first time.
        var history = Messages.Take(Messages.IndexOf(reply))
            .Select(m => new ChatMessage(m.Role, m.Content, m.Images.Count == 0 ? null : [.. m.Images.Select(i => i.DataUrl)]))
            .ToList();
        if (!string.IsNullOrWhiteSpace(SystemPrompt))
        {
            history.Insert(0, new ChatMessage("system", SystemPrompt));
        }

        reply.Model = send.Model;
        reply.Content = "";
        reply.Reasoning = null;
        reply.ReasoningCollapsed = false;
        reply.Stopped = false;
        reply.Failure = null;
        reply.FinishReason = null;
        reply.PromptTokens = reply.CompletionTokens = null;
        reply.TimeToFirstToken = null;
        reply.OutputTokensPerSecond = null;
        reply.IsStreaming = true;

        var cts = new CancellationTokenSource();
        _cts = cts;
        Sending = true;
        Announcement = null;
        Changed?.Invoke();

        var request = new ChatRequest(send.Model, history, Temperature, MaxTokens, Thinking, send.Effort, send.Runtime, send.ThinkingOff);
        var stopwatch = Stopwatch.StartNew();
        var sinceNotify = Stopwatch.StartNew();
        bool noticed = false;
        try
        {
            await foreach (var chunk in client.StreamAsync(request, cts.Token))
            {
                if (chunk.Content is not null)
                {
                    reply.TimeToFirstToken ??= stopwatch.Elapsed;
                    reply.ReasoningCollapsed = true;
                    reply.Content += chunk.Content;
                }

                if (chunk.Reasoning is not null)
                {
                    reply.Reasoning = (reply.Reasoning ?? "") + chunk.Reasoning;
                }

                reply.FinishReason = chunk.FinishReason ?? reply.FinishReason;
                if (chunk.Usage is not null)
                {
                    reply.PromptTokens = chunk.Usage.PromptTokens;
                    reply.CompletionTokens = chunk.Usage.CompletionTokens;
                }

                // The first piece at once, then at most one notice per interval.
                if (!noticed || sinceNotify.Elapsed >= NotifyEvery)
                {
                    noticed = true;
                    Changed?.Invoke();
                    sinceNotify.Restart();
                }
            }
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            reply.Stopped = true;
            reply.FinishReason ??= "stopped";
        }
        catch (Exception ex)
        {
            reply.Failure = await ExplainAsync(send, ex);
        }
        finally
        {
            reply.IsStreaming = false;
            if (reply.CompletionTokens is int completion && reply.TimeToFirstToken is TimeSpan first)
            {
                double seconds = (stopwatch.Elapsed - first).TotalSeconds;
                if (seconds > 0)
                {
                    reply.OutputTokensPerSecond = completion / seconds;
                }
            }

            // A stream that New chat stopped must not end the reply that was started after it.
            if (ReferenceEquals(_cts, cts))
            {
                _cts = null;
                Sending = false;
                Announcement = Announce(reply);
            }

            cts.Dispose();
            Changed?.Invoke();
        }
    }

    private static async Task<ChatFailure> ExplainAsync(ChatSend send, Exception error)
    {
        try
        {
            return await send.Explain(error);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The explanation reads the fleet; when that fails too, say only what is known.
            return ChatFailures.Refused(send.Model, null);
        }
    }

    /// <summary>What screen readers hear once a reply is complete: the model and the whole reply, the stop, or the failure.</summary>
    public static string Announce(ChatTurn reply)
    {
        ArgumentNullException.ThrowIfNull(reply);
        string model = reply.Model ?? "The model";
        return reply.Failure is { } failure ? $"{model} did not reply: {failure.Cause}. {failure.Detail}{(failure.Until is { } until ? $" It should end at about {UiFormat.ClockTimeUtc(until)}." : "")}"
            : reply.Stopped ? (reply.Content.Length == 0 ? $"Stopped by you before {model} replied." : $"Stopped by you. {model} had replied: {reply.Content}")
            : reply.Content.Length == 0 ? $"{model} stopped without a reply."
            : $"{model} replied: {reply.Content}";
    }

    public void Dispose()
    {
        _cts?.Cancel();
        _cts = null;
    }
}

/// <summary>
/// Says why a chat request failed, from what the product can tell apart <i>after</i> the failure: an open maintenance
/// window that pauses the model, the model's state now, an answer that never came, or an answer that was an error.
/// The exception's own text is never used: it is written for logs.
/// </summary>
public static class ChatFailures
{
    public static async Task<ChatFailure> ExplainAsync(IServiceProvider services, IModelEndpointResolver resolver, string servedName, Exception error)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(error);

        var places = await ModelPlaces.LoadAsync(services, resolver);
        var place = Named(places, servedName) ?? Named(await ModelPlaces.StableAsync(services, resolver, places), servedName);

        if (await PausedByAsync(services, place) is { } window)
        {
            return Paused(window);
        }

        if (place is null)
        {
            return new ChatFailure($"no model answers to \"{servedName}\" now",
                "It was deleted or renamed, or no model behind this stable name is left. Choose another model in the list.", "models", "Go to Models");
        }

        if (!place.IsReady)
        {
            return NotReady(place);
        }

        return NoAnswer(error) ? new ChatFailure("its server did not answer",
                $"The request to {place.NodeName} got no answer: the connection failed or timed out. The model is listed as Ready; if this happens again, read its log.",
                ObjectLinks.ModelLogs(place.ModelId), "Log")
            : Refused(servedName, place);
    }

    /// <summary>The model's server (or its node) answered with an error instead of a reply.</summary>
    public static ChatFailure Refused(string servedName, ModelPlace? place) =>
        new("its server refused the request",
            "The server answered with an error in place of a reply. Its log has the server's own words.",
            place is null ? "models" : ObjectLinks.ModelLogs(place.ModelId), place is null ? "Go to Models" : "Log");

    private static ChatFailure Paused(MaintenanceState window)
    {
        bool restore = string.Equals(window.JobKind, MaintenanceJobKinds.Restore, StringComparison.Ordinal);
        string job = restore ? "a restore" : string.Equals(window.JobKind, MaintenanceJobKinds.Tuning, StringComparison.Ordinal) ? "a tuning run" : "a benchmark";
        string holds = restore ? "A backup is being restored and every model is paused"
            : window.NodeId is { } node ? $"{Capital(job)} on {window.ModelId} holds {node}"
            : $"{Capital(job)} on {window.ModelId} pauses every model";
        return new ChatFailure($"the API is paused for {job}",
            $"{holds}; until it ends the paused models answer 503. Press Retry when it has ended.",
            ObjectLinks.Paused(window), restore ? "Open Restore" : "See the job",
            window.EstimatedEnd > DateTimeOffset.UtcNow ? window.EstimatedEnd : null);
    }

    private static ChatFailure NotReady(ModelPlace place)
    {
        string model = ObjectLinks.Model(place.ModelId);
        string which = place.AnswersAs is { } behind ? $"{behind}, the model behind this stable name," : "it";
        return place.State switch
        {
            ModelState.Starting => new($"{which} is Starting", "It is still loading. Press Retry when it is Ready.", ObjectLinks.ModelLogs(place.ModelId), "Log"),
            ModelState.Stopping => new($"{which} is Stopping", "Start it again on its page, then press Retry.", model, "Open the model"),
            ModelState.Failed => new($"{which} is Failed", "Its page says why it failed and what fixes it.", model, "Fix"),
            _ => new($"{which} is Stopped", "Start it on its page, then press Retry.", model, "Open the model"),
        };
    }

    /// <summary>The window that pauses the model now, as the router decides it: a global window pauses everything, a node's window the models it holds.</summary>
    private static async Task<MaintenanceState?> PausedByAsync(IServiceProvider services, ModelPlace? place)
    {
        if (services.GetService<IMaintenanceMode>() is not { } maintenance || maintenance.Active is not { Count: > 0 } windows)
        {
            return null;
        }

        if (windows.FirstOrDefault(w => w.IsGlobal) is { } global)
        {
            return global;
        }

        if (place is null)
        {
            return null;
        }

        var definition = services.GetService<IModelRegistry>() is { } registry ? await registry.GetAsync(place.ModelId) : null;
        return definition is null ? maintenance.ForModel(place.ModelId) : MaintenanceScope.WindowFor(windows, definition);
    }

    // No answer at all: the connection failed, broke or timed out, here or between the master and the node.
    private static bool NoAnswer(Exception? error)
    {
        for (; error is not null; error = error.InnerException)
        {
            if (error is HttpRequestException or IOException or TimeoutException or OperationCanceledException or AgentUnreachableException)
            {
                return true;
            }
        }

        return false;
    }

    private static ModelPlace? Named(IEnumerable<ModelPlace> places, string servedName) =>
        places.FirstOrDefault(p => string.Equals(p.ServedName, servedName, StringComparison.OrdinalIgnoreCase));

    private static string Capital(string text) => char.ToUpperInvariant(text[0]) + text[1..];
}
