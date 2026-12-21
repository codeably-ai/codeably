using AgentSmith.Contracts.Dialogue;
using AgentSmith.Infrastructure.Persistence.Extensions;
using AgentSmith.Infrastructure.Services.Dialogue;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Server.Services.ChatRuns;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// Following a run back to the chat thread whose conversation follows its ticket (2026-12-06-d153e): the durable binding, the reads of a run's
/// standing and of its current question, the posters by platform, and the watcher that runs
/// on every replica.
/// </summary>
internal static class ChatRunBindingExtensions
{
    internal static IServiceCollection AddChatRunBinding(this IServiceCollection services)
    {
        services.AddChatRunBindingStore();
        services.AddSingleton<IDialogueQuestionReader, RedisDialogueQuestionReader>();
        services.AddTransient<ChatThreadAdapters>();
        services.AddTransient<ChatRunLink>();
        services.AddTransient<ChatRunOutcomeText>();
        services.AddTransient<ChatRunOutcomeNotifier>();
        services.AddTransient<ChatRunQuestionPost>().AddTransient<ChatRunQuestionRelay>();
        services.AddScoped<ChatRunFollowedTickets>().AddTransient<ChatRunBinder>(); // 2026-12-06-d153e
        services.AddTransient<Services.Investigations.InvestigationReturn>() // 2026-12-20-7534h
            .AddScoped<Services.Investigations.IInvestigationReplies, Services.Investigations.ConversationInvestigationReplies>();
        services.AddTransient<ChatRunFollower>();
        services.AddWorker<ChatRunBindingWatcher>();
        return services;
    }
}
