using AgentSmith.Contracts.Services;
using AgentSmith.Server.Models;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Server.Services.Adapters;

/// <summary>
/// 2026-12-08-20ee: a Slack bot token without a signing secret means every Slack request is refused, so the bot looks
/// deaf. The server says so once at startup, beside the refusal each request logs. It only logs; it changes nothing.
/// </summary>
internal sealed class SlackSigningSecretStartupCheck(SlackAdapterOptions options, ILogger<SlackSigningSecretStartupCheck> logger)
    : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (Warning(options) is { } warning)
            logger.LogWarning("Slack will not answer: {Problem}", warning);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>The problem of a Slack bot token that has no signing secret beside it; null when Slack is not configured
    /// or the secret is there. An unreadable stored secret is reported by the verifier, which names why.</summary>
    internal static string? Warning(SlackAdapterOptions options) =>
        string.IsNullOrWhiteSpace(options.BotToken) || options.SigningSecretLookup.State == CredentialLookupState.Unreadable
            || !string.IsNullOrWhiteSpace(options.SigningSecretLookup.Value)
            ? null
            : $"{SlackAdapterOptions.BotTokenVariable} is set but {SlackAdapterOptions.SigningSecretVariable} is not, so every " +
              "request from Slack is refused. Copy the Signing Secret from the Slack app's Basic Information page into " +
              $"{SlackAdapterOptions.SigningSecretVariable} and restart.";
}
