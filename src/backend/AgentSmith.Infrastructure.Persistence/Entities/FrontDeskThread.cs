namespace AgentSmith.Infrastructure.Persistence.Entities;

/// <summary>
/// 2026-12-06-d153d: a chat thread's exchange with the front desk — one row per (Platform, ThreadId), kept up to
/// dialogue.front_desk_history_chars and dropped once the thread links to a conversation or, 2026-12-07-dce3d, once no
/// unclaimed thread has seen a message for dialogue.front_desk_retention_days (the daily retention pass). The claim makes one turn per
/// thread at a time across replicas: a turn holds it until <see cref="ClaimedUntilTicks"/> and renews it while it runs.
/// </summary>
public sealed class FrontDeskThread : EntityBase
{
    /// <summary>The chat platform, lower-cased.</summary>
    public string Platform { get; set; } = string.Empty;

    /// <summary>The thread's key, as a chat thread link keys it (a Teams conversation id runs long).</summary>
    public string ThreadId { get; set; } = string.Empty;

    /// <summary>The exchange so far, oldest first, as JSON lines of who said what.</summary>
    public string TranscriptJson { get; set; } = "[]";

    public DateTimeOffset LastActivityAt { get; set; }

    /// <summary>UTC ticks until which a turn holds the thread; 0 when none does. Ticks, because SQLite cannot compare a
    /// DateTimeOffset in SQL.</summary>
    public long ClaimedUntilTicks { get; set; }

    /// <summary>The holding turn's Guid in its 32-digit form; empty when none holds it.</summary>
    public string ClaimToken { get; set; } = string.Empty;
}
