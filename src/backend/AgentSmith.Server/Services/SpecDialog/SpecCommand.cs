namespace AgentSmith.Server.Services.SpecDialog;

/// <summary>
/// The spec-dialog command a chat message can be. One case, because 2026-09-22-2a86 removed
/// the three that only the parser ever built — the list, the resume and the fork — once the
/// dashboard reached the resume by a route of its own.
/// </summary>
public abstract record SpecCommand;

/// <summary>
/// "/spec" or "/spec &lt;project&gt;" — open a session on this thread. Still a type rather
/// than a bare call because <see cref="SpecDialogConversationResolver"/> CONSTRUCTS it for a
/// page that already knows its project: it is not a spelling anybody has to type.
/// </summary>
/// <param name="Ticket">2026-09-25-8e51b: the ticket this conversation belongs to, when it was
/// opened to discuss one. Null is a conversation that belongs to no ticket, which is every
/// conversation that existed before this and every one started from the page's own composer.</param>
/// <param name="Origin">2026-12-07-0861: who opens it — a person, or a series writing in a person's name.</param>
/// <param name="TicketId">2026-12-06-d153b: the ticket a chat thread names after the project, as typed.</param>
/// <param name="Text">2026-12-07-a771d: what the person wrote after the project and ticket — the conversation's first
/// message; null when nothing follows.</param>
public sealed record SpecOpenCommand(
    string? Project, TicketBinding? Ticket = null,
    string Origin = AgentSmith.Infrastructure.Persistence.Entities.SpecDialogOrigin.Person,
    string? TicketId = null, string? Text = null) : SpecCommand;
