namespace AgentSmith.Server.Services.Pocs.SignIn;

/// <summary>2026-12-20-7534a: a PoC's sign-in mode as it now stands, the apply run a change to or from public queued, and
/// why none was queued when one was due.</summary>
internal sealed record PocSignInModeAnswer(long PocId, string Mode, string? RunId, string? Note);
