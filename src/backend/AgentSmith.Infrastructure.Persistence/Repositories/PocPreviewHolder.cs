namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>2026-12-07-77d3e: one preview holding a slot as the sleeper reads it — its state, last activity (UTC ticks; a wake
/// writes it when it starts) and its last preview run; 2026-12-21-20d2: read off its PoC's Previews row.</summary>
public sealed record PocPreviewHolder(long PocId, string State, long? ActiveAtTicks, string? PreviewRunId);
