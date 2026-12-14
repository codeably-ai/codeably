namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-14-666cf: a record that names a run of a PoC — a revision (its importer as <see cref="Actor"/>, no act) or
/// an audit entry (who acted, and the act).
/// </summary>
public sealed record DeliveryPocRunLink(long PocId, string RunId, string Actor, string? Act);
