namespace AgentSmith.Server.Services.Previews;

/// <summary>2026-12-20-7534j: a ticket branch preview as GET …/preview and POST …/wake answer it — the branch it shows, its
/// state (null: never woken) and the wake or sleep run under way, if any.</summary>
internal sealed record TicketPreviewAnswer(string Project, string Ticket, string Branch, string? State, string? RunId);
