using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-06-d153a: the channel lines sent. Recording one is the question "is this the first?": the insert that
/// lands says yes, an existing row or a concurrent insert from another replica says no.
/// </summary>
public sealed class ChatLinkNoticeRepository(IUnitOfWork unitOfWork, IUniqueViolationTranslator violations)
{
    /// <summary>Records the line for this account; true only for the first record.</summary>
    public async Task<bool> RecordFirstAsync(string platform, string chatUserId, DateTimeOffset at, CancellationToken ct)
    {
        var key = platform.ToLowerInvariant();
        if (await unitOfWork.Set<ChatLinkNotice>().AnyAsync(r => r.Platform == key && r.ChatUserId == chatUserId, ct))
            return false;
        var entry = unitOfWork.Add(new ChatLinkNotice { Platform = key, ChatUserId = chatUserId, SentAt = at });
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
            return true;
        }
        catch (Exception ex) when (violations.IsUniqueViolation(ex))
        {
            entry.State = EntityState.Detached;
            return false;
        }
    }
}
