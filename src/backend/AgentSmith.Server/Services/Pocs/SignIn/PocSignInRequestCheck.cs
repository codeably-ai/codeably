using System.Text.RegularExpressions;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Persistence.Configurations;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Services.Pocs.Import;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Pocs.SignIn;

/// <summary>
/// 2026-12-20-7534a: what a code request must carry before anyone is asked about — the guard's state (base64url, at most the
/// stored column's width) and a return on the PoC's own host, which needs the host its target's domain_pattern gives it.
/// </summary>
internal sealed partial class PocSignInRequestCheck(TicketProjects projects, PocSignInReturns returns)
{
    public (string? Host, string? Path, PocRefusal? Refusal) Check(Poc poc, PocSignInCodeRequest request)
    {
        ArgumentNullException.ThrowIfNull(poc);
        ArgumentNullException.ThrowIfNull(request);
        if (request.State is not { } state || !StateShape().IsMatch(state) || state.Length > PocSignInCodeConfiguration.StateLength)
            return (null, null, PocRefusal.BadRequest("The sign-in carries no valid state from the PoC; open the PoC again."));
        var target = projects.Config().Pocs.Targets.FirstOrDefault(t => string.Equals(t.Name, poc.Target, StringComparison.OrdinalIgnoreCase));
        if (target?.HostOf(poc.Address) is not { } host)
            return (null, null, PocRefusal.Conflict($"'{poc.Title}' has no address: its target names no domain_pattern."));
        return returns.PathOn(host, request.Return) is { } path
            ? (host, path, null)
            : (null, null, PocRefusal.BadRequest("The sign-in may only return to a page of the PoC itself."));
    }

    [GeneratedRegex("^[A-Za-z0-9_-]{16,}$")]
    private static partial Regex StateShape();
}
