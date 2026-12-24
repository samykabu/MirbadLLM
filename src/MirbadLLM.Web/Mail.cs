using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;

namespace MirbadLLM.Web;

/// <summary>
/// Outgoing mail (section <c>MirbadLLM:Mail</c>), for invites and forgotten passwords. The password comes from the
/// environment (<c>MirbadLLM__Mail__Password</c>) and is never shown, logged or saved.
/// </summary>
public sealed class MailOptions
{
    public const string SectionName = "MirbadLLM:Mail";

    /// <summary>The SMTP server ("smtp.gmail.com"). Empty: mail is not set up.</summary>
    public string? Host { get; set; }

    public int Port { get; set; } = 587;

    /// <summary>Encrypt with STARTTLS. Off only for a relay on the same machine.</summary>
    public bool StartTls { get; set; } = true;

    public string? User { get; set; }

    public string? Password { get; set; }

    /// <summary>The sender's address; empty = <see cref="User"/>.</summary>
    public string? From { get; set; }

    /// <summary>
    /// The address people open this console at ("https://mirbad.example"). Links in mail start with it and never with the
    /// address of a request, which whoever sends the request chooses.
    /// </summary>
    public string? PublicUrl { get; set; }

    public string? Sender => string.IsNullOrWhiteSpace(From) ? User : From;

    /// <summary><see cref="PublicUrl"/> with its closing slash, or null when it is not a web address.</summary>
    public Uri? PublicBase =>
        Uri.TryCreate(PublicUrl?.TrimEnd('/') + "/", UriKind.Absolute, out var url) && (url.Scheme == Uri.UriSchemeHttps || url.Scheme == Uri.UriSchemeHttp) ? url : null;

    /// <summary>The setting that is missing or wrong, by name, or null when mail is set up.</summary>
    public string? Missing =>
        string.IsNullOrWhiteSpace(Host) ? "Host"
        : !MailAddress.TryCreate(Sender, out _) ? "From"
        : PublicBase is null ? "PublicUrl"
        : null;
}

public interface IMailSender
{
    /// <exception cref="MailNotSentException">The server refused it or did not answer.</exception>
    Task SendAsync(string address, string subject, string text, CancellationToken ct = default);
}

/// <summary>A mail did not go out. The message is for an Admin and holds no address, link or password.</summary>
public sealed class MailNotSentException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Sends through the configured SMTP server.</summary>
public sealed class SmtpMailSender(IOptions<MailOptions> options) : IMailSender
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    public async Task SendAsync(string address, string subject, string text, CancellationToken ct = default)
    {
        var mail = options.Value;
        if (mail.Missing is { } missing)
        {
            throw new MailNotSentException($"Mail is not set up: {MailOptions.SectionName}:{missing}.");
        }

        using var client = new SmtpClient(mail.Host, mail.Port) { EnableSsl = mail.StartTls };
        if (!string.IsNullOrEmpty(mail.User))
        {
            client.Credentials = new NetworkCredential(mail.User, mail.Password);
        }

        using var message = new MailMessage(mail.Sender!, address, subject, text);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(Timeout);
        try
        {
            await client.SendMailAsync(message, limit.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is SmtpException or InvalidOperationException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            // The server's own words can repeat an address, so only the kind of failure is passed on.
            string cause = ex is SmtpException smtp ? $"the mail server answered {smtp.StatusCode}" : "the mail server did not answer";
            throw new MailNotSentException($"The mail was not sent: {cause}.", ex);
        }
    }
}
