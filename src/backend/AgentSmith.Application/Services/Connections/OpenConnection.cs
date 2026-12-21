using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;

namespace AgentSmith.Application.Services.Connections;

/// <summary>2026-12-20-7534g: an MCP connection that answered this run — its entry, its session and the tools it offers that
/// the entry lists (mcp_servers.{id}.tools); the rest are never offered.</summary>
public sealed record OpenConnection(McpServerEntity Entity, IMcpConnectionSession Session, IReadOnlyList<ConnectionToolInfo> Callable)
{
    public bool Lists(string tool) => Entity.Tools?.Contains(tool, StringComparer.Ordinal) == true;
}
