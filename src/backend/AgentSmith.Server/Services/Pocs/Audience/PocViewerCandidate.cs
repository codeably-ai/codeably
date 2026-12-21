namespace AgentSmith.Server.Services.Pocs.Audience;

/// <summary>2026-12-20-7534e: a person a maker can list as a viewer — their subject (what the add route takes) and name.</summary>
internal sealed record PocViewerCandidate(string Subject, string Name);
