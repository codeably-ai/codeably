namespace AgentSmith.Server.Services.Pocs.Audience;

/// <summary>2026-12-20-7534e: a technical connection's frame as the Audience panel shows it.</summary>
internal sealed record PocConnectionFrameView(string Name, int? MaxPeople, string? Note);
