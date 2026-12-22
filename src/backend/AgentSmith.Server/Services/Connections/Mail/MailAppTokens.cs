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
/// client and scope for half its life). Every token's roles are read: Mail.*, MailboxItem.*, MailboxFolder.* or
/// full_access_as_app is a tenant-wide grant in Entra, so the read is refused and the connection's Test marked unrestricted.
/// Review fix 2026-12-21: the Test also asks for a token on Office 365 Exchange Online's own resource; any role there
/// (full_access_as_app, EWS.AccessAsApp, Mail.*) is tenant-wide too, and Entra refusing that token is the clean case.
/// </summary>
internal sealed class MailAppTokens(
    DelegatedConnectionCheck check, ISecretValues secrets, EntraPrincipalTokens tokens, IConnectionScopeTests scopes,
    MailScopeFingerprint fingerprints, ILogger<MailAppTokens> logger) : IMailAppTokens
{
    public const string FullAccess = "full_access_as_app";
    public const string ExchangeResource = "Office 365 Exchange Online";
    private static readonly string[] TenantWidePrefixes = ["Mail.", "MailboxItem.", "MailboxFolder."];

    public async Task<DelegatedToken> AccessForAsync(McpServerEntity connection, CancellationToken ct)
    {
        var minted = await MintAsync(connection, ct);
        if (minted.Token is null) return DelegatedToken.Refused(minted.Refusal!);
        if (!IsTenantWide(minted.Roles)) return new DelegatedToken(minted.Token, null);
        await scopes.MarkUnrestrictedAsync(connection.Id, fingerprints.Of(connection), ct);
        return DelegatedToken.Refused(TenantWide(connection.Id, Grants(minted.Roles)));
    }

    /// <summary>The Graph token and its roles, or the refusal naming why there is none.</summary>
    public async Task<MailAppToken> MintAsync(McpServerEntity connection, CancellationToken ct)
    {
        var minted = await MintAsync(connection, EntraPrincipalTokens.GraphScope, ct);
        if (minted.Token is null) logger.LogWarning("No app-only Graph token for connection {Connection}: {Refusal}", connection.Id, minted.Refusal);
        return minted;
    }

    /// <summary>Review fix 2026-12-21: every role the app holds on Exchange Online's own resource, each tenant-wide; none
    /// when Entra will not issue that token, the expected answer for an app scoped through Exchange RBAC.</summary>
    public async Task<IReadOnlyList<string>> ExchangeRolesAsync(McpServerEntity connection, CancellationToken ct)
    {
        var minted = await MintAsync(connection, EntraPrincipalTokens.ExchangeScope, ct);
        if (minted.Token is null) logger.LogInformation("No Exchange Online token for connection {Connection}, so no tenant-wide Exchange grant: {Refusal}", connection.Id, minted.Refusal);
        return minted.Roles;
    }

    private async Task<MailAppToken> MintAsync(McpServerEntity connection, string scope, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(connection);
        if (check.Refusal(connection) is { } invalid) return MailAppToken.Refused(invalid);
        var secret = secrets.Resolve(connection.AuthSecret!.Trim());
        if (string.IsNullOrEmpty(secret))
            return MailAppToken.Refused($"Connection '{connection.Id}' names client secret '{connection.AuthSecret}', which holds no readable value (secrets.{connection.AuthSecret}).");
        var identity = new MachineIdentity(connection.Id, string.Empty, connection.AuthSecret!.Trim(), TenantId: check.Tenant(), ClientId: connection.ClientId!.Trim());
        try
        {
            var token = await Task.Run(() => tokens.Token(new MachineTarget($"mcp_servers.{connection.Id}", null), identity, secret, scope), ct);
            return new MailAppToken(new SecretInput(token), tokens.Roles(token), null);
        }
        catch (Exception ex) when (ex is MachineCredentialException or FormatException or JsonException)
        {
            return MailAppToken.Refused(ex is MachineCredentialException ? ex.Message : $"Connection '{connection.Id}': Entra answered a token whose roles could not be read.");
        }
    }

    public static bool IsTenantWide(IReadOnlyList<string> roles) => Grants(roles).Count > 0;

    public static IReadOnlyList<string> Grants(IReadOnlyList<string> roles) => roles.Where(r =>
        TenantWidePrefixes.Any(p => r.StartsWith(p, StringComparison.OrdinalIgnoreCase)) || string.Equals(r, FullAccess, StringComparison.OrdinalIgnoreCase)).ToList();

    public static string TenantWide(string id, IEnumerable<string> grants) =>
        $"Connection '{id}' is unrestricted: its app holds {string.Join(", ", grants)} consented in Entra, which opens every mailbox of the tenant. Remove that admin consent, grant Application Mail.Read through an Exchange management scope, and run its Test again.";
}
