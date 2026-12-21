using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>2026-12-07-77d3e: one preview holding a slot as the sleeper reads it — its state, last activity (UTC ticks; a wake
/// writes it when it starts) and its last preview run; 2026-12-21-20d2: read off its PoC's Previews row. 2026-12-20-7534j: the
/// row itself, and a PoC's (<see cref="PocId"/>) or a ticket branch's of <see cref="Project"/>.</summary>
public sealed record PocPreviewHolder(PreviewId Id, long? PocId, string? Project, string State, long? ActiveAtTicks, string? PreviewRunId);
