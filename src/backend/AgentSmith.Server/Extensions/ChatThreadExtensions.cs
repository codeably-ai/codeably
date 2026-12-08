using AgentSmith.Server.Contracts;
using AgentSmith.Server.Services.ChatThreads;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-06-d153b: chat threads as windows onto Work it out conversations, beside the chat identity they act as. The
/// tool calls are the MCP host's where the dashboard API runs (AddMcpHost); without it the window says so.
/// 2026-12-06-d153d: the front desk beside them, on the same person, opener and links.
/// </summary>
internal static class ChatThreadExtensions
{
    internal static IServiceCollection AddChatThreads(this IServiceCollection services)
    {
        services.TryAddSingleton<IChatToolCalls, NoChatToolCalls>();
        services.AddSingleton<ChatConversationCalls>().AddSingleton<ChatThreadLinks>().AddSingleton<ChatThreadReplies>()
            .AddSingleton<ChatConversationAddress>();
        services.AddSingleton<ChatThreadMirror>().AddSingleton<IChatThreadMirror>(sp => sp.GetRequiredService<ChatThreadMirror>());
        services.AddSingleton<IChatThreadCards, ChatThreadCards>();
        services.TryAddSingleton<IChatBusyMarks, RedisChatBusyMarks>(); // 2026-12-08-c513a
        services.AddSingleton<ChatBusy>();
        // Scoped: the person is offered the link through the scoped chat replies.
        services.AddScoped<ChatThreadPerson>().AddScoped<ChatTicketCheck>().AddScoped<ChatConversationOpener>().AddScoped<ChatThreadInbound>()
            .AddScoped<ChatConversationEnding>() // 2026-12-08-8126b
            .AddScoped<IChatThreadWindow, ChatThreadWindow>()
            .AddScoped<IChatRunQuestionClicks, Services.ChatRuns.ChatRunQuestionClicks>(); // 2026-12-06-d153e
        return services.AddChatFrontDesk(); // 2026-12-06-d153d: a message outside a linked thread
    }
}
