using AgentSmith.Contracts.Data;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Infrastructure.Services.Delegated;

namespace AgentSmith.Server.Services.Connections.Requests;

/// <summary>
/// 2026-12-21-09b1b: whether codeably's own refusal of a person's mailbox read stands — their latest read of the connection,
/// as the access log keeps it (7534f), was refused by Graph with 403 ErrorAccessDenied. A read since then that was answered,
/// or refused for another reason, means it no longer stands. Review fix 2026-12-21: matched on the entry's structured
/// refusal code, never on its words.
/// </summary>
internal sealed class MailboxRefusals(DataAccessLogReader log)
{
    public async Task<bool> StandsAsync(string principal, string connection, CancellationToken ct) =>
        await log.LatestQueryAsync(principal, connection, ct) is { Outcome: DataAccessWords.Refused } latest
        && GraphMailRefusals.IsAccessDenied(latest.RefusalCode);
}
