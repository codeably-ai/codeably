using System.Security.Claims;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.Pocs.Chat;

/// <summary>
/// 2026-12-10-8f86: the caller's own open PoC conversations that have no PoC yet, newest first, read from the conversation
/// store the workspace writes. A conversation in which the person has written nothing has nothing to resume and is left out.
/// </summary>
internal sealed class PocOpenChats(PocChatSessionRepository sessions)
{
    public async Task<IReadOnlyList<PocOpenChat>> ListAsync(ClaimsPrincipal user, CancellationToken ct)
    {
        var open = await sessions.OpenUnshapedOfAsync(DispatcherDefaults.PlatformDashboard, SpecDialogOwnership.PrincipalOf(user), ct);
        return [.. open
            .Select(s => (s.ThreadId, s.CreatedAt, First: SpecDialogConversationTitle.Of(SpecDialogSessionMapper.ReadTranscript(s.TranscriptJson))))
            .Where(s => s.First is not null)
            .Select(s => new PocOpenChat(s.ThreadId, s.First!, s.CreatedAt))];
    }
}
