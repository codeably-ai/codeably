namespace AgentSmith.Server.Services.Pocs.SignIn;

/// <summary>2026-12-20-7534a: where the sign-in page sends the viewer — the PoC's /__codeably/callback with the code.</summary>
internal sealed record PocSignInCodeAnswer(string Redirect);
