using AgentSmith.Application.Services.Tickets;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Server.Services.References;
using AgentSmith.Server.Services.SpecDialog;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// The chat dispatch and what it reaches: the spec dialog, reference uploads, the chat run launchers (rework,
/// waiting-ticket and pull-request starts use them), the platform adapters, the message dispatcher and the Slack
/// interaction handler. 2026-12-06-d153d: renamed from IntentExtensions — the intent engine, its handlers, the
/// clarifications and the Slack modals are gone; a sentence reaches the front desk (AddChatThreads).
/// </summary>
internal static class ChatDispatchExtensions
{
    internal static IServiceCollection AddChatDispatch(this IServiceCollection services)
    {
        // 2026-09-18-b4f0: which work-item kind a filed role creates, for the spec-dialog filers.
        services.AddTransient<TicketKindResolver>();
        services.AddSpecDialogServices();
        services.AddReferenceUploads(); // 2026-10-01-283db
        services.AddChatRunLaunch();
        services.AddScoped<PlatformAdapters>();
        services.AddScoped<SlackMessageDispatcher>();
        return services.AddScoped<SlackInteractionHandler>();
    }
}
