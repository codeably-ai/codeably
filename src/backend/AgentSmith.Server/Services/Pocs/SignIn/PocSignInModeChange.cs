using System.Security.Claims;
using AgentSmith.Application.Services.Pocs.Audience;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.Acts;
using AgentSmith.Server.Services.Pocs.Import;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.Pocs.SignIn;

/// <summary>
/// 2026-12-20-7534a: a PoC's makers choose tenant or named; public — and leaving it — is pocs.admin's. Public is a render
/// value (the guard lets everyone through and the app is told nobody signs in), so a change to or from it queues poc-apply;
/// tenant and named are decided at each sign-in and need no render. A PoC that cannot be applied now keeps the mode and
/// the answer says why no run was queued. 2026-12-20-7534e: a PoC showing a technical connection's data stays named.
/// </summary>
internal sealed class PocSignInModeChange(
    PocRepository pocs, PocActAccess access, PocActLauncher launcher, IPocConnectionFrames connections)
{
    public async Task<(PocSignInModeAnswer? Answer, PocRefusal? Refusal)> SetAsync(
        ClaimsPrincipal user, long pocId, string? mode, CancellationToken ct)
    {
        if (await pocs.FindAsync(pocId, ct) is not { } poc || !access.MayAct(user, poc)) return (null, PocRefusal.NotFound);
        if (!PocSignInModes.IsMode(mode))
            return (null, PocRefusal.BadRequest($"'{mode}' is no sign-in mode ({string.Join(", ", PocSignInModes.All)})."));
        var crossesPublic = (mode == PocSignInModes.Public) != (poc.SignInMode == PocSignInModes.Public);
        if (crossesPublic && !access.IsAdmin(user))
            return (null, new PocRefusal(StatusCodes.Status403Forbidden, "Only pocs.admin makes a PoC public or ends it being public."));
        if (mode == poc.SignInMode) return (new PocSignInModeAnswer(poc.Id, mode!, null, null), null);
        if (PocAudienceRule.FrameRefusal(poc.Title, mode!, 0, await connections.TechnicalAsync(poc.Id, ct)) is { } outside)
            return (null, PocRefusal.Conflict(outside)); // 2026-12-20-7534e: a technical connection's data keeps a PoC named
        await pocs.SetSignInModeAsync(poc.Id, mode!, ct);
        if (!crossesPublic) return (new PocSignInModeAnswer(poc.Id, mode!, null, null), null);
        var (run, refused) = await launcher.LaunchAsync(poc, PocActKinds.Apply, new Acts.PocActRequest(), SpecDialogOwnership.PrincipalOf(user), ct);
        return (new PocSignInModeAnswer(poc.Id, mode!, run?.RunId, refused?.Reason), null);
    }
}
