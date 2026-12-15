using System.Globalization;
using System.Text.Json.Nodes;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80a: a ListTasks as read — the contextId and status filters (TASK_STATE_UNSPECIFIED is none), the page size (50 unless named, 1 to 100),
/// the page token, historyLength, statusTimestampAfter and includeArtifacts.
/// </summary>
internal sealed record A2aListRequest(
    string? ContextId, string? Status, int PageSize, A2aListCursor? After, int? HistoryLength,
    DateTimeOffset? StatusAfter, bool IncludeArtifacts)
{
    private const int DefaultPageSize = 50; // not a limit: A2A's page when a caller names none
    private const int MaxPageSize = 100; // not a limit: A2A's own page-size bound (specification §6.5), not ours to set

    private const string Unspecified = "TASK_STATE_UNSPECIFIED"; // proto's zero value: no status filter

    public static A2aListRequest Read(JsonObject parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        var status = A2aParams.Text(parameters, "status", "status") is { } named && named != Unspecified ? named : null;
        if (status is not null && !A2aTaskStates.All.Contains(status))
            throw A2aErrors.Params($"status is one of: {string.Join(", ", A2aTaskStates.All)}.");
        var size = A2aParams.Count(parameters, "pageSize", "pageSize") ?? DefaultPageSize;
        if (size is < 1 or > MaxPageSize) throw A2aErrors.Params($"pageSize is between 1 and {MaxPageSize}, got {size}.");
        var token = A2aParams.Text(parameters, "pageToken", "pageToken");
        return new A2aListRequest(
            A2aParams.Text(parameters, "contextId", "contextId"), status, size,
            token is null ? null : A2aListCursor.Decode(token),
            A2aParams.Count(parameters, "historyLength", "historyLength"),
            Timestamp(A2aParams.Text(parameters, "statusTimestampAfter", "statusTimestampAfter")),
            A2aParams.Flag(parameters, "includeArtifacts", "includeArtifacts"));
    }

    private static DateTimeOffset? Timestamp(string? text) =>
        text is null ? null
        : DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at) ? at
        : throw A2aErrors.Params("statusTimestampAfter is an ISO 8601 timestamp, such as 2026-12-15T10:00:00Z.");
}
