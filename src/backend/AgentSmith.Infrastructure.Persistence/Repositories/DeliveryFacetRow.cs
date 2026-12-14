namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-14-666cf: how many runs of the window share these columns — what the delivery chips count from. The
/// starter is the attempt row's actor, else its channel, else the run's trigger; a PoC run is one row of its own
/// (<see cref="RunId"/> set), because its starter is read from the PoC's records.
/// </summary>
public sealed record DeliveryFacetRow(
    string? RunId, string Pipeline, string Project, string Status, string? EndKind, bool IsFinished, string? Starter, int Count);
