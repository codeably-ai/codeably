using AgentSmith.Contracts.Dialogue;
using AgentSmith.Server.Security;
using Microsoft.Net.Http.Headers;

namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: sends a resolved call to this server's own route with the caller's Authorization header, so
/// authentication, permissions, project scope, validation and refusals are the route's — the dashboard's path by
/// construction. The client has no timeout of its own; the MCP request's cancellation ends the call.
/// <para>2026-12-06-9801a: the caller says which surface the call speaks for. Only <see cref="TurnSurface.Agent"/>
/// adds the process's surface nonce, which this same process's spec-dialog ingest reads as an agent's message; the
/// operator and admin endpoints call with <see cref="TurnSurface.Person"/> and send none.</para>
/// </summary>
internal sealed class McpRouteInvoker(
    IHttpClientFactory clients, McpServerAddress address, McpRequestBuilder requests, AgentSurfaceNonce nonce)
{
    internal const string ClientName = "mcp-route";

    public async Task<McpRouteAnswer> SendAsync(
        McpCall call, string? authorization, TurnSurface surface, CancellationToken cancellationToken)
    {
        using var request = requests.Build(call, address.Base());
        if (!string.IsNullOrEmpty(authorization))
            request.Headers.TryAddWithoutValidation(HeaderNames.Authorization, authorization);
        if (surface == TurnSurface.Agent) request.Headers.TryAddWithoutValidation(AgentSurfaceNonce.Header, nonce.Value);
        using var response = await clients.CreateClient(ClientName).SendAsync(request, cancellationToken);
        return new McpRouteAnswer((int)response.StatusCode, MediaTypeOf(response.Content.Headers.ContentType),
            await response.Content.ReadAsStringAsync(cancellationToken));
    }

    private static string? MediaTypeOf(System.Net.Http.Headers.MediaTypeHeaderValue? type) => type?.MediaType;
}
