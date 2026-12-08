using System.Text.RegularExpressions;

namespace AgentSmith.Server.Services.ChatThreads;

/// <summary>
/// 2026-12-08-c513b: the model's CommonMark as Slack mrkdwn. Slack shows <c>**bold**</c>, <c>[text](url)</c> and
/// <c># heading</c> literally; it bolds <c>*x*</c>, links <c>&lt;url|text&gt;</c> and has no headings. Only text known
/// to be the model's comes here: the framework's own lines are already composed in chat mrkdwn (SpecDialogMarkup), and
/// converting those would turn their bold into italics. Fenced blocks and inline code are left as written.
/// </summary>
public static partial class SlackMrkdwn
{
    private const char Bold = '\u0002';
    private const char Kept = '\u0003';
    private const string Fence = "```";

    /// <summary>The text with CommonMark emphasis, links, headings and '* ' bullets in Slack's shapes.</summary>
    public static string FromCommonMark(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        // The two marks the conversion sets aside text with never come from the model.
        var lines = text.Replace(Bold.ToString(), string.Empty, StringComparison.Ordinal)
            .Replace(Kept.ToString(), string.Empty, StringComparison.Ordinal).Split('\n');
        var inFence = false;
        for (var i = 0; i < lines.Length; i++)
        {
            if (OpensOrClosesFence(lines[i])) inFence = !inFence;
            else if (!inFence) lines[i] = Line(lines[i]);
        }
        return string.Join('\n', lines);
    }

    // A fence on one line (```code```) opens nothing; it is inline code.
    private static bool OpensOrClosesFence(string line)
    {
        var trimmed = line.Trim();
        return trimmed.StartsWith(Fence, StringComparison.Ordinal)
            && !(trimmed.Length > 2 * Fence.Length && trimmed.EndsWith(Fence, StringComparison.Ordinal));
    }

    private static string Line(string line)
    {
        if (HeadingPattern().Match(line) is { Success: true } heading)
            return $"*{Inline(heading.Groups["text"].Value.Replace("**", string.Empty, StringComparison.Ordinal), bold: false)}*";
        if (BulletPattern().Match(line) is { Success: true } bullet)
            return $"{bullet.Groups["indent"].Value}• {Inline(bullet.Groups["rest"].Value, bold: true)}";
        return Inline(line, bold: true);
    }

    // Code spans and converted links are set aside first, so no emphasis rule reaches into them.
    private static string Inline(string text, bool bold)
    {
        var kept = new List<string>();
        string Keep(string s) { kept.Add(s); return $"{Kept}{kept.Count - 1}{Kept}"; }
        text = CodePattern().Replace(text, m => Keep(m.Value));
        text = LinkPattern().Replace(text, m => SafeLink(m.Groups["url"].Value, m.Groups["text"].Value) is { } link
            ? Keep(link) : m.Value);
        text = BareUrlPattern().Replace(text, m => Keep(m.Value));
        text = Emphasis(text, bold);
        return KeptPattern().Replace(text, m => kept[int.Parse(m.Groups["n"].Value, System.Globalization.CultureInfo.InvariantCulture)]);
    }

    private static string Emphasis(string text, bool bold)
    {
        text = DoubleStarPattern().Replace(text, m => bold ? $"{Bold}{m.Groups["x"].Value}{Bold}" : m.Groups["x"].Value);
        text = DoubleUnderscorePattern().Replace(text, m => bold ? $"{Bold}{m.Groups["x"].Value}{Bold}" : m.Groups["x"].Value);
        text = StarItalicPattern().Replace(text, "_${x}_");
        text = StrikePattern().Replace(text, "~${x}~");
        return text.Replace(Bold, '*');
    }

    // A url that could end the link early, or one that is not a web or mail address, stays as the model wrote it. A
    // label that reads as an address is no label: the reader is shown where the link goes instead.
    private static string? SafeLink(string url, string label)
    {
        if (!SafeUrlPattern().IsMatch(url) || label.Contains('<', StringComparison.Ordinal)
            || label.Contains('>', StringComparison.Ordinal)) return null;
        var shown = Emphasis(label, bold: true);
        return shown.Length == 0 || AddressPattern().IsMatch(label) ? $"<{url}>" : $"<{url}|{shown}>";
    }

    [GeneratedRegex(@"^\s{0,3}#{1,6}\s+(?<text>.+?)\s*#*\s*$")]
    private static partial Regex HeadingPattern();

    [GeneratedRegex(@"^(?<indent>\s*)\*\s+(?<rest>.*)$")]
    private static partial Regex BulletPattern();

    [GeneratedRegex(@"(`+)[^`].*?\1")]
    private static partial Regex CodePattern();

    [GeneratedRegex(@"\[(?<text>[^\[\]]*)\]\((?<url>[^()\s]*)\)")]
    private static partial Regex LinkPattern();

    [GeneratedRegex(@"(?:https?://|mailto:)[^\s<>|()\[\]]+", RegexOptions.IgnoreCase)]
    private static partial Regex BareUrlPattern();

    [GeneratedRegex(@"(?:[a-z][a-z0-9+.-]*://|mailto:|www\.|[\w-]+\.[a-z]{2,}\b)", RegexOptions.IgnoreCase)]
    private static partial Regex AddressPattern();

    [GeneratedRegex(@"^(?:https?://|mailto:)[^\s<>|]+$", RegexOptions.IgnoreCase)]
    private static partial Regex SafeUrlPattern();

    [GeneratedRegex(@"\u0003(?<n>\d+)\u0003")]
    private static partial Regex KeptPattern();

    [GeneratedRegex(@"\*\*(?=\S)(?<x>.+?)(?<=\S)\*\*")]
    private static partial Regex DoubleStarPattern();

    [GeneratedRegex(@"(?<![\w_])__(?=\S)(?<x>.+?)(?<=\S)__(?![\w_])")]
    private static partial Regex DoubleUnderscorePattern();

    [GeneratedRegex(@"(?<![\*\w])\*(?=[^\s*])(?<x>[^*]+?)(?<=\S)\*(?![\*\w])")]
    private static partial Regex StarItalicPattern();

    [GeneratedRegex(@"~~(?=\S)(?<x>.+?)(?<=\S)~~")]
    private static partial Regex StrikePattern();
}
