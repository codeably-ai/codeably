using AgentSmith.Contracts.Models.ConfigStudio;

namespace AgentSmith.Contracts.Data;

/// <summary>
/// 2026-12-20-7534g: opens a session on an MCP connection over HTTP (its transport, its url, a bearer from its auth secret).
/// A server that cannot be reached throws <see cref="DataSourceException"/> naming the connection, never the secret.
/// </summary>
public interface IMcpConnections
{
    Task<IMcpConnectionSession> OpenAsync(McpServerEntity connection, CancellationToken ct);
}

/// <summary>2026-12-20-7534g: one open MCP session — its tools, and a call of one returning the text it answered.</summary>
public interface IMcpConnectionSession : IAsyncDisposable
{
    Task<IReadOnlyList<ConnectionToolInfo>> ListToolsAsync(CancellationToken ct);

    /// <summary>The tool's text answer; <see cref="DataSourceException"/> when the server reports an error or fails.</summary>
    Task<string> CallAsync(string tool, IReadOnlyDictionary<string, object?> arguments, CancellationToken ct);
}
