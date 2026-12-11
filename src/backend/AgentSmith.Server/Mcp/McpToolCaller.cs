using System.Security.Claims;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Server.Security;
using Microsoft.Net.Http.Headers;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2b: tools/call — resolves the call to its binding, sends it to the route with the caller's
/// Authorization header and renders the route's answer. Whether the caller may use the route is the route's to say.
/// 2026-12-06-d153b: chat calls a tool for a linked person the same way, with a chat act assertion naming the token
/// the person's link holds — the route authenticates it and builds that token's principal.
/// </summary>
internal sealed class McpToolCaller(
    McpCallResolver resolver, McpRouteShadow shadow, McpRouteInvoker invoker, McpResultRenderer renderer,
    ChatActAssertionIssuer assertions)
{
    /// <summary>A call that never reached a route answers with this status and the reason.</summary>
    internal const int Unresolved = StatusCodes.Status400BadRequest; // not a limit: an HTTP status code

    public async Task<CallToolResult> CallAsync(
        HttpContext caller, McpToolCatalog catalog, RequestContext<CallToolRequestParams> context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var request = context.Params ?? throw new InvalidOperationException("tools/call came without its parameters.");
        // 2026-12-06-9801c: a tool that answers a call itself (talk) gets the call as it came; 2026-12-11-470dd: with its context.
        if (catalog.Find(request.Name) is { } tool && catalog.HandlerOf(tool.Name) is { } handler)
            return await handler.CallAsync(caller, context, cancellationToken);
        var (call, refusal) = Prepare(catalog, request);
        if (call is null) return renderer.Refusal(refusal!);
        // 2026-12-06-9801a: the operator and admin catalogs speak for the person who holds the credential.
        var answer = await invoker.SendAsync(
            call, caller.Request.Headers[HeaderNames.Authorization].ToString(), TurnSurface.Person, cancellationToken);
        return renderer.Render(answer, call);
    }

    /// <summary>The route's own answer to this call made as <paramref name="person"/>, a principal built from a
    /// personal token; a call that resolves to no route, or a person no assertion can be minted for, never leaves.</summary>
    public async Task<McpRouteAnswer> CallAsAsync(
        ClaimsPrincipal person, McpToolCatalog catalog, CallToolRequestParams request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(person);
        var (call, refusal) = Prepare(catalog, request);
        if (call is null) return new McpRouteAnswer(Unresolved, "text/plain", refusal!);
        return await SendAsAsync(person, call, cancellationToken);
    }

    /// <summary>2026-12-06-d153d: a read made as <paramref name="person"/>, rendered as tools/call renders it. Only a
    /// binding that is a GET is sent — the front desk reads, and an argument never turns its call into an act.</summary>
    public async Task<CallToolResult> ReadAsAsync(
        ClaimsPrincipal person, McpToolCatalog catalog, CallToolRequestParams request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(person);
        var (call, refusal) = Prepare(catalog, request);
        if (call is null) return renderer.Refusal(refusal!);
        if (!HttpMethods.IsGet(call.Binding.Method)) return renderer.Refusal($"{request.Name} does not only read; it is not offered here.");
        return renderer.Render(await SendAsAsync(person, call, cancellationToken), call);
    }

    private async Task<McpRouteAnswer> SendAsAsync(ClaimsPrincipal person, McpCall call, CancellationToken cancellationToken)
    {
        if (person.PersonalTokenId() is not { } tokenId || assertions.AuthorizationFor(tokenId) is not { } authorization)
            return new McpRouteAnswer(StatusCodes.Status401Unauthorized, "text/plain", "No assertion can be made for this person.");
        // A chat platform is a person's surface (TurnSurface): chat acts for the linked person, never as an agent.
        return await invoker.SendAsync(call, authorization, TurnSurface.Person, cancellationToken);
    }

    private (McpCall? Call, string? Refusal) Prepare(McpToolCatalog catalog, CallToolRequestParams request)
    {
        if (catalog.Find(request.Name) is not { } tool)
            return (null, $"There is no tool {request.Name}; tools/list names the ones there are.");
        var resolution = resolver.Resolve(tool, request.Arguments?.AsReadOnly());
        if (resolution.Call is not { } call) return (null, resolution.Refusal!);
        return shadow.Shadowing(call) is { } other
            ? (null, $"These values would reach {call.Binding.Method} {other}, not the route {request.Name} binds.")
            : (call, null);
    }
}
