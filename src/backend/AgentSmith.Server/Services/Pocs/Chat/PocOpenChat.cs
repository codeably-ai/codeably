namespace AgentSmith.Server.Services.Pocs.Chat;

/// <summary>2026-12-10-8f86: a PoC conversation the caller left before it shaped its PoC, as the PoC list shows it — the
/// dialog id the workspace resumes it by, the first line the person wrote, and when it was opened.</summary>
internal sealed record PocOpenChat(string DialogId, string FirstMessage, DateTimeOffset StartedAt);
