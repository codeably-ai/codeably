using AgentSmith.Contracts.Services;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Adapters;
using FluentAssertions;

namespace AgentSmith.Tests.Dispatcher;

/// <summary>2026-12-08-20ee: a Slack bot token without a signing secret is said once at startup, since every request is refused.</summary>
public sealed class SlackSigningSecretStartupCheckTests
{
    [Fact]
    public void Warning_ABotTokenWithoutASigningSecret_NamesBothVariables()
    {
        var warning = SlackSigningSecretStartupCheck.Warning(new SlackAdapterOptions { BotToken = "xoxb-1" });

        warning.Should().Contain(SlackAdapterOptions.BotTokenVariable).And.Contain(SlackAdapterOptions.SigningSecretVariable)
            .And.Contain("refused");
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("xoxb-1", "secret")]
    public void Warning_SlackUnconfiguredOrComplete_SaysNothing(string? token, string? secret)
    {
        var options = new SlackAdapterOptions();
        if (token is not null) options.BotToken = token;
        if (secret is not null) options.SigningSecret = secret;

        SlackSigningSecretStartupCheck.Warning(options).Should().BeNull();
    }

    [Fact]
    public void Warning_AnUnreadableStoredSecret_IsLeftToTheVerifier()
    {
        var options = new SlackAdapterOptions(name => name == SlackAdapterOptions.SigningSecretVariable
            ? CredentialLookup.Unreadable(name, "no master key") : CredentialLookup.None) { BotToken = "xoxb-1" };

        SlackSigningSecretStartupCheck.Warning(options).Should().BeNull("the verifier names why on every request");
    }
}
