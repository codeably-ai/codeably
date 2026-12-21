using System.Security.Cryptography;
using System.Text;
using AgentSmith.Contracts.Models.ConfigStudio;

namespace AgentSmith.Application.Services.Data;

/// <summary>
/// 2026-12-21-09b1a: what a technical mail connection's scope Test tested — the tenant, the client id, the mailbox, the probe
/// mailbox and the NAME of the secret — as one SHA-256. A Test holds while the connection still has its fingerprint; a change
/// to any of the five voids it.
/// </summary>
public sealed class MailScopeFingerprint(DelegatedConnectionCheck check)
{
    public string Of(McpServerEntity connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        var parts = new[] { check.Tenant(), connection.ClientId, connection.Mailbox, connection.ProbeMailbox, connection.AuthSecret }
            .Select(p => (p ?? string.Empty).Trim().ToLowerInvariant());
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', parts))));
    }
}
