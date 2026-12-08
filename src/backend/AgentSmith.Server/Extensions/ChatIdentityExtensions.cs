using AgentSmith.Server.Contracts;
using AgentSmith.Server.Services.ChatIdentity;
using AgentSmith.Server.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-06-d153a: chat accounts linked to a dashboard sign-in — the chat half beside the caller identity it resolves
/// like, the confirmation beside the access surface. The chat endpoints exist on every installation, and without a database, master key, token authority or dashboard
/// address every service here answers "no link" before it reaches a table.
/// </summary>
internal static class ChatIdentityExtensions
{
    internal static IServiceCollection AddChatIdentity(this IServiceCollection services)
    {
        services.AddSingleton<ChatLinkAvailability>().AddSingleton<ChatLinkCodeMint>().AddSingleton<ChatLinkReplies>();
        services.AddSingleton<ChatLinkConfirmationCodes>().AddSingleton<ChatLinkCodes>(); // 8c7f: the six-digit code
        // The authentication registers it only with an authority; without one a chat account resolves to nobody
        // before the principal is built, but the graph still has to resolve.
        services.TryAddSingleton<PersonalTokenPrincipal>();
        services.AddSingleton<IChatPrincipals, ChatPrincipals>();
        services.AddScoped<IChatLinkOffer, ChatLinkOffer>(); // scoped: it replies through the scoped PlatformAdapters
        services.AddSingleton<ChatActAssertionIssuer>(); // 2026-12-06-d153b: the bearer of chat's own tool calls
        return services;
    }

    /// <summary>The link page's half and — 2026-12-07-8c7f — the chat account's completion, beside the personal tokens
    /// they issue through.</summary>
    internal static IServiceCollection AddChatLinkConfirmation(this IServiceCollection services) =>
        services.AddSingleton<ChatLinkStore>().AddSingleton<ChatLinkConfirmation>().AddSingleton<ChatLinkCompletion>();
}
