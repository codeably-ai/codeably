namespace AgentSmith.Server.Models;

/// <summary>
/// 2026-12-07-8c7f: what a confirmed chat link will issue — the personal token grant taken from the person who
/// confirmed on the page, and who they were, for the revocation of a link it replaces. Kept as JSON on the
/// confirmation until the chat account types the code.
/// </summary>
public sealed record ChatLinkGrant(PersonalTokenGrant Token, string By);
