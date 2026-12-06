using System.Text.Json;
using ModelContextProtocol.Protocol;

namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-12-06-9801c: answers the calls of the catalog tool named <see cref="Name"/> itself rather than through one bound
/// route — talk, which sends, waits and reads over its bound routes. The tool's definition stays a constant that names
/// those routes, so tools/list shows it to whoever may use them and its pin rows record them.
/// </summary>
internal interface IMcpToolHandler
{
    string Name { get; }

    Task<CallToolResult> CallAsync(
        HttpContext caller, IReadOnlyDictionary<string, JsonElement> arguments, CancellationToken cancellationToken);
}
