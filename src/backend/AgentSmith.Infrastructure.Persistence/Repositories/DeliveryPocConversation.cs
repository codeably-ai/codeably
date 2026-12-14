namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>2026-12-14-666cf: a PoC's conversation — its transcript names the poc-build run of each turn.</summary>
public sealed record DeliveryPocConversation(long PocId, string TranscriptJson);
