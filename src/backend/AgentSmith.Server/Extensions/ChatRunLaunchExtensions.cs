using AgentSmith.Server.Services.ChatLaunch;
using AgentSmith.Server.Services.Webhooks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// The run launchers the rework, waiting-ticket and pull-request starts go through, and what they share with the other
/// doors: the manual init's admission and run rows, and the pull-request context factory. Scoped, because the run rows
/// are written over the scoped unit of work. 2026-12-06-d153d: no chat command starts a run any more; ChatRunStart and
/// its announcer are gone.
/// </summary>
internal static class ChatRunLaunchExtensions
{
    internal static IServiceCollection AddChatRunLaunch(this IServiceCollection services)
    {
        services.AddProjectInit();
        services.TryAddSingleton<PrRunContextFactory>();
        services.AddScoped<ChatTicketRunLauncher>();
        services.AddScoped<ChatTicketlessRunLauncher>();
        services.AddScoped<ChatPrContextResolver>();
        return services.AddChatRunBinding();
    }
}
