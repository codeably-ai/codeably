using AgentSmith.Application.Services.Pocs.SignIn;
using AgentSmith.Contracts.Data;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Connections.Mail;
using AgentSmith.Server.Services.Data;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-20-7534c: PoC apps read their connections server-side at CODEABLY_DATA_URL — GET /api/data/{connection}/tables
/// and POST /api/data/{connection}/query on the PoCs group (pocs.enabled off answers 404). Anonymous to the sign-in: the
/// caller is the person the guard-signed x-codeably-viewer names (<see cref="DataAppCaller"/>), which the app only
/// forwards. GET /api/config/mcp-servers/{id}/schema lists a connection's source for the slice form (connections.write).
/// 2026-12-20-7534f: GET /api/data/access-log, outside the PoCs group (runs read connections without PoCs), pocs.read; the
/// handler narrows a maker to their own PoCs (<see cref="DataAccessLogPage"/>).
/// 2026-12-21-09b1a: POST and GET /api/config/mcp-servers/{id}/test run and read a technical mail connection's scope Test
/// (connections.write).
/// </summary>
internal static class DataEndpoints
{
    private const string WhyAnonymous = "a PoC app proves the person with the x-codeably-viewer token its guard signed, not with a token of its own";

    internal static RouteGroupBuilder MapDataEndpoints(this RouteGroupBuilder pocs)
    {
        pocs.MapGet("/data/{connection}/tables", TablesAsync).Anonymous(WhyAnonymous);
        pocs.MapPost("/data/{connection}/query", QueryAsync).Anonymous(WhyAnonymous);
        return pocs;
    }

    internal static WebApplication MapConnectionSchemaEndpoint(this WebApplication app)
    {
        app.MapGet("/api/config/mcp-servers/{id}/schema", (string id, ConnectionSchemaReader reader, CancellationToken ct) =>
            reader.ReadAsync(id, ct)).Needs(Permissions.ConnectionsWrite);
        app.MapGet("/api/config/mcp-servers/{id}/tools", (string id, ConnectionToolsReader reader, CancellationToken ct) =>
            reader.ReadAsync(id, ct)).Needs(Permissions.ConnectionsWrite); // 2026-12-20-7534g
        app.MapGet("/api/data/access-log", (HttpContext http, [AsParameters] DataAccessLogQuery query, DataAccessLogPage page, CancellationToken ct) =>
            page.ReadAsync(http.User, query, ct)).Needs(Permissions.PocsRead); // 2026-12-20-7534f
        app.MapPost("/api/config/mcp-servers/{id}/test", (string id, HttpContext http, MailScopeTestRoute route, CancellationToken ct) =>
            route.RunAsync(id, http.User, ct)).Needs(Permissions.ConnectionsWrite); // 2026-12-21-09b1a
        app.MapGet("/api/config/mcp-servers/{id}/test", (string id, MailScopeTestRoute route, CancellationToken ct) =>
            route.LatestAsync(id, ct)).Needs(Permissions.ConnectionsWrite);
        return app;
    }

    internal static async Task<IResult> TablesAsync(
        string connection, HttpContext http, DataAppCaller callers, IDataLayer layer, CancellationToken ct)
    {
        var (caller, refusal) = await callers.ResolveAsync(Viewer(http), ct);
        if (caller is null) return refusal!.Answer();
        return DataAnswers.Result(await layer.DescribeAsync(connection, caller, ct), tables => new { tables });
    }

    internal static async Task<IResult> QueryAsync(
        string connection, DataQuery? query, HttpContext http, DataAppCaller callers, IDataLayer layer, CancellationToken ct)
    {
        var (caller, refusal) = await callers.ResolveAsync(Viewer(http), ct);
        if (caller is null) return refusal!.Answer();
        if (query is null || string.IsNullOrWhiteSpace(query.Table)) return Results.Text("A query names a table.", "text/plain", statusCode: StatusCodes.Status400BadRequest);
        return DataAnswers.Result(await layer.QueryAsync(connection, query, caller, ct),
            rows => new { columns = rows.Columns, rows = rows.Rows, hasMore = rows.HasMore });
    }

    private static string? Viewer(HttpContext http) => http.Request.Headers[PocViewerTokens.Header].FirstOrDefault();
}
