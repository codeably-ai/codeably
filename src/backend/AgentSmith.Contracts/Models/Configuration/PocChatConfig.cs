namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-12-07-77d3f: a PoC conversation, from <c>pocs.chat</c>. One person writes in it at a time: a message claims it for
/// its sender, and the claim lapses <see cref="ClaimIdleSeconds"/> after their last message — never while the turn runs.
/// </summary>
public sealed class PocChatConfig
{
    public const string ClaimIdleSecondsKey = "pocs.chat.claim_idle_seconds";

    /// <summary>Seconds after its holder's last message until another maker may write in a PoC conversation.</summary>
    public int ClaimIdleSeconds { get; set; } = 300;

    public IReadOnlyList<string> Problems() =>
        ClaimIdleSeconds < 1
            ? [$"{ClaimIdleSecondsKey} is {ClaimIdleSeconds}; it must be 1 or more, because a claim that lapses at once lets "
                + "two makers write over each other on one branch"]
            : [];
}
