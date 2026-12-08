using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.ChatThreads;

/// <summary>2026-12-06-d153b: what a chat thread is told about its conversation, in chat markup and in English.</summary>
internal sealed class ChatThreadReplies
{
    private static readonly SpecDialogMarkup Chat = SpecDialogMarkup.ChatMrkdwn;

    public string NextMessageOpens(string project) => InstallationScope.Is(project)
        ? "Your next message here opens the codeably admin conversation."
        : $"Your next message here opens a Work it out conversation in {Chat.Bold(project)}.";

    /// <summary>2026-12-06-d153d: what open_conversation tells the front desk once the conversation is open.
    /// 2026-12-08-1ff0: it says the conversation runs HERE — "there" read as somewhere else.</summary>
    public string Opened(string project) => InstallationScope.Is(project)
        ? "The codeably admin conversation is open right here: keep writing in this chat and its replies appear here. It drafts a change as a proposal; nothing changes until you approve it."
        : $"A Work it out conversation in {Chat.Bold(project)} is open right here: keep writing in this chat, its replies appear here, and it is on the dashboard too.";

    /// <summary>2026-12-07-a771a: the admin conversation asked for by someone whose chat link does not hold the admin assistant.</summary>
    public string AdminOnly() =>
        "Changing codeably's configuration from chat needs the admin role on the sign-in this chat account is linked to. "
        + "If you hold it, revoke this chat account's token under Your identity and link again; otherwise ask an administrator.";

    /// <summary>2026-12-07-a771a: the admin conversation asked for outside a direct message.</summary>
    public string AdminInDirectMessage() =>
        "The codeably admin conversation opens only in a direct message with me, because it reads the whole installation. "
        + "Send me your request there.";

    /// <summary>2026-12-08-db59: a /spec or front-desk open naming a ticket the project's tracker does not return.</summary>
    public string UnknownTicket(string project, string ticketId) =>
        $"I can't find ticket {ticketId} in {Chat.Bold(project)}'s tracker, or the tracker can't be reached right now, so I "
        + $"didn't start a conversation. Check the number, or send /spec {project} without a ticket to talk about something new.";

    /// <summary>2026-12-08-db59: the same line whatever the ticket, so it says nothing about the project's tickets.</summary>
    public string NoProjectAccess(string project) =>
        $"You can't start a Work it out conversation in {Chat.Bold(project)}: your sign-in has no access to write there.";

    public string AlreadyLinked() =>
        "This thread already shows a Work it out conversation. Start another one with /spec in a new thread.";

    /// <summary>2026-12-07-a771a: a direct message is one thread for good, so it names what it shows and how to free it.</summary>
    public string AlreadyLinkedInDirectMessage(string project) =>
        $"Our direct chat already shows {Conversation(project)}, and it holds one conversation at a time: what you write "
        + "here goes to it. To start another one here, delete that conversation under Work it out on the dashboard.";

    private static string Conversation(string project) => InstallationScope.Is(project)
        ? "the codeably admin conversation" : $"a Work it out conversation in {Chat.Bold(project)}";

    public string NotOwner() => "This conversation belongs to someone else.";

    public string ApiOff() =>
        "Work it out from chat needs the dashboard API (its MCP and spec-dialog routes), which this installation does not run.";

    public string CannotLink() =>
        "Work it out from chat acts as your dashboard sign-in, and this installation cannot link a chat account to one. "
        + "Linking needs dashboard sign-in, a master key and a database on this installation; an administrator sets them up.";

    /// <summary>2026-12-07-a771b: an unlinked person on an installation with no dashboard address, where a link would live.</summary>
    public string NoLinkPage() =>
        "I can't connect your chat account to a dashboard sign-in yet: this installation has no dashboard address. "
        + "An administrator enters it in Settings > Workflow > Dialogue > Dashboard address; then send me another message.";

    public string Refused(string detail) => $"codeably refused that: {detail}";

    /// <summary>2026-12-06-d153e: a click on a run question the run no longer waits on.</summary>
    public string RunQuestionGone(string runId) =>
        $"Run `{runId}` no longer waits on that question: it was answered, or the run moved on.";

    public string Closed() => "The conversation this thread showed is closed. Send /spec to start a new one.";

    public string OnTheDashboard(string url) => $"This conversation is on the dashboard too: {Chat.Link("open it in codeably", url)}";

    public string FromElsewhere(string author, string where, string text) => $"{Chat.Italic($"{author} on {where}:")} {text}";
}
