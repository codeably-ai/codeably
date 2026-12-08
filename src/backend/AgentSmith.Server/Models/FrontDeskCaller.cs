using System.Security.Claims;

namespace AgentSmith.Server.Models;

/// <summary>
/// 2026-12-06-d153d: who a front-desk turn answers and where — the linked person its read tools run as, the thread it
/// replies in, and the person's own words at the desk, oldest first, which open_conversation sends as the first message.
/// 2026-12-07-a771a: whether they wrote in a direct message, the one place the admin conversation opens.
/// </summary>
public sealed record FrontDeskCaller(ClaimsPrincipal Person, ChatThread Thread, string Words, bool IsDirectMessage = false);
