using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>2026-12-07-77d3f: what shape_poc writes on a PoC's row — its state (a new PoC becomes a draft), where it keeps
/// its data and its plain variables (the sign-in one among them).</summary>
public sealed class PocDraftRepository(IUnitOfWork unitOfWork)
{
    public Task ShapeAsync(long pocId, string state, string databaseKind, string? plainVariablesJson, CancellationToken ct) =>
        unitOfWork.Set<Poc>().Where(p => p.Id == pocId).ExecuteUpdateAsync(set => set
            .SetProperty(p => p.State, state).SetProperty(p => p.DatabaseKind, databaseKind)
            .SetProperty(p => p.PlainVariablesJson, plainVariablesJson), ct);
}
