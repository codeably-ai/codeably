using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Models;
using AgentSmith.Server.Security;

namespace AgentSmith.Server.Services.ChatIdentity;

/// <summary>
/// 2026-12-06-d153a: a chat account to its person. The link names a personal token by id; the token's stored record
/// is read on every call and its principal built as the token handler builds it — so the person holds exactly what a
/// request with that token would, at its scope (assist since 2026-12-07-a771a), and a revoked, expired or retired-key
/// token resolves to nobody.
/// </summary>
internal sealed class ChatPrincipals(
    ChatLinkAvailability availability, IServiceScopeFactory scopes, IPersonalTokenStore tokens,
    PersonalTokenPrincipal principals, TimeProvider clock) : IChatPrincipals
{
    public async Task<ChatPrincipal> OfAsync(string platform, string chatUserId, CancellationToken ct)
    {
        if (!availability.CanResolve || string.IsNullOrWhiteSpace(chatUserId)) return ChatPrincipal.Unlinked;
        using var scope = scopes.CreateScope();
        var link = await scope.ServiceProvider.GetRequiredService<ChatIdentityLinkRepository>()
            .FindAsync(platform, chatUserId, ct);
        if (link is null) return ChatPrincipal.Unlinked;
        var record = await tokens.FindAsync(link.TokenId, ct);
        return record is not null && record.IsLiveAt(clock.GetUtcNow())
            ? ChatPrincipal.Linked(principals.Build(record))
            : ChatPrincipal.Ended;
    }
}
