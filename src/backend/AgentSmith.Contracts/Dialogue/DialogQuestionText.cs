using System.Text;

namespace AgentSmith.Contracts.Dialogue;

/// <summary>
/// 2026-12-07-77d3d: a question as plain text, for a surface that renders no option lists — a chat thread or a console.
/// A batch is its line followed by each question numbered, its choices beneath it and the recommended one marked, so
/// nothing asked is lost where it can only be answered in words. A single question is its text, as it always was.
/// </summary>
public static class DialogQuestionText
{
    public static string Plain(DialogQuestion question)
    {
        ArgumentNullException.ThrowIfNull(question);
        if (question.Batch is not { Count: > 0 } batch) return question.Text;
        var text = new StringBuilder(question.Text.TrimEnd());
        for (var i = 0; i < batch.Count; i++)
        {
            text.Append("\n\n").Append(i + 1).Append(". ").Append(batch[i].Text);
            var choices = batch[i].Choices ?? [];
            for (var c = 0; c < choices.Count; c++)
                text.Append("\n   - ").Append(Choice(choices[c], c == batch[i].RecommendedIndex));
        }
        return text.ToString();
    }

    private static string Choice(DialogChoice choice, bool recommended) =>
        choice.Label
        + (string.IsNullOrWhiteSpace(choice.Description) ? "" : $" — {choice.Description}")
        + (recommended ? " (recommended)" : "");
}
