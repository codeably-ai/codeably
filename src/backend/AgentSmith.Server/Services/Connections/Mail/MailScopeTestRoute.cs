using System.Security.Claims;
using AgentSmith.Application.Services.Data;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Services.Connections.Requests;

namespace AgentSmith.Server.Services.Connections.Mail;

/// <summary>
/// 2026-12-21-09b1a: POST /api/config/mcp-servers/{id}/test runs a technical mail connection's scope Test as the caller and
/// answers its outcome; GET answers the last one (null when none) and whether it still holds the connection's fingerprint.
/// connections.write. 2026-12-21-09b1b: a no_access or unrestricted Test carries the admin's steps (<see cref="ConnectionRequestSteps"/>);
/// its reader is the admin who would run them, so no request is filed. Review fix 2026-12-21: a Test that lost the race
/// for the connection's first row to a concurrent one answers 409.
/// </summary>
internal sealed class MailScopeTestRoute(
    IConfigStore store, MailScopeTest tests, IConnectionScopeTests stored, MailScopeFingerprint fingerprints, ConnectionRequestSteps steps)
{
    public async Task<IResult> RunAsync(string id, ClaimsPrincipal user, CancellationToken ct)
    {
        if (Find(id) is not { } connection) return Results.NotFound();
        if (NotTestable(connection) is { } refusal) return refusal;
        var outcome = await tests.RunAsync(connection, ConnectionGrants.OwnerOf(user), ct);
        if (outcome.Clashed) return Results.Text(outcome.Reason, "text/plain", statusCode: StatusCodes.Status409Conflict);
        return Results.Ok(View(connection, outcome.Test, true, outcome.Reason));
    }

    public async Task<IResult> LatestAsync(string id, CancellationToken ct)
    {
        if (Find(id) is not { } connection) return Results.NotFound();
        if (NotTestable(connection) is { } refusal) return refusal;
        var test = await stored.LatestAsync(connection.Id, ct);
        return Results.Ok(new { test = test is null ? null : View(connection, test, test.Fingerprint == fingerprints.Of(connection), null) });
    }

    private McpServerEntity? Find(string id) => store.GetMcpServers().FirstOrDefault(c => ConfigNames.AreSame(c.Id, id));

    private static IResult? NotTestable(McpServerEntity connection) =>
        connection.Type == ConnectionTypes.Mail && connection.Mode == ConnectionModes.Technical ? null
            : Results.Text($"Connection '{connection.Id}' is not a technical mail connection; only one has a scope Test.", "text/plain", statusCode: StatusCodes.Status400BadRequest);

    private object View(McpServerEntity connection, ConnectionScopeTestRecord test, bool current, string? reason)
    {
        var written = StepsFor(connection, test.State);
        return new
        {
            state = test.State, mailboxStatus = test.MailboxStatus, mailboxCode = test.MailboxCode, probeStatus = test.ProbeStatus,
            probeCode = test.ProbeCode, by = test.By, at = test.At, current, reason, steps = written?.Text, stepsRefusal = written?.Refusal,
        };
    }

    // 2026-12-21-09b1b: no_access needs the scope; unrestricted needs the tenant-wide grant gone, then the scope.
    private RequestSteps? StepsFor(McpServerEntity connection, string state)
    {
        var (client, mailbox) = (connection.ClientId ?? string.Empty, connection.Mailbox ?? string.Empty);
        if (state == ConnectionScopeStates.NoAccess) return steps.Scope(client, mailbox);
        if (state != ConnectionScopeStates.Unrestricted) return null;
        var (remove, scope) = (steps.Unrestricted(client), steps.Scope(client, mailbox));
        return remove.Text is null || scope.Text is null ? remove.Text is null ? remove : scope : new(remove.Text + scope.Text, null);
    }
}
