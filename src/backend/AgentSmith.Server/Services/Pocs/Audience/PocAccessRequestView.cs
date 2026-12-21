namespace AgentSmith.Server.Services.Pocs.Audience;

/// <summary>2026-12-20-7534e: one open request on the Audience panel — the id a maker accepts or declines, who asked and
/// when.</summary>
internal sealed record PocAccessRequestView(long Id, string Name, string? Email, DateTimeOffset At);
