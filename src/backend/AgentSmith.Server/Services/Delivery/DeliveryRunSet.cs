namespace AgentSmith.Server.Services.Delivery;

/// <summary>
/// 2026-12-14-666cf: the window's runs as read — the attempts (code, poc-deploy, poc-publish) and the contributing runs
/// (spec-derive, poc-build) — and whether a read hit its ceiling.
/// </summary>
public sealed record DeliveryRunSet(
    IReadOnlyList<DeliveryAttempt> Attempts, IReadOnlyList<DeliveryContribution> Contributions, bool Truncated);
