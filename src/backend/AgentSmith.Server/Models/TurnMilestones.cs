namespace AgentSmith.Server.Models;

/// <summary>
/// 2026-12-11-470dc: what a turn did after a cursor, as a few lines: the newest milestones, how many older ones were left
/// out, the folded reads and searches ("34 reads · 27 searches"; null when none), and the cursor to pass back — the seq
/// of the newest step read, or the cursor given when no step is newer.
/// </summary>
public sealed record TurnMilestones(IReadOnlyList<string> Lines, int Earlier, string? Tally, int Cursor)
{
    public bool IsEmpty => Lines.Count == 0 && Tally is null;
}
