using AgentSmith.Contracts.Models;

namespace AgentSmith.Application.Services.Polling;

/// <summary>Mutable cycle counts accumulated by TrackerPoller; converted to PollResult on return.</summary>
internal sealed class TrackerPollCounts(int polled)
{
    public int Polled { get; } = polled;
    public int Matched;
    public int Spawned;
    public int StatusFiltered;
    public int ZeroMatched;

    public PollResult ToResult() => new(Polled, Matched, Spawned, StatusFiltered, ZeroMatched);
}
