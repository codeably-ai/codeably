namespace AgentSmith.Server.Models;

/// <summary>
/// 2026-12-06-d153e: the question id a run question's buttons carry in a chat thread — the run and its question, so a
/// click answers exactly that run however many bindings its thread holds, and a question the run no longer asks is
/// told apart. A run question's id never collides with a proposal card's: those are proposal ids.
/// </summary>
public sealed record ChatRunQuestionKey(string RunId, string QuestionId)
{
    private const string Prefix = "run-question|";
    private const char Separator = '|';

    public string Value => $"{Prefix}{RunId}{Separator}{QuestionId}";

    public static ChatRunQuestionKey? Parse(string? value)
    {
        if (value is null || !value.StartsWith(Prefix, StringComparison.Ordinal)) return null;
        var rest = value[Prefix.Length..];
        var cut = rest.IndexOf(Separator);
        return cut > 0 && cut < rest.Length - 1 ? new ChatRunQuestionKey(rest[..cut], rest[(cut + 1)..]) : null;
    }
}
