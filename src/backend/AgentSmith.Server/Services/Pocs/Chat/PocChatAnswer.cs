namespace AgentSmith.Server.Services.Pocs.Chat;

/// <summary>2026-12-07-77d3f: a PoC conversation as its routes answer it — the dialog id the page sends messages with, the
/// conversation, its poc- project and the PoC it shaped (null before shape_poc).</summary>
internal sealed record PocChatAnswer(string DialogId, string SessionId, string Project, long? PocId);
