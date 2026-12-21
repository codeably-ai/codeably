namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-12-20-7534c: the bounds the data layer puts on one read — codeably.yml's top-level <c>data_layer:</c> block. Each is
/// the operator's to set: <see cref="AgentRowLimit"/> bounds one answer's size in the model context (a connection may set
/// its own), <see cref="AppMaxRows"/> the memory one app response takes, <see cref="QueryTimeoutSeconds"/> the load one
/// query puts on the source. 2026-12-20-7534f: <see cref="AccessLogRetentionDays"/> bounds the access log's growth.
/// </summary>
public sealed class DataLayerConfig
{
    public const string Key = "data_layer";

    /// <summary>The most rows one agent call may ask for, where its connection sets no agent_row_limit.</summary>
    public int AgentRowLimit { get; set; } = 200;

    /// <summary>The most rows one app call may ask for.</summary>
    public int AppMaxRows { get; set; } = 1000;

    /// <summary>The seconds one query may run on the source before it is cancelled.</summary>
    public int QueryTimeoutSeconds { get; set; } = 30;

    /// <summary>2026-12-20-7534f: the days an access log entry is kept before the daily data-access-purge run deletes it.</summary>
    public int AccessLogRetentionDays { get; set; } = 365;

    /// <summary>What is wrong with these values, one sentence each; empty when nothing is.</summary>
    public IReadOnlyList<string> Problems()
    {
        var problems = new List<string>();
        if (AgentRowLimit <= 0)
            problems.Add($"{Key}.agent_row_limit is {AgentRowLimit}; it must be positive, because it bounds one answer's size in the model context");
        if (AppMaxRows <= 0)
            problems.Add($"{Key}.app_max_rows is {AppMaxRows}; it must be positive, because it bounds the memory one app response takes");
        if (QueryTimeoutSeconds <= 0)
            problems.Add($"{Key}.query_timeout_seconds is {QueryTimeoutSeconds}; it must be positive, because a query with no time to answer is never sent");
        if (AccessLogRetentionDays <= 0)
            problems.Add($"{Key}.access_log_retention_days is {AccessLogRetentionDays}; it must be positive, because an entry kept no day is never shown");
        return problems;
    }
}
