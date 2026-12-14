using System.Security.Claims;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Pocs;

/// <summary>
/// 2026-12-01-9351b: which PoCs a caller sees — pocs.admin or an unenforced installation every PoC, an installation-wide
/// reader (runs.read globally) the PoCs of the projects it sees, everyone else exactly the PoCs they own or co-make,
/// never by a binding. 2026-12-14-666cf: extracted from PocListReader, so the Delivery page's PoC rows follow the same rule.
/// </summary>
internal sealed class PocVisibility(CallerProjectScope scopes, ProjectAccess access, PocRepository pocs, PocActAccess acts)
{
    private static readonly string[] Read = [Permissions.RunsRead];

    public async Task<IReadOnlyList<Poc>> RowsAsync(ClaimsPrincipal user, AgentSmithConfig config, CancellationToken ct) =>
        acts.IsAdmin(user) ? await pocs.ListAsync(Infrastructure.Persistence.Contracts.ProjectScope.Everything, ct)
        : access.HoldsEverywhere(user, Read) ? await pocs.ListAsync(scopes.For(user, Permissions.RunsRead, config.Projects.Keys), ct)
        : await pocs.ListOfMakerAsync(SpecDialogOwnership.PrincipalOf(user), ct);
}
