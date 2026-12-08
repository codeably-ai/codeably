using AgentSmith.Contracts.Services;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Tests.Dispatcher;

/// <summary>
/// 2026-11-18-78efb: a Slack signing secret whose stored value exists but cannot be opened refuses every request and
/// the log names the secret and why. 2026-12-08-20ee: no signing secret refuses too, and a request Slack signed passes.
/// </summary>
public sealed class SlackUnreadableSigningSecretTests
{
    [Fact]
    public async Task Verify_AnUnreadableSigningSecret_Refuses_AndLogsTheSecretAndWhy()
    {
        var logs = new RecordingLoggerProvider();
        var options = new SlackAdapterOptions(name => name == SlackAdapterOptions.SigningSecretVariable
            ? CredentialLookup.Unreadable(name, "no master key is configured (key env:1)") : CredentialLookup.None);

        var verified = await Verifier(options.SigningSecretLookup, logs).VerifyAsync(new DefaultHttpContext().Request, CancellationToken.None);

        verified.Should().BeFalse();
        logs.Entries.Should().Contain(e => e.Level == LogLevel.Error
            && e.Message.Contains(SlackAdapterOptions.SigningSecretVariable) && e.Message.Contains("no master key"));
    }

    [Fact]
    public async Task Verify_NoSigningSecretConfigured_Refuses_AndLogsTheVariable()
    {
        var logs = new RecordingLoggerProvider();

        var verified = await Verifier(new SlackAdapterOptions().SigningSecretLookup, logs)
            .VerifyAsync(new DefaultHttpContext().Request, CancellationToken.None);

        verified.Should().BeFalse("an unsigned request could carry any linked person's Slack id");
        logs.Entries.Should().Contain(e => e.Level == LogLevel.Error && e.Message.Contains(SlackAdapterOptions.SigningSecretVariable)
            && e.Message.Contains("Basic Information"));
    }

    [Fact]
    public async Task Verify_ARequestSlackSigned_Passes_AndAWrongSecretOrAStaleOneIsRefused()
    {
        var options = new SlackAdapterOptions { SigningSecret = SlackSignedRequests.Secret };
        async Task<bool> Verify(string secret, DateTimeOffset? at = null)
        {
            var request = new DefaultHttpContext().Request;
            SlackSignedRequests.Sign(request, """{"type":"url_verification","challenge":"c"}""", secret, at);
            return await Verifier(options.SigningSecretLookup, new RecordingLoggerProvider()).VerifyAsync(request, CancellationToken.None);
        }

        (await Verify(SlackSignedRequests.Secret)).Should().BeTrue("the URL-verification challenge is signed like every request");
        (await Verify("another-secret")).Should().BeFalse();
        (await Verify(SlackSignedRequests.Secret, DateTimeOffset.UtcNow.AddMinutes(-10))).Should().BeFalse("a replay window guards it");
    }

    [Fact]
    public async Task Verify_AnAssignedSigningSecret_WinsOverTheReader_AndAnUnsignedRequestIsRefused()
    {
        var options = new SlackAdapterOptions(_ => CredentialLookup.Unreadable("x", "y")) { SigningSecret = "assigned-secret" };

        options.SigningSecretLookup.State.Should().Be(CredentialLookupState.Value);
        (await Verifier(options.SigningSecretLookup, new RecordingLoggerProvider())
            .VerifyAsync(new DefaultHttpContext().Request, CancellationToken.None)).Should().BeFalse();
    }

    private static SlackSignatureVerifier Verifier(CredentialLookup secret, RecordingLoggerProvider logs) =>
        new(secret, new Logger<SlackSignatureVerifier>(new LoggerFactory([logs])));
}
