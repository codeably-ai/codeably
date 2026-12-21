using System.Security.Claims;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;

namespace AgentSmith.Server.Services.Pocs.Audience;

/// <summary>2026-12-20-7534e: the PoC whose audience the caller may change — one they make holding pocs.write, or any for
/// pocs.admin (PocActAccess.MayAct); null otherwise, which the routes answer with the empty 404.</summary>
internal sealed class PocAudienceMakers(PocRepository pocs, PocActAccess access)
{
    public async Task<Poc?> PocOfAsync(ClaimsPrincipal user, long pocId, CancellationToken ct) =>
        await pocs.FindAsync(pocId, ct) is { } poc && access.MayAct(user, poc) ? poc : null;
}
