using AgentSmith.Contracts.Dialogue;
using Microsoft.Net.Http.Headers;
using ModelContextProtocol.Protocol;

namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: tools/call — resolves the call to its binding, sends it to the route with the caller's
/// Authorization header and renders the route's answer. Whether the caller may use the route is the route's to say.
/// </summary>
internal sealed class McpToolCaller(
    McpCallResolver resolver, McpRouteShadow shadow, McpRouteInvoker invoker, McpResultRenderer renderer)
{
    private static readonly IReadOnlyDictionary<string, System.Text.Json.JsonElement> Empty =
        new Dictionary<string, System.Text.Json.JsonElement>();

    public async Task<CallToolResult> CallAsync(
        HttpContext caller, McpToolCatalog catalog, CallToolRequestParams request, CancellationToken cancellationToken)
    {
        if (catalog.Find(request.Name) is not { } tool)
            return renderer.Refusal($"There is no tool {request.Name}; tools/list names the ones there are.");
        // 2026-12-06-9801c: a tool that answers a call itself (talk) gets the arguments as they came.
        if (catalog.HandlerOf(tool.Name) is { } handler)
            return await handler.CallAsync(caller, request.Arguments?.AsReadOnly() ?? Empty, cancellationToken);
        var resolution = resolver.Resolve(tool, request.Arguments?.AsReadOnly());
        if (resolution.Call is not { } call) return renderer.Refusal(resolution.Refusal!);
        if (shadow.Shadowing(call) is { } other)
            return renderer.Refusal($"These values would reach {call.Binding.Method} {other}, not the route {request.Name} binds.");
        // 2026-12-06-9801a: the operator and admin catalogs speak for the person who holds the credential.
        var answer = await invoker.SendAsync(
            call, caller.Request.Headers[HeaderNames.Authorization].ToString(), TurnSurface.Person, cancellationToken);
        return renderer.Render(answer, call);
    }
}
