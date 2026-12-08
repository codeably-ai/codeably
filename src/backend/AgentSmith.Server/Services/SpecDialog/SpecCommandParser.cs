using System.Text.RegularExpressions;

namespace AgentSmith.Server.Services.SpecDialog;

/// <summary>
/// Parses the "/spec" chat command into a <see cref="SpecOpenCommand"/>.
/// Returns null for any text that is not a /spec command (normal chat).
/// <para>
/// 2026-09-22-2a86: the door, and nothing else. "list", "resume" and "fork" were spellings
/// only this parser built and only a person typed; the dashboard now resumes by a route, so
/// the first word after "/spec" is read as the project it always was for every other word.
/// </para>
/// <para>
/// 2026-12-07-a771d: <c>/spec [project [ticket] [text]]</c>. Words split on any whitespace; the second word is the
/// ticket only when it is shaped like one — 12, #12, ABC-12 — and everything after them, as written, is the first
/// message, so no typed word is dropped.
/// </para>
/// </summary>
public sealed class SpecCommandParser
{
    private static readonly Regex SpecPattern = new(
        @"^/spec(?:\s+(?<args>.*))?$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.Singleline);

    private static readonly Regex ArgumentsPattern = new(
        @"^(?<project>\S+)(?:\s+(?<ticket>#?(?:[0-9]+|[A-Za-z][A-Za-z0-9_]*-[0-9]+))(?=\s|$))?(?:\s+(?<text>.*))?$",
        RegexOptions.Compiled | RegexOptions.Singleline);

    public SpecCommand? Parse(string text)
    {
        var match = SpecPattern.Match(text.Trim());
        if (!match.Success) return null;

        var args = match.Groups["args"].Value.Trim();
        if (args.Length == 0) return new SpecOpenCommand(Project: null);

        var parts = ArgumentsPattern.Match(args);
        var ticket = parts.Groups["ticket"];
        var rest = parts.Groups["text"].Value.Trim();
        return new SpecOpenCommand(parts.Groups["project"].Value, TicketId: ticket.Success ? ticket.Value : null,
            Text: rest.Length > 0 ? rest : null);
    }
}
