using AgentSmith.Contracts.Models;

namespace AgentSmith.Application.Services.Scans.Probes;

/// <summary>2026-12-10-0e50c: what became of one probe request — the exchange it recorded, or why it was not sent.</summary>
public sealed record ApiProbeOutcome(HttpProbeResult? Result, string? Refusal)
{
    public static ApiProbeOutcome Refused(string reason) => new(null, reason);

    public bool Sent => Result is not null;
}
