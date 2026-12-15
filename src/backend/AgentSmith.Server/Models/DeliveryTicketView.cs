namespace AgentSmith.Server.Models;

/// <summary>
/// 2026-10-25-0099b: one ticket worked in the period, with its attempts oldest first. 2026-12-14-666cf: or one PoC.
/// </summary>
/// <param name="Bucket">The bucket the ticket list shows it in; null when the list did not reach it.</param>
/// <param name="SpecTitles">The newest attempt's spec goals, in order.</param>
/// <param name="Repos">The repositories the newest attempt changed.</param>
/// <param name="WallSeconds">From the first run's start to the merge, else to the last activity.</param>
/// <param name="Kind">2026-12-14-666cf: code, spec (a ticket with spec derivations only) or poc.</param>
/// <param name="Contributing">2026-12-14-666cf: its runs that are not attempts, oldest first.</param>
/// <param name="Split">2026-12-14-666cf: where its runs' time went.</param>
/// <param name="PocId">2026-12-14-666cf: the PoC a poc row is; its TicketId is 'poc:&lt;id&gt;'.</param>
public sealed record DeliveryTicketView(
    string Project,
    string TicketId,
    string? Title,
    string? Bucket,
    DateTimeOffset? MergedAt,
    IReadOnlyList<DeliveryAttemptView> Attempts,
    int SpecsDone,
    int SpecsTotal,
    IReadOnlyList<string> SpecTitles,
    IReadOnlyList<string> Repos,
    double AgentSeconds,
    double WallSeconds,
    decimal CostUsd,
    DateTimeOffset LastActivityAt,
    string Kind,
    IReadOnlyList<DeliveryContributionView> Contributing,
    DeliveryTimeSplitView Split,
    long? PocId);
