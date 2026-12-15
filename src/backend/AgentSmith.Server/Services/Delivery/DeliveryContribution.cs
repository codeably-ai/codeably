using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.Delivery;

/// <summary>
/// 2026-10-26-7000c: one spec derivation of a ticket in the window — what it cost and the agent seconds it counts.
/// Not an attempt: it has no outcome, cause or rework, and no bar on the timeline.
/// <para>2026-12-14-666cf: any run that contributes so — a spec derivation, or a PoC conversation's build turn (its
/// TicketId the PoC row's 'poc:&lt;id&gt;') — with who started it and where its time went.</para>
/// </summary>
public sealed record DeliveryContribution(
    string RunId,
    string Project,
    string TicketId,
    string Pipeline,
    decimal CostUsd,
    double Seconds,
    DateTimeOffset StartedAt,
    DateTimeOffset? FinishedAt,
    string StartedBy = "",
    DeliveryTimeSplitView? Split = null,
    string? Title = null)
{
    public string Kind => DeliveryKinds.ByPipeline.GetValueOrDefault(Pipeline, DeliveryKinds.Spec);

    public DeliveryTimeSplitView TimeSplit => Split ?? DeliveryTimeSplitView.Zero;

    /// <summary>When it last did something: its finish, or now while it has not finished.</summary>
    public DateTimeOffset LastAt(DateTimeOffset now) => FinishedAt ?? now;
}
