using System.Security.Claims;
using AgentSmith.Application.Services.Pocs.Audience;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Pocs.Import;

namespace AgentSmith.Server.Services.Pocs.Audience;

/// <summary>
/// 2026-12-20-7534e: a maker changes who views a PoC — a database write, no run. Each route is its makers' (or pocs.admin's;
/// anyone else, a viewer included, gets the empty 404, so nobody adds themselves). A viewer is a person picked from the
/// candidates or a typed email, and only inside the technical connections' frames; the answer is the panel as it now stands.
/// </summary>
internal sealed class PocAudienceChanges(
    PocAudienceMakers makers, PocViewerRepository viewers, PocAudienceLoader loader, PocViewerCandidates candidates,
    PocAudienceReader reader, TimeProvider clock)
{
    public async Task<(PocAudienceView?, PocRefusal?)> ReadAsync(ClaimsPrincipal user, long pocId, CancellationToken ct) =>
        await makers.PocOfAsync(user, pocId, ct) is { } poc ? (await reader.ReadAsync(poc, ct), null) : (null, PocRefusal.NotFound);

    public async Task<IReadOnlyList<PocViewerCandidate>?> CandidatesAsync(ClaimsPrincipal user, long pocId, CancellationToken ct) =>
        await makers.PocOfAsync(user, pocId, ct) is { } poc ? await candidates.ListAsync(poc, await viewers.ListAsync(poc.Id, ct), ct) : null;

    public async Task<(PocAudienceView?, PocRefusal?)> AddAsync(ClaimsPrincipal user, long pocId, PocViewerRequest? request, CancellationToken ct)
    {
        if (await makers.PocOfAsync(user, pocId, ct) is not { } poc) return (null, PocRefusal.NotFound);
        var snapshot = await loader.LoadAsync(poc, ct);
        var (row, bad) = await RowAsync(poc, snapshot.Viewers, request, user, ct);
        if (row is null) return (null, bad);
        if (PocAudienceRule.FrameRefusal(poc.Title, poc.SignInMode, snapshot.Audience.Members.Count + 1, snapshot.Frames) is { } outside)
            return (null, PocRefusal.Conflict(outside));
        if (!await viewers.AddAsync(row, ct)) return (null, PocRefusal.Conflict($"'{poc.Title}' already lists {row.Name}."));
        return (await reader.ReadAsync(poc, ct), null);
    }

    public async Task<(PocAudienceView?, PocRefusal?)> RemoveAsync(ClaimsPrincipal user, long pocId, long viewerId, CancellationToken ct)
    {
        if (await makers.PocOfAsync(user, pocId, ct) is not { } poc) return (null, PocRefusal.NotFound);
        return await viewers.RemoveAsync(poc.Id, viewerId, ct) is null ? (null, PocRefusal.NotFound) : (await reader.ReadAsync(poc, ct), null);
    }

    private async Task<(PocViewer?, PocRefusal?)> RowAsync(
        Poc poc, IReadOnlyList<PocViewer> listed, PocViewerRequest? request, ClaimsPrincipal user, CancellationToken ct)
    {
        var by = PocAudienceActor.Of(user);
        var now = clock.GetUtcNow().UtcTicks;
        if (PocViewerEmail.Normalized(request?.Email) is { } email && string.IsNullOrWhiteSpace(request?.Subject))
            return (new PocViewer { PocId = poc.Id, Email = email, Name = email, AddedBy = by, AddedAtTicks = now }, null);
        if (!string.IsNullOrWhiteSpace(request?.Email) || string.IsNullOrWhiteSpace(request?.Subject))
            return (null, PocRefusal.BadRequest("Name one viewer: pick a person, or type one email address (name@domain)."));
        var person = (await candidates.ListAsync(poc, listed, ct)).FirstOrDefault(c => c.Subject == request.Subject);
        if (person is null)
            return (null, PocRefusal.BadRequest($"'{request.Subject}' is nobody to list here: pick a person who has signed in once and "
                + "is not a maker or a viewer of this PoC yet, or type their email."));
        return (new PocViewer { PocId = poc.Id, Principal = person.Subject, Name = person.Name, AddedBy = by, AddedAtTicks = now }, null);
    }
}
