using AgentSmith.Application.Services.Data;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Infrastructure.Services.Delegated;

namespace AgentSmith.Server.Services.Connections.Mail;

/// <summary>
/// 2026-12-21-09b1a: one read of a scope Test — a single message id of the mailbox (<c>$top=1</c>, <c>$select=id</c>) with the
/// app token, under data_layer.query_timeout_seconds — kept as Graph's status and code only, and written to the access log
/// (action test) before it counts. A read Graph did not answer, or whose log entry could not be written, is a failure.
/// </summary>
internal sealed class MailScopeRead(GraphMailClient graph, DataAccessRecorder recorder, DataLayerConfigSource config, ILogger<MailScopeRead> logger)
{
    private const string OneMessageId = "/messages?$top=1&$select=id";

    public async Task<(GraphStatus? Status, string? Failure)> ReadAsync(
        McpServerEntity connection, string mailbox, SecretInput token, DataCaller caller, CancellationToken ct)
    {
        var attempt = recorder.Begin(connection.Id, caller, DataAccessWords.Test, new { mailbox, top = 1 });
        GraphStatus? status = null;
        string? failure = null;
        try
        {
            status = await graph.StatusAsync(mailbox, OneMessageId, new DataSourceCall(config.Current().QueryTimeoutSeconds, token), connection.Id, ct);
        }
        catch (DataSourceException ex)
        {
            logger.LogInformation(ex, "Scope Test of connection {Connection} could not read a mailbox", connection.Id);
            failure = ex.Message;
        }
        var refusal = failure ?? (status!.Answered ? null : $"Graph answered {status.Status} ({status.Code ?? "unknown"}).");
        var unlogged = await recorder.RecordAsync(attempt, refusal, null, ct);
        return unlogged is null ? (status, failure) : (null, unlogged);
    }
}
