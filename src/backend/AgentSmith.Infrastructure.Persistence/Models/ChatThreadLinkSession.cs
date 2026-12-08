using AgentSmith.Infrastructure.Persistence.Entities;

namespace AgentSmith.Infrastructure.Persistence.Models;

/// <summary>
/// 2026-12-06-d153e: a chat thread link and the open conversation it shows — the session carries only what names the
/// work it follows: its project, its bound ticket key and its latest filing.
/// </summary>
public sealed record ChatThreadLinkSession(ChatThreadLink Link, SpecDialogSession Session);
