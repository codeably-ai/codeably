namespace AgentSmith.Contracts.Pocs;

/// <summary>
/// 2026-12-07-77d3c: where a revision's files come from — an uploaded ZIP (the stored archive) or a commit on the PoC's
/// own branch (git at the revision's sha). A revision written before the column existed is an upload.
/// </summary>
public static class PocRevisionSources
{
    public const string Upload = "upload";
    public const string Branch = "branch";

    /// <summary>Whether <paramref name="source"/> names the PoC's branch; null and anything else is an upload.</summary>
    public static bool IsBranch(string? source) => string.Equals(source, Branch, StringComparison.Ordinal);
}
