namespace AgentSmith.Server.Services.Pocs.Audience;

/// <summary>2026-12-20-7534e: one viewer on the Audience panel — the id that removes them, their name, the typed email, and
/// whether a sign-in has pinned them to a person (a picked viewer always is).</summary>
internal sealed record PocViewerView(long Id, string Name, string? Email, bool Pinned);
