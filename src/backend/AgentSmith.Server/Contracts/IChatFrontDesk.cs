using AgentSmith.Server.Models;

namespace AgentSmith.Server.Contracts;

/// <summary>
/// 2026-12-06-d153d: the chat front desk — a mention or a direct message outside a linked thread, answered by a
/// front-desk turn that reads codeably as the person who wrote it and opens a Work it out conversation when there is
/// work. One turn per thread at a time; a message during a turn waits for it.
/// </summary>
public interface IChatFrontDesk
{
    Task TakeAsync(ChatThreadMessage message, CancellationToken ct);
}
