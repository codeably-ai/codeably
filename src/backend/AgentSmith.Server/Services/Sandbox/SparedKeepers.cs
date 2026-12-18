namespace AgentSmith.Server.Services.Sandbox;

/// <summary>
/// 2026-12-17-3524a: the kept PoC git sandboxes, by job id, ONE scan may not judge dead. <see cref="Unanswered"/> is what
/// an unreadable mark store yields: every keeper-labelled sandbox is spared this scan and judged again on the next.
/// </summary>
public sealed record SparedKeepers(IReadOnlySet<string> JobIds, bool SpareAll)
{
    /// <summary>Nothing is spared — what a scan with no keeper-labelled sandbox sees.</summary>
    public static SparedKeepers None { get; } = new(new HashSet<string>(StringComparer.Ordinal), false);

    /// <summary>The marks could not be read; every keeper-labelled sandbox is spared this scan.</summary>
    public static SparedKeepers Unanswered { get; } = new(new HashSet<string>(StringComparer.Ordinal), true);

    public static SparedKeepers Of(IEnumerable<string> jobIds) => new(new HashSet<string>(jobIds, StringComparer.Ordinal), false);

    public bool IsSpared(string jobId) => SpareAll || JobIds.Contains(jobId);
}
