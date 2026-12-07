using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.ChatIdentity;

/// <summary>
/// 2026-12-06-d153a: stores a confirmed link. A chat account has one link: a new one replaces the earlier and revokes
/// the earlier link's token, so no token stands for an account nobody links to any more.
/// </summary>
internal sealed class ChatLinkStore(IServiceScopeFactory scopes, IPersonalTokenStore tokens, TimeProvider clock)
{
    public async Task StoreAsync(ChatLinkView link, string subject, string tokenId, string by, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(link);
        var now = clock.GetUtcNow();
        string? replaced;
        try
        {
            replaced = await ReplaceAsync(new ChatIdentityLink
            {
                Platform = link.Platform, ChatUserId = link.ChatUserId, Subject = subject, TokenId = tokenId, LinkedAt = now,
            }, ct);
        }
        catch
        {
            await tokens.RevokeAsync(tokenId, by, now, CancellationToken.None); // no link names it: it stands for nobody
            throw;
        }
        if (replaced is not null && replaced != tokenId) await tokens.RevokeAsync(replaced, by, now, ct);
    }

    private async Task<string?> ReplaceAsync(ChatIdentityLink row, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ChatIdentityLinkRepository>().ReplaceAsync(row, ct);
    }
}
