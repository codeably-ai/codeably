namespace AgentSmith.Contracts.Models;

/// <summary>
/// A finding from static pattern scanning (regex-based).
/// </summary>
public sealed record PatternFinding(
    string PatternId,
    string Category,
    string Severity,
    int Confidence,
    string File,
    int Line,
    string Title,
    string Description,
    string? Cwe,
    string? MatchedText,
    string? Provider = null,
    string? RevokeUrl = null,
    TokenLifetime? Token = null) // 2026-12-10-0e50d: a matched JWT's own lifetime
{
    /// <summary>2026-12-10-0e50d: the description, then a matched JWT's own lifetime.</summary>
    public string Facts() => Token is null ? Description : $"{Description}; {Token.Describe()}";
}
