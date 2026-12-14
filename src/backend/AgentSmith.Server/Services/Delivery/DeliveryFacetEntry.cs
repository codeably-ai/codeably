namespace AgentSmith.Server.Services.Delivery;

/// <summary>
/// 2026-12-14-666cf: runs of one kind, project, outcome and starter, and how many. A PoC run has no project (no PoC
/// project is a chip), a contributing run no outcome.
/// </summary>
public sealed record DeliveryFacetEntry(string Kind, string? Project, string? Outcome, string Starter, int Count);
