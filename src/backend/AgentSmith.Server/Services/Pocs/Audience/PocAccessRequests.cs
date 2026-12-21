using System.Security.Claims;
using AgentSmith.Application.Services.Pocs.Audience;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Pocs.Import;
using AgentSmith.Server.Services.Pocs.SignIn;

namespace AgentSmith.Server.Services.Pocs.Audience;

/// <summary>
/// 2026-12-20-7534e: Request access. A refused person's request is taken only for a named PoC whose admission refuses them,
/// one open per person; every other case — no such PoC, another mode, already admitted, already asked — gets the same
/// answer, so the route tells nobody what a PoC is or who sees it. A maker accepts (inside the frames: the person becomes a
/// viewer) or declines it on the Audience panel.
/// </summary>
internal sealed class PocAccessRequests(
    PocRepository pocs, PocAccessRequestRepository requests, PocViewerRepository viewers, IPocSignInAdmission admission,
    PocSignInPerson people, PocAudienceMakers makers, PocAudienceLoader loader, PocAudienceReader reader, TimeProvider clock)
{
    /// <summary>Takes the request when it is one; true when it was stored (the caller's answer never says).</summary>
    public async Task<bool> AskAsync(ClaimsPrincipal user, PocAccessAsk? ask, CancellationToken ct)
    {
        if (ask?.Poc is not { } pocId || await pocs.FindAsync(pocId, ct) is not { LiveName: not null } poc) return false;
        if (poc.SignInMode != PocSignInModes.Named) return false;
        var viewer = people.Of(poc.Id, user);
        if (await admission.RefusalAsync(viewer, ct) is null) return false;
        return await requests.AddOpenAsync(new PocAccessRequest
        {
            PocId = poc.Id, Principal = viewer.Principal, Name = PocAudienceText.Fitted(viewer.Name),
            Email = viewer.Email is { } e ? PocAudienceText.Fitted(e) : null, AtTicks = clock.GetUtcNow().UtcTicks,
        }, ct);
    }

    public async Task<(PocAudienceView?, PocRefusal?)> AcceptAsync(ClaimsPrincipal user, long pocId, long requestId, CancellationToken ct)
    {
        if (await makers.PocOfAsync(user, pocId, ct) is not { } poc || await requests.FindOpenAsync(poc.Id, requestId, ct) is not { } asked)
            return (null, PocRefusal.NotFound);
        var snapshot = await loader.LoadAsync(poc, ct);
        var listed = snapshot.Viewers.Any(v => v.Principal == asked.Principal);
        if (!listed && PocAudienceRule.FrameRefusal(poc.Title, poc.SignInMode, snapshot.Audience.Members.Count + 1, snapshot.Frames) is { } outside)
            return (null, PocRefusal.Conflict(outside));
        if (!listed && !await viewers.AddAsync(new PocViewer
            {
                PocId = poc.Id, Principal = asked.Principal, Email = asked.Email, Name = asked.Name,
                AddedBy = PocAudienceActor.Of(user), AddedAtTicks = clock.GetUtcNow().UtcTicks,
            }, ct))
            return (null, PocRefusal.Conflict($"'{poc.Title}' already lists {asked.Email} for someone else; remove that viewer first."));
        await requests.SettleAsync(asked.Id, PocAccessRequestStates.Accepted, ct);
        return (await reader.ReadAsync(poc, ct), null);
    }

    public async Task<(PocAudienceView?, PocRefusal?)> DeclineAsync(ClaimsPrincipal user, long pocId, long requestId, CancellationToken ct)
    {
        if (await makers.PocOfAsync(user, pocId, ct) is not { } poc || await requests.FindOpenAsync(poc.Id, requestId, ct) is not { } asked)
            return (null, PocRefusal.NotFound);
        await requests.SettleAsync(asked.Id, PocAccessRequestStates.Declined, ct);
        return (await reader.ReadAsync(poc, ct), null);
    }
}
