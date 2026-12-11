using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-12-06-9801c: answers the calls of the catalog tool named <see cref="Name"/> itself rather than through one bound
/// route — talk, which sends, waits and reads over its bound routes. The tool's definition stays a constant that names
/// those routes, so tools/list shows it to whoever may use them and its pin rows record them.
/// <para>2026-12-11-470dd: it is handed the SDK's request context — the arguments, the caller's progressToken, and the
/// server bound to this request, which sends a progress notification on the call's own response stream.</para>
/// </summary>
internal interface IMcpToolHandler
{
    string Name { get; }

    Task<CallToolResult> CallAsync(
        HttpContext caller, RequestContext<CallToolRequestParams> request, CancellationToken cancellationToken);
}
