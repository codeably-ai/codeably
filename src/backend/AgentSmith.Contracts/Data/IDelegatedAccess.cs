namespace AgentSmith.Contracts.Data;

/// <summary>
/// 2026-12-20-7534d: whether a delegated connection may serve one PoC's app for one person — they hold a live grant over
/// it and consented that this PoC reads it with their access. Never silent: a grant alone serves no PoC. A scope per question.
/// </summary>
public interface IDelegatedAccess
{
    /// <summary>Null when the person may be served; otherwise the sentence why not.</summary>
    Task<string?> RefusalAsync(string principal, string connection, long pocId, CancellationToken ct);
}
