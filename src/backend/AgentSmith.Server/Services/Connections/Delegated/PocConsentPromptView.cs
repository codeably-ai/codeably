namespace AgentSmith.Server.Services.Connections.Delegated;

/// <summary>2026-12-20-7534d: one consent the PoC sign-in page asks for — the PoC, its makers, the connection and the mailbox
/// its code would read with the person's access (their own address when the connection reads their own).</summary>
internal sealed record PocConsentPromptView(long Poc, string Title, IReadOnlyList<string> Makers, string Connection, string Mailbox);
