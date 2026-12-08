using System.Text.RegularExpressions;

namespace AgentSmith.Server.Services.ChatThreads;

/// <summary>2026-12-08-8126b: what a chat message asking to end the conversation its thread shows is.</summary>
internal enum ChatEndWord
{
    None,
    /// <summary>A message that is only "end" or "beenden".</summary>
    Word,
    /// <summary>"/spec end" — the command, answered even where the thread shows nothing.</summary>
    Command,
}

/// <summary>
/// 2026-12-08-8126b: the words that end a chat thread's conversation — the whole message, any case, trailing "." or "!"
/// allowed. Read in the chat window only: the shared /spec parser keeps reading "/spec end" on the dashboard as before.
/// </summary>
internal static partial class ChatEndWords
{
    public static ChatEndWord Of(string? text)
    {
        var match = Pattern().Match(text ?? string.Empty);
        if (!match.Success) return ChatEndWord.None;
        return match.Groups["command"].Success ? ChatEndWord.Command : ChatEndWord.Word;
    }

    [GeneratedRegex(@"^\s*(?<command>/spec\s+)?(?:end|beenden)\s*[.!]*\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex Pattern();
}
