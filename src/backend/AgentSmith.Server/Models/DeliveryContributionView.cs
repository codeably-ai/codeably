namespace AgentSmith.Server.Models;

/// <summary>
/// 2026-12-14-666cf: a run that adds to a row's cost, agent time and time split without being an attempt — a spec
/// derivation of a ticket, a build turn of a PoC conversation. It has no outcome, cause or rework.
/// </summary>
public sealed record DeliveryContributionView(
    string RunId,
    string Pipeline,
    string Kind,
    DateTimeOffset StartedAt,
    DateTimeOffset? FinishedAt,
    double Seconds,
    decimal CostUsd,
    string StartedBy,
    DeliveryTimeSplitView Split);
