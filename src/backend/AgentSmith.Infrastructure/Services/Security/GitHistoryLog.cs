using System.Globalization;

namespace AgentSmith.Infrastructure.Services.Security;

/// <summary>
/// Parses `git log -p --format=__COMMIT__%n%H%n%cI` output into commits, newest first as git prints them. Each chunk
/// starts with the sha, then the ISO commit date (2026-12-10-0e50d), then zero or more `diff --git` blocks.
/// </summary>
public sealed class GitHistoryLog
{
    public const string Format = "--format=__COMMIT__%n%H%n%cI";

    public IReadOnlyList<HistoryCommit> Parse(string rawLog)
    {
        var commits = new List<HistoryCommit>();
        foreach (var chunk in rawLog.Split(["__COMMIT__\n"], StringSplitOptions.RemoveEmptyEntries))
        {
            var lines = chunk.Split('\n', 3);
            var sha = lines[0].Trim();
            if (sha.Length == 0 || lines.Length < 2) continue;
            var committedAt = DateTimeOffset.TryParse(lines[1].Trim(), CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var at) ? at : (DateTimeOffset?)null;
            commits.Add(new HistoryCommit(sha, committedAt, SplitDiffs(lines.Length > 2 ? lines[2] : string.Empty)));
        }
        return commits;
    }

    private static List<(string File, string Patch)> SplitDiffs(string body)
    {
        var diffs = new List<(string, string)>();
        foreach (var part in body.Split(["diff --git "], StringSplitOptions.RemoveEmptyEntries))
        {
            var newlineIdx = part.IndexOf('\n');
            if (newlineIdx < 0) continue;
            var path = ExtractPathFromDiffHeader(part[..newlineIdx]);
            if (path is not null) diffs.Add((path, part[(newlineIdx + 1)..]));
        }
        return diffs;
    }

    // Header format: "a/path/to/file b/path/to/file"
    private static string? ExtractPathFromDiffHeader(string header)
    {
        var space = header.IndexOf(" b/", StringComparison.Ordinal);
        return space > 2 ? header[2..space] : null;
    }
}
