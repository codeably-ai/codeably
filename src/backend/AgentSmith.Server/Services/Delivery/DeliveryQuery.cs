using System.Security.Claims;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.Delivery;

/// <summary>
/// 2026-12-14-666cf: one Delivery read — the window, the caller's runs.read scope (what the chips count over) and that
/// scope narrowed by the project chips chosen (what the rows are read from), the project chips offered, the filter
/// and the caller, whose PoCs the PoC rows are.
/// </summary>
public sealed record DeliveryQuery(
    DeliveryWindow Window,
    ProjectScope CallerScope,
    ProjectScope Scope,
    IReadOnlyList<string> Chips,
    DeliveryFilter Filter,
    ClaimsPrincipal User)
{
    /// <summary>A project selection leaves the PoC rows out: a PoC project is never a chip.</summary>
    public bool ReadsPocs => Filter.Projects.Count == 0;
}
