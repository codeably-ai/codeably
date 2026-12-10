namespace AgentSmith.Contracts.Models;

/// <summary>
/// 2026-12-10-0e50d: how long a secret has been in a repository's history — the date of the oldest commit the scan saw
/// adding it, and its age at scan time. <see cref="AtLeast"/> when the history walk stopped at its commit bound, so
/// an older commit may have added it first.
/// </summary>
public sealed record SecretAge(DateTimeOffset FirstSeenAt, int AgeDays, bool AtLeast)
{
    public string Describe() =>
        $"first committed {FirstSeenAt:yyyy-MM-dd}, {(AtLeast ? "at least " : string.Empty)}{AgeDays} days ago";
}
