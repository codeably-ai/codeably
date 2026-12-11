using System.Text.RegularExpressions;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.SpecDialog;

/// <summary>
/// 2026-12-11-470dc: a design turn's steps after a cursor as milestones — an agent started (the first step under its
/// name), an agent's conclusion (its "## Conclusion" line), a review verdict (BUILD / BUILD WITH CUTS / REFUSE), a draft
/// file written, edited or deleted, a question to the person. Reads and searches fold into one counted line, by the
/// dashboard's own name rules (condenseSteps.ts); a model call in flight and a step of any other tool are no line.
/// </summary>
public sealed partial class TurnMilestoneReader
{
    /// <summary>How many milestones one answer lists, the newest; the rest are counted. Five is what a person can be told
    /// in one glance — talk's "one to five lines" — and not a bound on what is read.</summary>
    public const int Shown = 5; // not a limit: how many lines are listed; the rest are counted in the answer, nothing is cut

    private const string Prefix = " › ";
    private const string Conclusion = "## Conclusion";

    public TurnMilestones Read(IReadOnlyList<TurnStep> steps, int? since)
    {
        ArgumentNullException.ThrowIfNull(steps);
        // The seq restarts every turn: a cursor past the newest step belongs to an earlier turn, so this one is read whole.
        var after = since is { } cursor && steps.Count > 0 && cursor <= steps.Max(s => s.Seq) ? cursor : 0;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var step in steps.Where(s => s.Seq <= after)) seen.Add(AgentOf(step) ?? string.Empty);
        var lines = new List<string>();
        var (reads, searches) = (0, 0);
        foreach (var step in steps.Where(s => s.Seq > after).OrderBy(s => s.Seq))
        {
            if (AgentOf(step) is { } agent && seen.Add(agent)) lines.Add($"{agent} started");
            var tool = ToolOf(step);
            if (step.Kind == "tool" && Search().IsMatch(tool)) searches++;
            else if (step.Kind == "tool" && Read().IsMatch(tool)) reads++;
            else if (LineOf(step, tool) is { } line) lines.Add(line);
        }
        var newest = steps.Count == 0 ? since ?? 0 : Math.Max(after, steps.Max(s => s.Seq));
        return new TurnMilestones([.. lines.TakeLast(Shown)], Math.Max(0, lines.Count - Shown), Tally(reads, searches), newest);
    }

    private static string? LineOf(TurnStep step, string tool) => step.Kind switch
    {
        "tool" when Write().Match(tool) is { Success: true } write => $"Draft file {Past(write.Value)}{Detail(step)}",
        "tool" when tool == "ask_human" => $"Asked the person{Detail(step)}",
        "model" when AgentOf(step) is { } agent && ConclusionOf(step.Detail) is { } said => $"{agent} concluded: {said}",
        "model" when AgentOf(step) is { } agent && Verdict().Match(step.Detail ?? "") is { Success: true } verdict =>
            $"{agent} review verdict: {verdict.Value}",
        _ => null,
    };

    private static string? AgentOf(TurnStep step)
    {
        var name = step.Name ?? string.Empty;
        var at = name.LastIndexOf(Prefix, StringComparison.Ordinal);
        return at > 0 ? name[..at] : null;
    }

    private static string ToolOf(TurnStep step)
    {
        var name = step.Name ?? string.Empty;
        var at = name.LastIndexOf(Prefix, StringComparison.Ordinal);
        return at < 0 ? name : name[(at + Prefix.Length)..];
    }

    private static string? ConclusionOf(string? detail)
    {
        var at = detail?.IndexOf(Conclusion, StringComparison.Ordinal) ?? -1;
        if (at < 0) return null;
        var rest = detail![(at + Conclusion.Length)..].Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return rest.Length > 0 ? rest[0] : null;
    }

    private static string Past(string verb) => verb switch { "write_" => "written", "edit_" => "edited", _ => "deleted" };

    private static string Detail(TurnStep step) => string.IsNullOrWhiteSpace(step.Detail) ? string.Empty : $": {step.Detail.Trim()}";

    private static string? Tally(int reads, int searches) =>
        reads + searches == 0 ? null : string.Join(" · ", new[]
        {
            reads > 0 ? $"{reads} {(reads == 1 ? "read" : "reads")}" : null,
            searches > 0 ? $"{searches} {(searches == 1 ? "search" : "searches")}" : null,
        }.OfType<string>());

    [GeneratedRegex("^(grep|search|find_)")]
    private static partial Regex Search();

    [GeneratedRegex("^(read_|list_)")]
    private static partial Regex Read();

    [GeneratedRegex("^(write_|edit_|delete_)")]
    private static partial Regex Write();

    [GeneratedRegex(@"\b(BUILD WITH CUTS|REFUSE|BUILD)\b")]
    private static partial Regex Verdict();
}
