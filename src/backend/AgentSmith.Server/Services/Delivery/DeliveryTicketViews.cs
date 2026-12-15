using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.Delivery;

/// <summary>
/// 2026-10-25-0099b: the span's tickets as the page lists them, newest activity first. The bucket is the ticket
/// list's, so a row says what the Tickets page it opens says; what was done is the newest attempt's specs and the
/// repositories it changed.
/// <para>2026-10-26-7000c: its cost and agent time add the ticket's spec derivations in the span; its attempts do not.</para>
/// <para>2026-12-14-666cf: a row carries its kind, its contributing runs, its time split and, for a PoC, the PoC's id;
/// a PoC row's title is its PoC's.</para>
/// </summary>
public sealed class DeliveryTicketViews
{
    public IReadOnlyList<DeliveryTicketView> Of(
        IReadOnlyList<DeliveryTicket> tickets, IReadOnlyDictionary<(string, string), string> buckets, DateTimeOffset now) =>
        [.. tickets.Select(t => View(t, buckets.GetValueOrDefault((t.Project, t.TicketId)), now))
            .OrderByDescending(v => v.LastActivityAt)];

    private static DeliveryTicketView View(DeliveryTicket ticket, string? bucket, DateTimeOffset now)
    {
        var last = ticket.Attempts.Select(a => a.LastAt(now)).Concat(ticket.Contributions.Select(c => c.LastAt(now))).Max();
        if (ticket.MergedAt is { } merged && merged > last) last = merged;
        var wallEnd = ticket.MergedAt ?? last;
        var newest = ticket.IsWorked ? ticket.Newest : null;
        var title = ticket.Attempts.Select(a => a.Row.TicketTitle).LastOrDefault(t => t is not null)
            ?? ticket.Contributions.Select(c => c.Title).LastOrDefault(t => t is not null);
        return new DeliveryTicketView(
            ticket.Project, ticket.TicketId, title, bucket, ticket.MergedAt, [.. ticket.Attempts.Select(Attempt)],
            newest?.SpecsDone ?? 0, newest?.SpecsTotal ?? 0, newest?.SpecTitles ?? [], newest?.Repos ?? [],
            ticket.AgentSeconds, Math.Max(0, (wallEnd - ticket.StartedAt).TotalSeconds), ticket.CostUsd, last,
            ticket.Kind, [.. ticket.Contributions.Select(Contribution)], ticket.Split, PocIdOf(ticket.TicketId));
    }

    private static long? PocIdOf(string key) =>
        key.StartsWith(DeliveryPocMap.KeyPrefix, StringComparison.Ordinal) && long.TryParse(key[DeliveryPocMap.KeyPrefix.Length..], out var id) ? id : null;

    private static DeliveryAttemptView Attempt(DeliveryAttempt a) => new(
        a.Row.RunId, a.Row.StartedAt, a.Row.FinishedAt, a.Seconds, a.Outcome, a.Cause, a.Rework, a.Row.CostUsd,
        a.SpecsDone, a.SpecsTotal, a.Row.Pipeline, a.Kind, a.StartedBy, a.TimeSplit);

    private static DeliveryContributionView Contribution(DeliveryContribution c) => new(
        c.RunId, c.Pipeline, c.Kind, c.StartedAt, c.FinishedAt, c.Seconds, c.CostUsd, c.StartedBy, c.TimeSplit);
}
