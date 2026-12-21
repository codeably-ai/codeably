using AgentSmith.Application.Services.Data;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Infrastructure.Services.Delegated;

namespace AgentSmith.Server.Services.Connections.Mail;

/// <summary>
/// 2026-12-21-09b1a: the scope Test of a technical mail connection. The app token's roles first — a tenant-wide grant is
/// unrestricted at once, as is any role on Exchange Online's own resource (review fix 2026-12-21); then one message id of the mailbox, then one of the probe mailbox. Scoped only when the mailbox
/// answered and the probe was refused 403 ErrorAccessDenied (Exchange RBAC for Applications outside the management scope);
/// the mailbox refused is no_access, the probe answered unrestricted, anything else failed. Stored under the connection's
/// fingerprint, so a changed tenant, client, mailbox, probe or secret voids it.
/// </summary>
internal sealed class MailScopeTest(
    MailAppTokens tokens, MailScopeRead reads, IConnectionScopeTests scopes, MailScopeFingerprint fingerprints, TimeProvider clock,
    ILogger<MailScopeTest> logger)
{
    public const string AccessDenied = GraphMailRefusals.AccessDenied;

    public async Task<MailScopeOutcome> RunAsync(McpServerEntity connection, ConnectionOwner by, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(by);
        var outcome = await TestAsync(connection, by, ct);
        try
        {
            return await scopes.SaveAsync(outcome.Test, ct) ? outcome
                : outcome with { Reason = $"A Test of connection '{connection.Id}' is already running; this one was not stored. Open the connection again for its result.", Clashed = true };
        }
        catch (InvalidOperationException ex) when (ex.Message == NoTechnicalMail.Why)
        {
            logger.LogWarning(ex, "Scope Test of connection {Connection} not stored", connection.Id);
            return outcome with { Test = outcome.Test with { State = ConnectionScopeStates.Failed }, Reason = $"The Test was not stored: {NoTechnicalMail.Why}." };
        }
    }

    private async Task<MailScopeOutcome> TestAsync(McpServerEntity connection, ConnectionOwner by, CancellationToken ct)
    {
        var test = new ConnectionScopeTestRecord(connection.Id, fingerprints.Of(connection), ConnectionScopeStates.Failed,
            null, null, null, null, by.Name, clock.GetUtcNow());
        var minted = await tokens.MintAsync(connection, ct);
        if (minted.Token is null) return new(test, minted.Refusal);
        if (MailAppTokens.IsTenantWide(minted.Roles))
            return new(test with { State = ConnectionScopeStates.Unrestricted }, MailAppTokens.TenantWide(connection.Id, MailAppTokens.Grants(minted.Roles)));
        if (await tokens.ExchangeRolesAsync(connection, ct) is { Count: > 0 } exchange)
            return new(test with { State = ConnectionScopeStates.Unrestricted }, MailAppTokens.TenantWide(connection.Id, exchange.Select(r => $"{MailAppTokens.ExchangeResource} {r}")));
        var caller = new DataCaller(DataCallerKind.App, null, null, null, by.Principal, null, null, by.Name);
        var (mailbox, failed) = await reads.ReadAsync(connection, connection.Mailbox!, minted.Token, caller, ct);
        if (mailbox is null) return new(test, failed);
        test = test with { MailboxStatus = mailbox.Status, MailboxCode = mailbox.Code };
        if (!mailbox.Answered)
            return IsDenied(mailbox) ? new(test with { State = ConnectionScopeStates.NoAccess }, $"Graph refused the app the mailbox '{connection.Mailbox}' ({mailbox.Status} {mailbox.Code}): it is not in the app's Exchange scope.")
                : new(test, $"Graph answered {mailbox.Status} ({mailbox.Code ?? "unknown"}) for mailbox '{connection.Mailbox}'.");
        return await ProbeAsync(connection, minted.Token, caller, test, ct);
    }

    private async Task<MailScopeOutcome> ProbeAsync(
        McpServerEntity connection, SecretInput token, DataCaller caller, ConnectionScopeTestRecord test, CancellationToken ct)
    {
        var (probe, failed) = await reads.ReadAsync(connection, connection.ProbeMailbox!, token, caller, ct);
        if (probe is null) return new(test, failed);
        test = test with { ProbeStatus = probe.Status, ProbeCode = probe.Code };
        if (probe.Answered)
            return new(test with { State = ConnectionScopeStates.Unrestricted }, $"The app read the probe mailbox '{connection.ProbeMailbox}', which lies outside the scope: its access is wider than the mailbox it serves.");
        return IsDenied(probe) ? new(test with { State = ConnectionScopeStates.Scoped }, null)
            : new(test, $"Graph answered {probe.Status} ({probe.Code ?? "unknown"}) for the probe mailbox '{connection.ProbeMailbox}'; a probe is an existing mailbox outside the scope.");
    }

    private static bool IsDenied(GraphStatus status) =>
        status.Status == StatusCodes.Status403Forbidden && string.Equals(status.Code, AccessDenied, StringComparison.OrdinalIgnoreCase);
}
