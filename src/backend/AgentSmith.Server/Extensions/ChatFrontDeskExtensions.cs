using AgentSmith.Application.Services.FrontDesk;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Services.FrontDesk;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-06-d153d: the chat front desk — a mention or a direct message outside a linked thread, answered by a
/// front-desk-turn run whose tools are the server's: the MCP read tools as the linked person and open_conversation.
/// The tool surface replaces the Application's empty one; it reads through the admin read mask and settings.
/// </summary>
internal static class ChatFrontDeskExtensions
{
    internal static IServiceCollection AddChatFrontDesk(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<FrontDeskReplies>().AddSingleton<FrontDeskThreads>();
        services.AddScoped<FrontDeskAdmission>().AddScoped<FrontDeskTurn>().AddScoped<IChatFrontDesk, FrontDeskTurnRunner>();
        services.RemoveAll<IFrontDeskToolSurface>();
        return services.AddScoped<IFrontDeskToolSurface, FrontDeskToolSurface>();
    }
}
