using AgentSmith.Application.Services.Tools;
using AgentSmith.Contracts.Dialogue;

namespace AgentSmith.Application.Services.SpecDialog.Surface;

/// <summary>
/// 2026-12-07-023da: the user prompt's lines where the design turn writes its reply and names its conversation, by the
/// surface the turn was started on. A person's are the lines every turn carried before, byte for byte; an agent's say
/// the reply is what the counterpart reads, and that the reply and the name are in the language the counterpart
/// writes in, read from the text of its last message.
/// </summary>
public static class ReplySurfaceLines
{
    public const string PersonReply = "Write the reply text now — it is delivered verbatim to the chat thread.";

    public const string AgentReply =
        "Write the reply text now — it is what your counterpart reads. Write it in the language your counterpart writes "
        + "in, as the text of its last message shows, whatever its poster's name suggests; a name you give the "
        + "conversation is in that language too.";

    public const string PersonNameNote =
        "This conversation has no name yet. Before writing the reply, call " + NameConversationToolHost.Name
        + " once, in the language of this reply. It is not a source read: call it even when the answer needs no tool.";

    public const string AgentNameNote =
        "This conversation has no name yet. Before writing the reply, call " + NameConversationToolHost.Name
        + " once, in the language your counterpart writes in, as the text of its last message shows. It is not a source "
        + "read: call it even when the answer needs no tool.";

    public static string Reply(TurnSurface surface) => surface == TurnSurface.Agent ? AgentReply : PersonReply;

    public static string NameNote(TurnSurface surface) => surface == TurnSurface.Agent ? AgentNameNote : PersonNameNote;
}
