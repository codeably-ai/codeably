using AgentSmith.Contracts.Events;

namespace AgentSmith.Application.Services.Polling;

/// <summary>One skip a polled ticket took in a cycle: why, and the detail the event carries.</summary>
internal sealed record TicketSkip(TicketSkipReason Reason, string Detail);

/// <summary>
/// 2026-12-07-b471a: what each candidate looked like in the last completed poll cycle — its skip
/// signature and its poll-claimable line — so a poller publishes and logs a ticket's outcome when it
/// changes, not every cycle. Only the last completed cycle's tickets are kept, so the memory is bounded
/// by the candidate count; a cycle that never ends leaves the previous one in place. One poller never
/// runs two cycles at once, so nothing here is locked.
/// </summary>
internal sealed class PollOutcomeMemory
{
    private Dictionary<string, Entry> _last = new(StringComparer.Ordinal);
    private Dictionary<string, Entry> _cycle = new(StringComparer.Ordinal);

    public void BeginCycle() => _cycle = new(StringComparer.Ordinal);

    public void EndCycle() => _last = _cycle;

    /// <summary>Records the ticket's claimable line; true when the last cycle saw the same line.</summary>
    public bool ClaimableUnchanged(string ticketId, string line)
    {
        Current(ticketId).Claimable = line;
        return _last.TryGetValue(ticketId, out var last) && last.Claimable == line;
    }

    /// <summary>Records the ticket's skips; true when it took skips and the last cycle saw the same ones.</summary>
    public bool SkipsUnchanged(string ticketId, IReadOnlyList<TicketSkip> skips)
    {
        var signature = string.Join('\n', skips.Select(s => $"{s.Reason}:{s.Detail}"));
        Current(ticketId).Skips = signature;
        return skips.Count > 0 && _last.TryGetValue(ticketId, out var last) && last.Skips == signature;
    }

    private Entry Current(string ticketId) =>
        _cycle.TryGetValue(ticketId, out var entry) ? entry : _cycle[ticketId] = new Entry();

    private sealed class Entry
    {
        public string? Claimable;
        public string? Skips;
    }
}
