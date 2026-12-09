using AgentSmith.Server.Models;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Server.Services.Adapters;

/// <summary>
/// 2026-12-08-48ab: a Teams bot whose TEAMS_APP_TYPE names no token authority receives messages and never answers, so
/// the server says so once at startup, beside the connection check. It only logs; it changes nothing.
/// </summary>
internal sealed class TeamsAppTypeStartupCheck(TeamsAdapterOptions options, ILogger<TeamsAppTypeStartupCheck> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (Warning(options) is { } warning)
            logger.LogWarning("Teams will not answer: {Problem}", warning);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>The setting problem of a configured Teams bot; null when Teams is not configured or the setting is sound.</summary>
    internal static string? Warning(TeamsAdapterOptions options) =>
        string.IsNullOrEmpty(options.AppId) ? null : BotFrameworkTokenProvider.SettingProblem(options);
}
