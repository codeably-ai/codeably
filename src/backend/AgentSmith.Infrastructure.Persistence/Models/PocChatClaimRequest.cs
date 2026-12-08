namespace AgentSmith.Infrastructure.Persistence.Models;

/// <summary>2026-12-07-77d3f: a claim asked for — the conversation, the sender, now and the idle cutoff (UTC ticks), and
/// how old an unclaimed queued run may be before it no longer counts as live.</summary>
public sealed record PocChatClaimRequest(string SessionId, string Principal, long NowTicks, long CutoffTicks, TimeSpan StaleAfter);
