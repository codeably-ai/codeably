namespace AgentSmith.Infrastructure.Persistence.Entities;

/// <summary>
/// 2026-12-20-7534f: one entry of the access log — a data-layer read or a connection call in a run, answered or refused.
/// Written before the answer leaves the server; kept when its run or PoC is deleted, until
/// data_layer.access_log_retention_days has passed.
/// </summary>
public sealed class DataAccessEntry : EntityBase
{
    public long Id { get; set; }

    public long AtTicks { get; set; }

    public string Connection { get; set; } = string.Empty;

    public string? Environment { get; set; }

    /// <summary>agent | app (DataAccessWords).</summary>
    public string CallerKind { get; set; } = string.Empty;

    public string? Principal { get; set; }

    public string? PersonName { get; set; }

    public string? RunId { get; set; }

    public long? PocId { get; set; }

    public string? Project { get; set; }

    public string? AgentId { get; set; }

    /// <summary>describe | query | call.</summary>
    public string Action { get; set; } = string.Empty;

    /// <summary>The DataQuery or tool call as it was sent; null for a describe.</summary>
    public string? QueryJson { get; set; }

    public int? RowCount { get; set; }

    /// <summary>answered | refused.</summary>
    public string Outcome { get; set; } = string.Empty;

    public string? Refusal { get; set; }

    /// <summary>Review fix 2026-12-21 (09b1b): the connector's structured refusal code (GraphMailRefusals.MailboxAccessDenied),
    /// what a caller matches instead of the refusal's words.</summary>
    public string? RefusalCode { get; set; }

    public long DurationMs { get; set; }
}
