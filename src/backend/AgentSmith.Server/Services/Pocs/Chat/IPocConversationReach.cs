using System.Security.Claims;

namespace AgentSmith.Server.Services.Pocs.Chat;

/// <summary>
/// 2026-12-07-77d3f: who reaches a PoC conversation — the PoC access rule, never the conversation rule. After the code review
/// of PR #1132 every check that lets a caller watch, write, upload into or delete from a conversation asks this for a PoC
/// one (SpecDialogOwnership, SpecDialogConversationResolver, the upload deletion routes): a shaped one's makers holding
/// pocs.write and pocs.admin (PocActAccess.MayAct), an unshaped one's opener.
/// </summary>
public interface IPocConversationReach
{
    Task<bool> MayReachAsync(ClaimsPrincipal? user, string openerId, long? pocId, CancellationToken ct);
}
