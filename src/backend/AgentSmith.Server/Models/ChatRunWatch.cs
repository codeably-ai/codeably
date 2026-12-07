using AgentSmith.Contracts.Models;
using AgentSmith.Infrastructure.Persistence.Entities;

namespace AgentSmith.Server.Models;

/// <summary>
/// 2026-12-06-d153e: a ticket a chat-linked conversation follows, and the thread that shows it. A run on the ticket
/// started after the thread was linked reports to that thread.
/// </summary>
public sealed record ChatRunWatch(ChatThreadLink Link, string Project, string TicketId)
{
    public bool Covers(ChatRunCandidate run) =>
        run.Project == Project && run.TicketId == TicketId && run.StartedAt > Link.LinkedAt;
}
