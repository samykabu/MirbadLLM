using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;
using MirbadLLM.Orchestration;

#pragma warning disable CA1707 // underscore test names

namespace MirbadLLM.UnitTests.Orchestration;

/// <summary>
/// The one mapping of a recorded failure to plain words (XC-05, owner answer 2 on phase 6): raw samples as the services
/// stored them before this phase, real exceptions, product sentences that pass unchanged, and mapping twice.
/// </summary>
public sealed class FailureTextTests
{
    /// <summary>Raw texts as they were stored or returned before this phase, with words the plain text must carry.</summary>
    public static TheoryData<string, string> RawSamples => new()
    {
        { "Connection refused (127.0.0.1:9447)", "The agent at 127.0.0.1:9447 refused the connection. Check that the agent runs on the node, then try again." },
        { "The agent of node demo-old is unreachable: Connection refused (127.0.0.1:9447)", "The agent at 127.0.0.1:9447 refused the connection." },
        { "No connection could be made because the target machine actively refused it. (127.0.0.1:9447)", "The agent at 127.0.0.1:9447 refused the connection." },
        { "trust: The agent of node demo-old is unreachable: Connection refused (10.0.0.7:7443)", "The agent at 10.0.0.7:7443 refused the connection." },
        { "The SSL connection could not be established, see inner exception.", "The secure connection to the agent failed." },
        { "HTTP/2 not negotiated with the agent of node pc (no downgrade): The SSL connection could not be established, see inner exception.", "did not use HTTP/2" },
        { "The agent of node pc presented a certificate the master refused (RemoteCertificateChainErrors: untrusted root).", "Re-pair the node, then try again." },
        { "The request was canceled due to the configured HttpClient.Timeout of 100 seconds elapsing.", "No answer came in time. Check that the node is on and its network works, then try again." },
        { "Connection timed out (192.168.3.40:9447)", "No answer came in time." },
        { "Name or service not known (demo-edge.lan:9447)", "The name demo-edge.lan could not be found." },
        { "No such host is known. (demo-edge.lan:9447)", "The name demo-edge.lan could not be found." },
        { "No route to host (10.0.0.9:9447)", "The network has no way to 10.0.0.9:9447." },
        { "The response ended prematurely. (ResponseEnded)", "The connection was cut before the answer arrived." },
        { "Response status code does not indicate success: 503 (Service Unavailable).", "The agent hit an error of its own while answering. Look at the agent's log on the node, then try again." },
        { "The agent of node pc answered HTTP 401 with an unreadable body: 'x' is an invalid start of value.", "did not accept the master's credentials. Re-pair the node" },
        { "No agent client: No agent client for node 'pc' (unknown, revoked or not enrolled; refresh the factory after registry changes).", "The master has no connection to the node yet" },
        { "System.IO.IOException: No space left on device : '/srv/mirbadllm/backups/x.tmp'\n   at System.IO.RandomAccess.WriteAtOffset(SafeFileHandle handle)", "The disk is full. Free space on it, then try again." },
        { "Access to the path '/srv/mirbadllm/backups/.probe' is denied.", "permission was denied. Check the owner and permissions of the folder" },
    };

    [Theory]
    [MemberData(nameof(RawSamples))]
    public void Show_PutsARawStoredTextInPlainWords_WithItsNextStep(string raw, string expected)
    {
        string shown = FailureText.Show(raw)!;

        Assert.Contains(expected, shown, StringComparison.Ordinal);
        Assert.DoesNotContain("Exception", shown, StringComparison.Ordinal);
        Assert.DoesNotContain("Connection refused", shown, StringComparison.Ordinal);
        Assert.DoesNotContain(" at System.", shown, StringComparison.Ordinal);
        Assert.Equal(shown, FailureText.Show(shown)); // mapping twice changes nothing
    }

    [Fact]
    public void Show_NamesTheObjectBeforeARawText_AndLeavesAPlainTextAsItWas()
    {
        Assert.Equal(
            "The certificate rotation stopped. The agent at 127.0.0.1:9447 refused the connection. Check that the agent runs on the node, then try again.",
            FailureText.Show("Connection refused (127.0.0.1:9447)", "The certificate rotation stopped"));

        const string Plain = "The certificate rotation of demo-old stopped. The agent at 127.0.0.1:9447 refused the connection. Check that the agent runs on the node, then try again.";
        Assert.Equal(Plain, FailureText.Show(Plain, "The certificate rotation stopped"));
        Assert.Equal(CaRotationEarlyClose, FailureText.Show(CaRotationEarlyClose, "The CA rotation stopped"));
        Assert.Null(FailureText.Show(null));
        Assert.Equal("", FailureText.Show(""));
    }

    [Fact]
    public void Show_DropsAnExceptionTypeAndItsStack_FromAStoredText()
    {
        string shown = FailureText.Show("System.InvalidOperationException: The model is still loading.\n   at MirbadLLM.Orchestration.X.Y()", "The restore stopped")!;

        Assert.Equal("The restore stopped. The model is still loading.", shown);
    }

    [Fact]
    public async Task Of_ARealRefusedConnection_NamesTheAddressAndTheNextStep()
    {
        // A port nothing listens on: the operating system's own refusal text (Linux "Connection refused (…)", Windows "…actively refused it. (…)").
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        using var client = new HttpClient();
        var refused = await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync(new Uri($"http://127.0.0.1:{port}/"), TestContext.Current.CancellationToken));

        string plain = FailureText.Of(refused);

        Assert.Equal($"The agent at 127.0.0.1:{port} refused the connection. Check that the agent runs on the node, then try again.", plain);
    }

    [Fact]
    public void Of_ATimeoutATlsFailureAndAFrameworkFault_ReadInWords()
    {
        var timeout = new TaskCanceledException("A task was canceled.", new TimeoutException("A task was canceled."));
        var tls = new HttpRequestException("The SSL connection could not be established, see inner exception.",
            new AuthenticationException("Authentication failed because the remote party sent a TLS alert: 'HandshakeFailure'."));
        Exception framework = Record.Exception(() => int.Parse("x", System.Globalization.CultureInfo.InvariantCulture))!;

        Assert.StartsWith("No answer came in time.", FailureText.Of(timeout), StringComparison.Ordinal);
        Assert.StartsWith("The secure connection to the agent failed.", FailureText.Of(tls), StringComparison.Ordinal);
        Assert.DoesNotContain("format", FailureText.Of(framework), StringComparison.OrdinalIgnoreCase); // a framework message is named by its kind only
    }

    [Fact]
    public void Of_AProductSentence_PassesUnchanged()
    {
        const string Sentence = "Node 'pc' is revoked; a revoked id is not reused.";
        Exception product = Record.Exception(new Action(() => throw new InvalidOperationException(Sentence)))!;

        Assert.Equal(Sentence, FailureText.Of(product));
        Assert.Equal(Sentence, FailureText.Show(Sentence));

        // A host agent's own sentence that already names its step keeps it.
        const string Agent = "Could not mount //192.0.2.200/backups: mount error(13): Permission denied — check the username and password.";
        Assert.Equal(Agent, FailureText.Show(Agent));
    }

    private const string CaRotationEarlyClose = MirbadLLM.Orchestration.Pki.CaRotationService.EarlyCloseError;
}
