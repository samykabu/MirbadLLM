using System.Globalization;
using System.Text.RegularExpressions;
using MirbadLLM.Orchestration.Benchmarking;

namespace MirbadLLM.Orchestration;

/// <summary>
/// The one mapping of a recorded failure to plain words (review XC-05, owner answer 2 on phase 6): the cause in words a
/// reader can act on, then the next step ("The agent at 127.0.0.1:9447 refused the connection. Check that the agent runs
/// on the node, then try again."). A service writes <see cref="Of"/> after the object it names and logs the exception
/// itself; a page prints a stored text through <see cref="Show"/>, so a record saved before this mapping (a socket error, an
/// HTTP status line, an exception type or stack) reads the same way without being rewritten. Product sentences pass
/// unchanged; anything else falls back to <see cref="BenchmarkJobResults.PlainCause"/> and
/// <see cref="BenchmarkJobResults.PlainReason"/> (the cleanup jobs already use). No output of this class matches a rule
/// again, so mapping twice changes nothing.
/// </summary>
public static partial class FailureText
{
    private const string RetryAgent = "Check that the agent runs on the node, then try again.";
    private const string RetryNetwork = "Check that the node is on and its network works, then try again.";

    /// <summary>
    /// What a service stores (after the object it names) instead of an exception's message: the cause in plain words with
    /// the next step. The caller logs the exception.
    /// </summary>
    public static string Of(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        var messages = new List<string>();
        bool timeout = false;
        bool huggingFace = false;
        for (Exception? e = exception; e is not null; e = e.InnerException)
        {
            messages.Add(e.Message);
            timeout |= e is TimeoutException;
            huggingFace |= e is MirbadLLM.NodeRuntime.HuggingFaceApiException
                || (e is MirbadLLM.Agent.Contracts.AgentException agent && Multinode.RemoteAgentErrors.IsHuggingFaceRefusal(agent));
        }

        // An exception type the product defines carries the product's sentence, even when it was never thrown (Task.FromException).
        string fallback = exception.GetType().Assembly.GetName().Name?.StartsWith("MirbadLLM", StringComparison.Ordinal) == true
            && BenchmarkJobResults.PlainReason(exception.Message) is { Length: > 0 } own
            ? own
            : BenchmarkJobResults.PlainCause(exception);
        string text = string.Join(" | ", messages);
        return (huggingFace ? HuggingFaceRule(text) : Rule(text))
            ?? (timeout ? NoAnswerInTime : null)
            ?? ParameterName().Replace(fallback, "");
    }

    /// <summary>
    /// A stored failure text as a page prints it: raw text from before this mapping in plain words (after
    /// <paramref name="subject"/>, the object, when one is given), plain text unchanged; null or blank stays as it is.
    /// </summary>
    public static string? Show(string? recorded, string? subject = null)
    {
        if (string.IsNullOrWhiteSpace(recorded))
        {
            return recorded;
        }

        string plain = Rule(recorded) ?? ParameterName().Replace(BenchmarkJobResults.PlainReason(recorded)!, "");
        return string.Equals(plain, recorded, StringComparison.Ordinal) || subject is null
            ? plain
            : $"{subject.TrimEnd('.', ' ')}. {plain}";
    }

    private const string NoAnswerInTime = "No answer came in time. " + RetryNetwork;

    /// <summary>The first rule that knows the raw text, or null.</summary>
    private static string? Rule(string text)
    {
        // The agent's transport rules below (status, refused, no route, TLS) are about the master's call to the agent; a
        // Hugging Face error that the agent passed on has its own words.
        if (HuggingFace().IsMatch(text))
        {
            return HuggingFaceRule(text);
        }

        if (CertificateRefused().IsMatch(text))
        {
            return "The node's agent showed a certificate the master does not trust. Re-pair the node, then try again.";
        }

        if (Http2().IsMatch(text))
        {
            return "The connection to the agent did not use HTTP/2, which the agent needs. Check that no proxy sits between the master and the node, then try again.";
        }

        if (Tls().IsMatch(text))
        {
            return "The secure connection to the agent failed. Check that the node's certificate is current (re-pair the node if it expired), then try again.";
        }

        if (NoClient().IsMatch(text))
        {
            return "The master has no connection to the node yet (it is new, revoked or not paired). Wait a minute for the next check, or re-pair the node.";
        }

        if (Refused().Match(text) is { Success: true } refused)
        {
            return $"{At("The agent", refused)} refused the connection. {RetryAgent}";
        }

        if (NoName().Match(text) is { Success: true } name)
        {
            return name.Groups["addr"].Success
                ? $"The name {Host(name.Groups["addr"].Value)} could not be found. Check the node's address and the network's name service, then try again."
                : "The node's name could not be found. Check the node's address and the network's name service, then try again.";
        }

        if (NoRoute().Match(text) is { Success: true } route)
        {
            return $"The network has no way to {(route.Groups["addr"].Success ? route.Groups["addr"].Value : "the node")}. {RetryNetwork}";
        }

        if (Cut().IsMatch(text))
        {
            return "The connection was cut before the answer arrived. Try again; if it happens again, look at the agent's log on the node.";
        }

        if (Slow().IsMatch(text))
        {
            return NoAnswerInTime;
        }

        if (Status().Match(text) is { Success: true } status)
        {
            int code = int.Parse(status.Groups["code"].Value, CultureInfo.InvariantCulture);
            return code switch
            {
                401 or 403 => "The agent did not accept the master's credentials. Re-pair the node, then try again.",
                404 => "The agent does not know this request; it may run an older version. Update the agent, then try again.",
                >= 500 => "The agent hit an error of its own while answering. Look at the agent's log on the node, then try again.",
                _ => "The agent turned the request down. Look at the agent's log on the node for the reason.",
            };
        }

        if (DiskFull().IsMatch(text))
        {
            return "The disk is full. Free space on it, then try again.";
        }

        if (Denied().IsMatch(text))
        {
            return "A file could not be written: permission was denied. Check the owner and permissions of the folder, then try again.";
        }

        return null;
    }

