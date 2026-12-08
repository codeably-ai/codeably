namespace AgentSmith.Contracts.Models.Access;

/// <summary>
/// 2026-11-29-6a82: how many live tokens are hashed under the previous master key (they stop verifying once
/// _PREVIOUS is removed, unless used first) and under a key the ring holds no longer. 2026-12-06-d153a: a chat link's
/// token is never presented, so it is never re-hashed; those under the previous key are counted apart, in
/// <see cref="ChatLinksUnderPreviousKey"/>, and left out of <see cref="UnderPreviousKey"/>.
/// </summary>
public sealed record PersonalTokenKeyCounts(int UnderPreviousKey, int UnderRetiredKey, int ChatLinksUnderPreviousKey = 0);
