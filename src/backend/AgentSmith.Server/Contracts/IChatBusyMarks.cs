namespace AgentSmith.Server.Contracts;

/// <summary>
/// 2026-12-08-c513a: which messages of a chat thread wait on a turn, shared by every replica — the reply is posted by
/// whichever replica runs the turn, not necessarily the one that took the message.
/// </summary>
public interface IChatBusyMarks
{
    /// <summary>Remembers <paramref name="messageId"/> under <paramref name="key"/>; the mark lapses after
    /// <paramref name="lapse"/> if nothing takes it.</summary>
    Task AddAsync(string key, string messageId, TimeSpan lapse, CancellationToken ct);

    /// <summary>Whether a mark stands under <paramref name="key"/>.</summary>
    Task<bool> StandsAsync(string key, CancellationToken ct);

    /// <summary>Removes the mark and answers the message ids it held.</summary>
    Task<IReadOnlyList<string>> TakeAsync(string key, CancellationToken ct);
}
