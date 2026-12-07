using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.ChatThreads;

/// <summary>2026-12-06-d153b: what a chat thread is told about its conversation, in chat markup and in English.</summary>
internal sealed class ChatThreadReplies
{
    private static readonly SpecDialogMarkup Chat = SpecDialogMarkup.ChatMrkdwn;

    public string NextMessageOpens(string project) =>
        $"Your next message here opens a Work it out conversation in {Chat.Bold(project)}.";

    public string AlreadyLinked() =>
        "This thread already shows a Work it out conversation. Start another one with /spec in a new thread.";

    public string NotOwner() => "This conversation belongs to someone else.";

    public string ApiOff() =>
        "Work it out from chat needs the dashboard API (its MCP and spec-dialog routes), which this installation does not run.";

    public string CannotLink() =>
        "Work it out from chat acts as your dashboard sign-in, and this installation cannot link a chat account to one.";

    public string Refused(string detail) => $"codeably refused that: {detail}";

    public string Closed() => "The conversation this thread showed is closed. Send /spec to start a new one.";

    public string OnTheDashboard(string url) => $"This conversation is on the dashboard too: {Chat.Link("open it in codeably", url)}";

    public string FromElsewhere(string author, string where, string text) => $"{Chat.Italic($"{author} on {where}:")} {text}";
}
