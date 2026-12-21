using System.Security.Claims;
using AgentSmith.Application.Services.Data;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Server.Services.Connections.Mail;

/// <summary>
/// 2026-12-21-09b1a: POST /api/config/mcp-servers/{id}/test runs a technical mail connection's scope Test as the caller and
/// answers its outcome; GET answers the last one (null when none) and whether it still holds the connection's fingerprint.
/// connections.write.
/// </summary>
internal sealed class MailScopeTestRoute(IConfigStore store, MailScopeTest tests, IConnectionScopeTests stored, MailScopeFingerprint fingerprints)
{
    public async Task<IResult> RunAsync(string id, ClaimsPrincipal user, CancellationToken ct)
    {
        if (Find(id) is not { } connection) return Results.NotFound();
        if (NotTestable(connection) is { } refusal) return refusal;
        var outcome = await tests.RunAsync(connection, ConnectionGrants.OwnerOf(user), ct);
        return Results.Ok(View(outcome.Test, true, outcome.Reason));
    }

    public async Task<IResult> LatestAsync(string id, CancellationToken ct)
    {
        if (Find(id) is not { } connection) return Results.NotFound();
        if (NotTestable(connection) is { } refusal) return refusal;
        var test = await stored.LatestAsync(connection.Id, ct);
        return Results.Ok(new { test = test is null ? null : View(test, test.Fingerprint == fingerprints.Of(connection), null) });
    }

    private McpServerEntity? Find(string id) => store.GetMcpServers().FirstOrDefault(c => ConfigNames.AreSame(c.Id, id));

    private static IResult? NotTestable(McpServerEntity connection) =>
        connection.Type == ConnectionTypes.Mail && connection.Mode == ConnectionModes.Technical ? null
            : Results.Text($"Connection '{connection.Id}' is not a technical mail connection; only one has a scope Test.", "text/plain", statusCode: StatusCodes.Status400BadRequest);

    private static object View(ConnectionScopeTestRecord test, bool current, string? reason) => new
    {
        state = test.State, mailboxStatus = test.MailboxStatus, mailboxCode = test.MailboxCode, probeStatus = test.ProbeStatus,
        probeCode = test.ProbeCode, by = test.By, at = test.At, current, reason,
    };
}
