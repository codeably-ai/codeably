using AgentSmith.Contracts.Models;

namespace AgentSmith.Infrastructure.Services.Security;

/// <summary>
/// Finds secrets the history's commits added. 2026-12-10-0e50d: walks the commits OLDEST first, so each secret is
/// reported once at the commit that first added it, with that commit's date and its age at scan time.
/// </summary>
public sealed class HistorySecretWalk(GitDiffSecretMatcher matcher, JwtLifetimeReader jwt)
{
    public List<HistoryFinding> Walk(
        IReadOnlyList<HistoryCommit> newestFirst, IReadOnlyList<CompiledPattern> patterns,
        HashSet<string> headContent, DateTimeOffset now, bool truncated)
    {
        var findings = new List<HistoryFinding>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var commit in newestFirst.Reverse())
            foreach (var (file, patch) in commit.Changes)
                foreach (var (line, content) in matcher.ExtractAddedLines(patch))
                    foreach (var pattern in patterns)
                    {
                        var match = pattern.Regex.Match(content);
                        if (match.Success && seen.Add(match.Value))
                            findings.Add(Finding(pattern, commit, file, line, match.Value, headContent, now, truncated));
                    }
        return findings;
    }

    private HistoryFinding Finding(
        CompiledPattern pattern, HistoryCommit commit, string file, int line, string secret,
        HashSet<string> headContent, DateTimeOffset now, bool truncated)
    {
        var stillInTree = headContent.Contains(secret);
        return new HistoryFinding(
            PatternId: pattern.Definition.Id, Severity: stillInTree ? "HIGH" : "CRITICAL", CommitHash: commit.Sha,
            File: file, Line: line, Title: pattern.Definition.Title,
            Description: stillInTree
                ? "Secret found in commit history and still present in working tree"
                : "Secret found in commit history but removed from working tree",
            MatchedText: matcher.MaskSecret(secret), StillInWorkingTree: stillInTree,
            Provider: pattern.Definition.Provider, RevokeUrl: pattern.Definition.RevocationUrl,
            Age: commit.CommittedAt is { } at ? new SecretAge(at, Math.Max(0, (now - at).Days), truncated) : null,
            Token: jwt.Read(secret));
    }
}
