using AgentSmith.Application.Services.Data;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Services.Delegated;

namespace AgentSmith.Server.Services.Connections.Delegated;

/// <summary>
/// 2026-12-20-7534d: the Entra client a delegated connection exchanges as — the installation authority's tenant, the
/// connection's client_id and the value of the secret its auth names, read at the moment of use — asking Graph for
/// Mail.Read.Shared (a mailbox the person may read, their own included) and offline_access (a refresh token). Refused when
/// <see cref="DelegatedConnectionCheck"/> refuses the connection or its secret holds no value.
/// </summary>
internal sealed class DelegatedEntraClients(DelegatedConnectionCheck check, ISecretValues secrets)
{
    public const string MailScope = "https://graph.microsoft.com/Mail.Read.Shared offline_access";

    public (EntraDelegatedClient? Client, string? Refusal) For(McpServerEntity connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        if (connection.Mode != ConnectionModes.Delegated) return (null, $"Connection '{connection.Id}' is not delegated (mcp_servers.{connection.Id}.mode).");
        if (check.Refusal(connection) is { } invalid) return (null, invalid);
        var secret = secrets.Resolve(connection.AuthSecret!.Trim());
        return string.IsNullOrEmpty(secret)
            ? (null, $"Connection '{connection.Id}' names client secret '{connection.AuthSecret}', which holds no readable value (secrets.{connection.AuthSecret}).")
            : (new EntraDelegatedClient(check.Tenant()!, connection.ClientId!.Trim(), new SecretInput(secret), MailScope), null);
    }
}
