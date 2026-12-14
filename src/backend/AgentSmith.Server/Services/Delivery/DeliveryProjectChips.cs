using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Server.Services.Delivery;

/// <summary>
/// 2026-12-14-666cf: the project chips — the projects the caller may read, in name order, less the PoC projects
/// (a poc- project a Poc row names): one per maker would flood the chips, and a PoC is reached through Kind = poc.
/// </summary>
public sealed class DeliveryProjectChips(IPocProjects pocProjects)
{
    public async Task<IReadOnlyList<string>> OfAsync(IEnumerable<string> readable, CancellationToken ct)
    {
        var chips = new List<string>();
        foreach (var project in readable.Order(ConfigNames.Comparer))
            if (!await pocProjects.IsAsync(project, ct)) chips.Add(project);
        return chips;
    }
}
