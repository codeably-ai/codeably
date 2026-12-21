using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Server.Services.Data;

/// <summary>2026-12-20-7534g: the tools an MCP connection's server offers, for the studio's multi-select — each with the
/// server's readOnlyHint, which the form pre-ticks for the admin to confirm. Only connections.write reaches it; nothing is
/// called.</summary>
internal sealed class ConnectionToolsReader(IConfigStore store, IMcpConnections clients)
{
    public async Task<IResult> ReadAsync(string id, CancellationToken ct)
    {
        if (store.GetMcpServers().FirstOrDefault(c => ConfigNames.AreSame(c.Id, id)) is not { } connection) return Results.NotFound();
        if (connection.Type != ConnectionTypes.Mcp)
            return Results.Text($"Connection '{connection.Id}' is of type '{connection.Type}', which offers no MCP tools.", "text/plain", statusCode: StatusCodes.Status400BadRequest);
        try
        {
            await using var session = await clients.OpenAsync(connection, ct);
            var tools = await session.ListToolsAsync(ct);
            return Results.Ok(new { tools = tools.Select(t => new { name = t.Name, description = t.Description, readOnlyHint = t.ReadOnlyHint }) });
        }
        catch (DataSourceException ex)
        {
            return Results.Text(ex.Message, "text/plain", statusCode: StatusCodes.Status502BadGateway);
        }
    }
}
