using System.Text;
using System.Text.RegularExpressions;
using AgentSmith.Contracts.Services;
using AgentSmith.Contracts.Specs;

namespace AgentSmith.Application.Services.DeployWatch;

/// <summary>
/// 2026-12-20-7534i: which spec a deploy shipped changed which files. Read from the first-parent commits between the previous
/// green version and this one: a merge or a squash is one pull request, and a spec's done file lands beside its code there,
/// so each spec it adds to specs/done is given the other files that commit changes. A done file alone in its commit (a
/// rebase-merge) leaves its spec unattributed; so does a version that is no ref, for every spec.
/// </summary>
public static partial class DeployWatchChanges
{
    /// <summary>The marker each commit's header line starts with in <see cref="LogArgs"/>' output.</summary>
    public const string CommitMarker = "@@";

    /// <summary>git log over the range, first parent only, a merge diffed against its first parent.</summary>
    public static IReadOnlyList<string> LogArgs(string previous, string version) =>
        ["log", "--first-parent", "--diff-merges=first-parent", "--name-status", $"--format={CommitMarker}%H", $"{previous}..{version}"];

    public static DeployWatchChangeSet Parse(string log)
    {
        var specs = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var alone = new List<string>();
        foreach (var commit in (log ?? string.Empty).Split(CommitMarker, StringSplitOptions.RemoveEmptyEntries))
        {
            var (added, others) = Files(commit);
            if (added.Count == 0) continue;
            if (others.Count == 0) { alone.AddRange(added.Where(a => !alone.Contains(a))); continue; }
            foreach (var spec in added)
                specs[spec] = [.. (specs.GetValueOrDefault(spec) ?? []).Union(others, StringComparer.Ordinal)];
        }
        return new DeployWatchChangeSet(specs.ToDictionary(p => p.Key, p => (IReadOnlyList<string>)p.Value),
            [.. alone.Where(a => !specs.ContainsKey(a))], null);
    }

    /// <summary>The spec id a specs/done file names, or null for any other path.</summary>
    public static string? DoneSpecOf(string path)
    {
        if (!path.StartsWith(SeriesPaths.Done + "/", StringComparison.Ordinal)) return null;
        var match = DoneFile().Match(SeriesPaths.FileName(path));
        return match.Success ? match.Groups["id"].Value : null;
    }

    private static (List<string> Added, List<string> Others) Files(string commit)
    {
        var (added, others) = (new List<string>(), new List<string>());
        foreach (var line in commit.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Skip(1))
        {
            var parts = line.Split('\t');
            if (parts.Length < 2) continue;
            var path = parts[^1];
            if (parts[0] == "A" && DoneSpecOf(path) is { } spec) added.Add(spec);
            else if (!path.StartsWith(ProjectMetaPaths.Root + "/", StringComparison.Ordinal)) others.Add(path);
        }
        return (added, others);
    }

    [GeneratedRegex(@"^(?<id>\d{4}-\d{2}-\d{2}-[0-9a-f]{4}[a-z]?|p\d{4,6}[a-z]?)(?:-[a-z0-9-]*)?\.yaml$")]
    private static partial Regex DoneFile();
}

/// <summary>2026-12-20-7534i: the files each shipped spec changed, the specs whose done file came alone, and why attribution
/// is off when it is (<see cref="Off"/> non-null).</summary>
public sealed record DeployWatchChangeSet(
    IReadOnlyDictionary<string, IReadOnlyList<string>> Specs, IReadOnlyList<string> Unattributed, string? Off)
{
    public static DeployWatchChangeSet AttributionOff(string why) => new(new Dictionary<string, IReadOnlyList<string>>(), [], why);

    public string Render()
    {
        if (Off is not null) return $"Attribution is off: {Off}";
        var text = new StringBuilder();
        foreach (var (spec, files) in Specs) text.Append($"- {spec}: {string.Join(", ", files)}\n");
        if (Specs.Count == 0) text.Append("No spec's done file was added in this range.\n");
        if (Unattributed.Count > 0)
            text.Append($"Unattributed (the done file came in a commit of its own): {string.Join(", ", Unattributed)}.\n");
        return text.ToString().TrimEnd();
    }
}
