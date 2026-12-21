using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;

namespace AgentSmith.Application.Services.Connections;

/// <summary>2026-12-20-7534g: a composition without the infrastructure's MCP client reaches no MCP connection; each is left
/// out of the run with this reason, as an unreachable one is.</summary>
public sealed class NoMcpConnections : IMcpConnections
{
    public Task<IMcpConnectionSession> OpenAsync(McpServerEntity connection, CancellationToken ct) =>
        throw new DataSourceException($"Connection '{connection?.Id}' is not reached: this composition has no MCP client.");
}
