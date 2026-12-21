using System.Security.Claims;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;

namespace AgentSmith.Server.Services.Connections;

/// <summary>
/// 2026-12-20-7534b: a PoC's connections — a child table of the PoC, read and replaced by whoever acts on the PoC
/// (<see cref="PocActAccess.MayAct"/>; a global reader who reaches it is refused), under <see cref="ConnectionOwnerRule"/>.
/// A database write with who gave each connection and when; no run, like a PoC's co-makers.
/// </summary>
internal sealed class PocConnectionAssignment(
    PocRepository pocs, PocActAccess access, PocConnectionRepository rows, ConnectionChoices choices, IConnectionGrants grants,
    IConfigStore store, TimeProvider clock)
{
    private const string NotActing = "Only the PoC's makers, holding the PoC maker grant, or a PoC admin give it connections.";

    public async Task<ConnectionAnswer> ReadAsync(ClaimsPrincipal user, long pocId, CancellationToken ct)
    {
        if (await pocs.FindAsync(pocId, ct) is not { } poc) return ConnectionAnswer.NotFound;
        if (!access.MayAct(user, poc)) return ConnectionAnswer.Refused(StatusCodes.Status403Forbidden, NotActing);
        return ConnectionAnswer.Ok(choices.List(user, await rows.AssignedAsync(pocId, ct)));
    }

    public async Task<ConnectionAnswer> ReplaceAsync(ClaimsPrincipal user, long pocId, IReadOnlyList<string> connections, CancellationToken ct)
    {
        if (await pocs.FindAsync(pocId, ct) is not { } poc) return ConnectionAnswer.NotFound;
        if (!access.MayAct(user, poc)) return ConnectionAnswer.Refused(StatusCodes.Status403Forbidden, NotActing);
        var catalog = store.GetMcpServers();
        var unknown = connections.Where(n => !catalog.Any(c => ConfigNames.AreSame(c.Id, n))).ToList();
        if (unknown.Count > 0)
            return ConnectionAnswer.Refused(StatusCodes.Status400BadRequest, $"No connection is named {string.Join(", ", unknown.Select(n => $"'{n}'"))}.");
        var grant = grants.Of(user);
        if (ConnectionOwnerRule.Refusal(catalog, grant.Principal, grant.MayWrite, await rows.AssignedAsync(pocId, ct), connections) is { } refused)
            return ConnectionAnswer.Refused(StatusCodes.Status403Forbidden, refused);
        var names = connections.Select(n => catalog.First(c => ConfigNames.AreSame(c.Id, n)).Id).Distinct(ConfigNames.Comparer).ToList();
        await rows.ReplaceAsync(pocId, names, ConnectionGrants.OwnerOf(user).Name, clock.GetUtcNow().UtcTicks, ct);
        return await ReadAsync(user, pocId, ct);
    }
}
