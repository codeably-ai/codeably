using System.Text.Json;
using AgentSmith.Application.Services.Data;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Exceptions;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Services.Providers.Source;

namespace AgentSmith.Server.Services.Connections.Mail;

/// <summary>
/// 2026-12-21-09b1a: a technical mail connection's app-only Graph token — the client-credentials grant of its client_id and
/// the value of its auth secret at the installation's Entra tenant (<see cref="EntraPrincipalTokens"/>, kept per tenant,
/// client and scope for half its life). Every token's roles are read: Mail.* or full_access_as_app is a tenant-wide grant in
/// Entra, so the read is refused and the connection's Test marked unrestricted.
/// </summary>
internal sealed class MailAppTokens(
    DelegatedConnectionCheck check, ISecretValues secrets, EntraPrincipalTokens tokens, IConnectionScopeTests scopes,
    MailScopeFingerprint fingerprints, ILogger<MailAppTokens> logger) : IMailAppTokens
{
    public const string FullAccess = "full_access_as_app";

    public async Task<DelegatedToken> AccessForAsync(McpServerEntity connection, CancellationToken ct)
    {
        var minted = await MintAsync(connection, ct);
        if (minted.Token is null) return DelegatedToken.Refused(minted.Refusal!);
        if (!IsTenantWide(minted.Roles)) return new DelegatedToken(minted.Token, null);
        await scopes.MarkUnrestrictedAsync(connection.Id, fingerprints.Of(connection), ct);
        return DelegatedToken.Refused(TenantWide(connection.Id, minted.Roles));
    }

    /// <summary>The token and its roles, or the refusal naming why there is none.</summary>
    public async Task<MailAppToken> MintAsync(McpServerEntity connection, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(connection);
        if (check.Refusal(connection) is { } invalid) return MailAppToken.Refused(invalid);
        var secret = secrets.Resolve(connection.AuthSecret!.Trim());
        if (string.IsNullOrEmpty(secret))
            return MailAppToken.Refused($"Connection '{connection.Id}' names client secret '{connection.AuthSecret}', which holds no readable value (secrets.{connection.AuthSecret}).");
        var identity = new MachineIdentity(connection.Id, string.Empty, connection.AuthSecret!.Trim(), TenantId: check.Tenant(), ClientId: connection.ClientId!.Trim());
        try
        {
            var token = await Task.Run(() => tokens.Token(new MachineTarget($"mcp_servers.{connection.Id}", null), identity, secret, EntraPrincipalTokens.GraphScope), ct);
            return new MailAppToken(new SecretInput(token), tokens.Roles(token), null);
        }
        catch (Exception ex) when (ex is MachineCredentialException or FormatException or JsonException)
        {
            logger.LogWarning(ex, "No app-only Graph token for connection {Connection}", connection.Id);
            return MailAppToken.Refused(ex is MachineCredentialException ? ex.Message : $"Connection '{connection.Id}': Entra answered a token whose roles could not be read.");
        }
    }

    public static bool IsTenantWide(IReadOnlyList<string> roles) =>
        roles.Any(r => r.StartsWith("Mail.", StringComparison.OrdinalIgnoreCase) || string.Equals(r, FullAccess, StringComparison.OrdinalIgnoreCase));

    public static string TenantWide(string id, IReadOnlyList<string> roles) =>
        $"Connection '{id}' is unrestricted: its app holds {string.Join(", ", roles.Where(r => IsTenantWide([r])))} consented in Entra, which opens every mailbox of the tenant. Remove that admin consent, grant Application Mail.Read through an Exchange management scope, and run its Test again.";
}
