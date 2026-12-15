using System.Text.Json.Nodes;
using AgentSmith.Server.Mcp.Talk;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80a: a conversation's view as an A2A task. The status message is codeably's side of what the caller
/// waits on — the question, or the replies, and a data part {proposalId, openQuestions} when a draft is offered; history
/// is the transcript, its last historyLength turns (0 leaves it out, none sends all).
/// </summary>
internal sealed class A2aTaskComposer
{
    internal const string TakenOverText =
        "A person took this conversation over in the dashboard, so it goes on there. Send a message without a taskId "
        + "to open a new conversation.";

    public A2aTask Of(
        string id, TalkView view, TalkMark? sent, int? historyLength, IReadOnlyList<A2aArtifact>? artifacts,
        string? statusText = null)
    {
        ArgumentNullException.ThrowIfNull(view);
        var state = A2aTaskState.Of(view, sent);
        var parts = statusText is not null ? [A2aPart.OfText(statusText)] : StatusParts(state, view, sent);
        var message = parts.Count == 0 ? null
            : new A2aMessage($"{id}:status:{view.Transcript.Count}", A2aTaskStates.RoleAgent, parts, id, id);
        var timestamp = view.LastActivityAt is { } at ? A2aJson.Timestamp(at) : null;
        return new A2aTask(id, id, new A2aTaskStatus(state, message, timestamp), artifacts, History(id, view, historyLength));
    }

    /// <summary>2026-12-15-4d80b: a streamed send's first Task — SUBMITTED while the conversation is not open, WORKING
    /// once it is: the turn the message starts has not answered yet, and an earlier reply is not its answer. It carries
    /// no history: the message may not be stored yet; GetTask reads it.</summary>
    public A2aTask Started(string id, TalkView? view) =>
        new(id, id, new A2aTaskStatus(view is { Open: false } ? A2aTaskStates.Submitted : A2aTaskStates.Working));

    private static IReadOnlyList<A2aPart> StatusParts(string state, TalkView view, TalkMark? sent)
    {
        if (state == A2aTaskStates.Canceled) return [A2aPart.OfText(TakenOverText)];
        if (state != A2aTaskStates.InputRequired) return [];
        List<A2aPart> parts = view.Asking(sent) is { } asked
            ? [A2aPart.OfText(asked)]
            : [.. view.Replies(sent).Select(A2aPart.OfText)];
        if (view.ProposalId is { } proposal)
            parts.Add(A2aPart.OfData(new JsonObject
            {
                ["proposalId"] = proposal,
                ["openQuestions"] = new JsonArray([.. view.OpenQuestions.Select(q => (JsonNode)q)]),
            }));
        return parts;
    }

    private static IReadOnlyList<A2aMessage>? History(string id, TalkView view, int? historyLength)
    {
        if (historyLength == 0 || view.Transcript.Count == 0) return null;
        var skip = historyLength is { } length ? Math.Max(0, view.Transcript.Count - length) : 0;
        return
        [
            .. view.Transcript.Select((turn, index) => new A2aMessage($"{id}:{index}",
                turn.IsAssistant ? A2aTaskStates.RoleAgent : A2aTaskStates.RoleUser, [A2aPart.OfText(turn.Text)], id, id))
                .Skip(skip),
        ];
    }
}
