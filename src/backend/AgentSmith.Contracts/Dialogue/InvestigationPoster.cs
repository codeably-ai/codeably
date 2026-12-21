namespace AgentSmith.Contracts.Dialogue;

/// <summary>2026-12-20-7534h: the poster an investigation's finding is returned as, kept with the conversation while it runs.</summary>
public sealed record InvestigationPoster(string Id, string? Name, bool MayStartRuns);
