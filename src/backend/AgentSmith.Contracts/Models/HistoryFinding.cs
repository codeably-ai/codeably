namespace AgentSmith.Contracts.Models;

/// <summary>
/// A secret found in git commit history.
/// </summary>
public sealed record HistoryFinding(
    string PatternId,
    string Severity,
    string CommitHash,
    string File,
    int Line,
    string Title,
    string Description,
    string? MatchedText,
    bool StillInWorkingTree,
    string? Provider = null,
    string? RevokeUrl = null,
    SecretAge? Age = null, // 2026-12-10-0e50d: the oldest commit that added it, and its age
    TokenLifetime? Token = null) // 2026-12-10-0e50d: a matched JWT's own lifetime
{
    /// <summary>2026-12-10-0e50d: the description, then the secret's age in history and a JWT's own lifetime.</summary>
    public string Facts() =>
        string.Join("; ", new[] { Description, Age?.Describe(), Token?.Describe() }.Where(p => !string.IsNullOrEmpty(p)));
}
