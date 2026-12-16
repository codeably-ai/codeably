using System.Text;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Scan;

/// <summary>
/// 2026-11-23-933dc: the explanation prompt of a blocked PoC verdict — each finding's rule, title, detail, file, line,
/// masked snippet and fix, never a file body and never a raw matched value. The rules have already decided; the model
/// only explains to the uploader why it blocked and how to fix it.
/// 2026-12-15-1de8a: masked one finding at a time and held to <c>pocs.scan.explain_max_chars</c>: blocking findings
/// first, then notes, each listed while it still fits; the rest are counted in a closing line that names the key.
/// </summary>
public sealed class PocScanPrompt
{
    private const int ClosingRoom = 200; // not a limit: room kept for the closing line that counts what was left out

    public PocScanPromptText For(string pocName, PocScanVerdict verdict, int maxChars, Func<string, string> mask)
    {
        ArgumentNullException.ThrowIfNull(verdict);
        ArgumentNullException.ThrowIfNull(mask);
        var prompt = new StringBuilder()
            .AppendLine($"The upload of the PoC '{pocName}' was blocked by deterministic scan rules. The verdict is final; you")
            .AppendLine("cannot change it. Explain to the person who uploaded it, in plain words, what each blocking finding")
            .AppendLine("means and exactly how to fix it, then say what the notes mean in one short paragraph. Values are")
            .AppendLine("masked as <secret at file:line>; never guess or repeat a value.")
            .AppendLine().AppendLine("Blocking findings:");
        var budget = maxChars - ClosingRoom;
        var omitted = verdict.Blocks.Count(finding => !TryAppend(prompt, mask(Entry(finding)), budget));
        prompt.AppendLine().AppendLine("Notes:");
        omitted += verdict.Notes.Count(finding => !TryAppend(prompt, mask(Entry(finding)), budget));
        if (omitted > 0)
            prompt.AppendLine().AppendLine($"{omitted} more finding(s) are not listed: the prompt is held to "
                + $"{PocScanConfig.ExplainMaxCharsKey} ({maxChars} characters). Say that they exist and that the revision page lists them "
                + $"(past {PocScanConfig.NotesPerRuleKey} notes of one rule, as a count).");
        return new PocScanPromptText(prompt.ToString(), omitted);
    }

    private static bool TryAppend(StringBuilder prompt, string entry, int budget)
    {
        if (prompt.Length + entry.Length > budget) return false;
        prompt.Append(entry);
        return true;
    }

    private static string Entry(PocScanFinding f) =>
        new StringBuilder()
            .AppendLine($"- [{f.Kind}] {f.RuleId}: {f.Title} at {f.File}{(f.Line is { } line ? $":{line}" : string.Empty)}")
            .AppendLine($"  detail: {f.Detail}")
            .AppendLine(f.MaskedSnippet is { } snippet ? $"  snippet: {snippet}" : "  snippet: (none)")
            .AppendLine(f.Fix is { } fix ? $"  fix: {fix}" : "  fix: (none given)")
            .ToString();
}

/// <summary>2026-12-15-1de8a: the masked prompt and how many findings it left out to stay within its budget.</summary>
public sealed record PocScanPromptText(string Text, int Omitted);
