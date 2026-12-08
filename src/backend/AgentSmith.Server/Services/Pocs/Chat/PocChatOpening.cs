using System.Security.Claims;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.Import;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Pocs.Chat;

/// <summary>
/// 2026-12-07-77d3f: opens PoC conversations. A new one provisions the caller's poc- project (as an import does) and opens a
/// conversation of origin poc there, with no PoC until shape_poc. A PoC's own one is returned while it is open, and opened
/// and bound otherwise — for its owner, co-makers and pocs.admin only.
/// </summary>
internal sealed class PocChatOpening(
    TicketProjects projects, PocProjectProvisioner provisioner, SpecDialogConversationResolver conversations,
    PocRepository pocs, PocActAccess access, PocChatSessionRepository sessions)
{
    public async Task<(PocChatAnswer? Answer, PocRefusal? Refusal)> OpenNewAsync(ClaimsPrincipal user, string? target, CancellationToken ct)
    {
        var config = projects.Config().Pocs;
        var (chosen, noTarget) = PocTargetChoice.Of(config, target);
        if (chosen is null) return (null, PocRefusal.BadRequest(noTarget!));
        var provisioned = await provisioner.EnsureAsync(user, config, chosen, ct);
        if (provisioned.Project is not { } project) return (null, PocRefusal.Conflict(provisioned.Refusal!));
        return await OpenAsync(user, project, null, ct);
    }

    public async Task<(PocChatAnswer? Answer, PocRefusal? Refusal)> OpenOfPocAsync(ClaimsPrincipal user, long pocId, CancellationToken ct)
    {
        if (await pocs.FindAsync(pocId, ct) is not { } poc) return (null, PocRefusal.NotFound);
        if (!access.MayAct(user, poc)) return (null, new PocRefusal(StatusCodes.Status403Forbidden, $"Only the makers of '{poc.Name}' write in its conversation."));
        if (await sessions.OpenOfPocAsync(pocId, ct) is { } open) return (Answer(open), null);
        return await OpenAsync(user, poc.Project, pocId, ct);
    }

    private async Task<(PocChatAnswer?, PocRefusal?)> OpenAsync(ClaimsPrincipal user, string project, long? pocId, CancellationToken ct)
    {
        var dialogId = $"poc-chat-{Guid.NewGuid():N}";
        var opened = await conversations.ResolveOrOpenAsync(dialogId, project, SpecDialogOwnership.PrincipalOf(user), ct, null, SpecDialogOrigin.Poc);
        if (opened.SessionId is not { } sessionId) return (null, PocRefusal.Conflict($"No conversation could be opened in '{project}'."));
        if (pocId is { } id) await sessions.BindAsync(sessionId, id, ct);
        return (new PocChatAnswer(dialogId, sessionId, project, pocId), null);
    }

    private static PocChatAnswer Answer(SpecDialogSession open) => new(open.ThreadId, open.SessionId, open.Project, open.PocId);
}
