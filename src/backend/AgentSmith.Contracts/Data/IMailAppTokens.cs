using AgentSmith.Contracts.Models.ConfigStudio;

namespace AgentSmith.Contracts.Data;

/// <summary>
/// 2026-12-21-09b1a: the app-only Graph token a technical mail connection reads with — the client-credentials grant of its
/// client_id at the installation's Entra tenant. A token whose roles hold a tenant-wide mail grant is refused, and the
/// connection's Test is marked unrestricted. The token is never logged and never leaves the server.
/// </summary>
public interface IMailAppTokens
{
    Task<DelegatedToken> AccessForAsync(McpServerEntity connection, CancellationToken ct);
}
