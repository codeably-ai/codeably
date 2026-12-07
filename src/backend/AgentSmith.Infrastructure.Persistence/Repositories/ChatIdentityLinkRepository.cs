using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-06-d153a: the chat links over a scoped unit of work. A replace writes the account's one row — inserting when
/// there is none, and turning a concurrent insert back into the overwrite — and hands back the token id it replaced,
/// so the caller revokes that token.
/// </summary>
public sealed class ChatIdentityLinkRepository(IUnitOfWork unitOfWork, IUniqueViolationTranslator violations)
{
    public Task<ChatIdentityLink?> FindAsync(string platform, string chatUserId, CancellationToken ct) =>
        Rows(platform, chatUserId).AsNoTracking().FirstOrDefaultAsync(ct);

    /// <summary>2026-12-07-8c7f: whether a chat link names this personal token — what a chat act assertion stands for.</summary>
    public Task<bool> HoldsTokenAsync(string tokenId, CancellationToken ct) =>
        unitOfWork.Set<ChatIdentityLink>().AnyAsync(r => r.TokenId == tokenId, ct);

    /// <summary>Stores the link and returns the token id of the link it replaced, or null when there was none.</summary>
    public async Task<string?> ReplaceAsync(ChatIdentityLink row, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(row);
        row.Platform = row.Platform.ToLowerInvariant();
        if (await OverwriteAsync(row, ct) is { } replaced) return replaced;
        var entry = unitOfWork.Add(row);
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
            return null;
        }
        catch (Exception ex) when (violations.IsUniqueViolation(ex))
        {
            entry.State = EntityState.Detached;
            return await OverwriteAsync(row, ct);
        }
    }

    // Conditional on the token id read, so of two confirmations racing for one account each learns the token it
    // really replaced — none is overwritten unrevoked.
    private async Task<string?> OverwriteAsync(ChatIdentityLink row, CancellationToken ct)
    {
        while (await Rows(row.Platform, row.ChatUserId).AsNoTracking().FirstOrDefaultAsync(ct) is { } current)
        {
            var replaced = current.TokenId;
            var written = await Rows(row.Platform, row.ChatUserId).Where(r => r.TokenId == replaced).ExecuteUpdateAsync(s => s
                .SetProperty(r => r.Subject, row.Subject).SetProperty(r => r.TokenId, row.TokenId)
                .SetProperty(r => r.LinkedAt, row.LinkedAt).SetProperty(r => r.UpdatedAt, row.LinkedAt), ct);
            if (written == 1) return replaced;
        }
        return null;
    }

    private IQueryable<ChatIdentityLink> Rows(string platform, string chatUserId)
    {
        var key = platform.ToLowerInvariant();
        return unitOfWork.Set<ChatIdentityLink>().Where(r => r.Platform == key && r.ChatUserId == chatUserId);
    }
}