    /// <summary>A Hugging Face error in words, or null for a product sentence (a gated model, a repo not found) that already says it.</summary>
    private static string? HuggingFaceRule(string text)
    {
        if (Status().Match(text) is { Success: true } status)
        {
            return int.Parse(status.Groups["code"].Value, CultureInfo.InvariantCulture) switch
            {
                401 or 403 => "Hugging Face refused access: the token is missing, wrong or has no access to this model. Check the token, then try again.",
                404 or 410 => "Hugging Face did not find the model or the file. Check the repo id and the revision, then try again.",
                429 => "Hugging Face rate limited this node. Wait a few minutes, then try again.",
                408 or >= 500 => "Hugging Face had a problem of its own. Wait a few minutes, then try again.",
                _ => "Hugging Face turned the request down. Check the repo id, the revision and the token, then try again.",
            };
        }

        return Unreached().IsMatch(text) || Refused().IsMatch(text) || NoName().IsMatch(text) || NoRoute().IsMatch(text)
            || Tls().IsMatch(text) || Cut().IsMatch(text) || Slow().IsMatch(text)
            ? "Hugging Face could not be reached from this node. Check the node's internet access, then try again."
            : null;
    }

    private static string At(string who, Match match) =>
        match.Groups["addr"].Success ? $"{who} at {match.Groups["addr"].Value}" : who;

    private static string Host(string address) => address.Split(':')[0];

    /// <summary>
    /// The " (Parameter 'node')" an <see cref="ArgumentException"/> appends to the product's sentence, and the "Actual value
    /// was …" line an <see cref="ArgumentOutOfRangeException"/> adds.
    /// </summary>
    [GeneratedRegex(@"\s*\(Parameter '[^']*'\)|\s*Actual value was [^\r\n]*", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex ParameterName();

    /// <summary>A Hugging Face error: it names Hugging Face, or it is the download's own "{origin} refused / has no / answered … HTTP n".</summary>
    [GeneratedRegex(@"Hugging ?Face|huggingface\.co|https?://\S+ (?:refused|has no|answered) .*\bHTTP \d{3}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 1000)]
    private static partial Regex HuggingFace();

    [GeneratedRegex(@"could not be reached", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 1000)]
    private static partial Regex Unreached();

    [GeneratedRegex(@"presented a certificate the master refused|certificate_unknown|bad certificate", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 1000)]
    private static partial Regex CertificateRefused();

    [GeneratedRegex(@"HTTP/2 not negotiated|http2_not_negotiated|HTTP_1_1_REQUIRED", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 1000)]
    private static partial Regex Http2();

    [GeneratedRegex(@"SSL connection could not be established|remote certificate is invalid|AuthenticationException|TLS handshake|handshake failed", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 1000)]
    private static partial Regex Tls();

    [GeneratedRegex(@"No agent client|has no agent client|has no usable agent endpoint", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 1000)]
    private static partial Regex NoClient();

    [GeneratedRegex(@"(?:Connection refused|actively refused it|ECONNREFUSED)\.?\s*(?:\((?<addr>[^()\s]+)\))?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 1000)]
    private static partial Regex Refused();

    [GeneratedRegex(@"(?:No such host is known|Name or service not known|nodename nor servname|Temporary failure in name resolution|Name does not resolve)\.?\s*(?:\((?<addr>[^()\s]+)\))?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 1000)]
    private static partial Regex NoName();

    [GeneratedRegex(@"(?:No route to host|Network is unreachable|Host is unreachable|EHOSTUNREACH|ENETUNREACH)\.?\s*(?:\((?<addr>[^()\s]+)\))?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 1000)]
    private static partial Regex NoRoute();

    [GeneratedRegex(@"Connection reset|forcibly closed|response ended prematurely|Broken pipe|ECONNRESET|was cut:", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 1000)]
    private static partial Regex Cut();

    [GeneratedRegex(@"HttpClient\.Timeout|operation has timed out|Connection timed out|did not properly respond after a period of time|ETIMEDOUT", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 1000)]
    private static partial Regex Slow();

    [GeneratedRegex(@"(?:status code does not indicate success:\s*|\bHTTP\s)(?<code>[1-5]\d\d)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 1000)]
    private static partial Regex Status();

    [GeneratedRegex(@"No space left on device|not enough space on the disk|ENOSPC", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 1000)]
    private static partial Regex DiskFull();

    // Not a bare "Permission denied": a host agent's own sentence ("mount error(13): Permission denied — check the username…") keeps its step.
    [GeneratedRegex(@"Access to the path .* is denied|UnauthorizedAccessException|EACCES", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 1000)]
    private static partial Regex Denied();
}
