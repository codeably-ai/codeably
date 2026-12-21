namespace AgentSmith.Infrastructure.Services.Delegated;

/// <summary>
/// 2026-12-21-09b1b: Graph's refusal of a mailbox the token may not read — 403 with the code ErrorAccessDenied — as
/// <see cref="GraphMailClient"/> words it in a read's refusal. Review fix 2026-12-21: recognised by the structured code
/// <see cref="MailboxAccessDenied"/> the client sets on the refusal and the access log keeps, never by the refusal's
/// words, which a caller's own text can contain.
/// </summary>
public static class GraphMailRefusals
{
    public const string AccessDenied = "ErrorAccessDenied";

    /// <summary>The refusal code of a 403 ErrorAccessDenied, on the read's answer and its access log entry.</summary>
    public const string MailboxAccessDenied = "graph_mailbox_access_denied";

    /// <summary>The words <see cref="GraphMailClient"/> writes for a refused read.</summary>
    public static string Answered(int status, string code) => $"Graph answered {status} ({code})";

    /// <summary>The structured code of Graph's answer: <see cref="MailboxAccessDenied"/> for 403 ErrorAccessDenied, else none.</summary>
    public static string? CodeOf(int status, string code) =>
        status == 403 && string.Equals(code, AccessDenied, StringComparison.OrdinalIgnoreCase) ? MailboxAccessDenied : null;

    public static bool IsAccessDenied(string? refusalCode) => string.Equals(refusalCode, MailboxAccessDenied, StringComparison.Ordinal);
}
