namespace AgentSmith.Infrastructure.Services.Delegated;

/// <summary>
/// 2026-12-21-09b1b: Graph's refusal of a mailbox the token may not read — 403 with the code ErrorAccessDenied — as
/// <see cref="GraphMailClient"/> words it in a read's refusal, and so as the access log keeps it. The one place that
/// sentence is recognised, beside the one place it is written.
/// </summary>
public static class GraphMailRefusals
{
    public const string AccessDenied = "ErrorAccessDenied";

    /// <summary>The words <see cref="GraphMailClient"/> writes for a 403 ErrorAccessDenied.</summary>
    public static string Answered(int status, string code) => $"Graph answered {status} ({code})";

    public static bool IsAccessDenied(string? refusal) =>
        refusal?.Contains(Answered(403, AccessDenied), StringComparison.Ordinal) == true;
}
