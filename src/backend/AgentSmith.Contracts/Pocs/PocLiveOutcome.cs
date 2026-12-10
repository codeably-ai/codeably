namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-10-0e50b: what the live check after a rollout recorded on the revision — its verdict (PocScanVerdict
/// JSON, notes only) and when it ran.</summary>
public sealed record PocLiveOutcome(long PocId, int Revision, string VerdictJson, DateTimeOffset ScannedAt);
