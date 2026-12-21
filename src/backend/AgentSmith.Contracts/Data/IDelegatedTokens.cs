using AgentSmith.Contracts.Models.ConfigStudio;

namespace AgentSmith.Contracts.Data;

/// <summary>
/// 2026-12-20-7534d: a person's access token for a delegated connection, from their grant — kept for half its life, else
/// refreshed with the stored refresh token (the rotated one stored in its place). A refresh the authority refuses as
/// invalid_grant marks the grant expired. The token is never logged and never leaves the server.
/// </summary>
public interface IDelegatedTokens
{
    Task<DelegatedToken> AccessForAsync(string principal, McpServerEntity connection, CancellationToken ct);
}
