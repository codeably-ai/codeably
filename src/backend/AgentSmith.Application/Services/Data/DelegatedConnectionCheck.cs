using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Data;

/// <summary>
/// 2026-12-20-7534d: whether a delegated connection can work on this installation. On-behalf-of exchanges a person's token
/// only at the client it was issued to, so the connection's client_id must be the audience the server validates (auth.audience
/// equal to it, or api://&lt;client_id&gt;, the audience of a portal-created API's version-1 tokens), and the authority must be
/// Microsoft Entra, the one that offers the exchange here. Checked on write, on Connect and on every refresh.
/// </summary>
public sealed class DelegatedConnectionCheck(TokenAuthorityConfig auth)
{
    private static readonly string[] EntraHosts = ["login.microsoftonline.com", "sts.windows.net"];

    /// <summary>Null when the connection is not delegated or can work; otherwise the sentence naming the key.</summary>
    public string? Refusal(McpServerEntity connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        if (connection.Mode != ConnectionModes.Delegated) return null;
        var id = connection.Id;
        if (connection.Type != ConnectionTypes.Mail)
            return $"Connection '{id}' is delegated (mcp_servers.{id}.mode), which only a mail connection reads; its type is '{connection.Type}'.";
        if (Tenant() is null)
            return $"Connection '{id}' is delegated, which needs a Microsoft Entra authority (auth.authority is '{auth.Authority}'): only Entra exchanges a person's token on their behalf here.";
        if (string.IsNullOrWhiteSpace(connection.ClientId))
            return $"Connection '{id}' names no client_id (mcp_servers.{id}.client_id): the on-behalf-of exchange runs as that client.";
        if (!IsAudience(connection.ClientId.Trim()))
            return $"Connection '{id}' names client_id '{connection.ClientId}', which is not the audience of this installation's tokens (auth.audience is '{auth.Audience}'): on-behalf-of exchanges a token only at the client it was issued to. Set auth.audience to '{connection.ClientId}' or 'api://{connection.ClientId}'.";
        return string.IsNullOrWhiteSpace(connection.AuthSecret)
            ? $"Connection '{id}' names no client secret (mcp_servers.{id}.auth): the on-behalf-of exchange proves the client with it."
            : null;
    }

    /// <summary>The Entra tenant the authority names (its first path segment); null for any other authority.</summary>
    public string? Tenant()
    {
        if (!Uri.TryCreate(auth.Authority, UriKind.Absolute, out var uri)) return null;
        if (!EntraHosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase)) return null;
        var segment = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return string.IsNullOrWhiteSpace(segment) ? null : segment;
    }

    private bool IsAudience(string clientId) =>
        string.Equals(auth.Audience?.Trim(), clientId, StringComparison.OrdinalIgnoreCase)
        || string.Equals(auth.Audience?.Trim(), $"api://{clientId}", StringComparison.OrdinalIgnoreCase);
}
