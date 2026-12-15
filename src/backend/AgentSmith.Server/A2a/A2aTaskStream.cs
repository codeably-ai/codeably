using System.Runtime.CompilerServices;
using AgentSmith.Server.Mcp.Talk;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80b: the events after a stream's first Task — the conversation's view read over the loopback route once
/// per poll with the caller's credential and fed to a <see cref="A2aStreamFollower"/>, until it settles or idles. A read
/// that fails (an expired credential, a refusal) ends the stream with its JSON-RPC error; the request's abort ends it.
/// Milestones and a turn's question are seen only on the replica running the turn: its steps live in that process.
/// </summary>
internal sealed class A2aTaskStream(TalkRoutes routes, TurnMilestoneReader milestones, A2aTaskComposer composer, IA2aStreamClock clock)
{
    /// <summary>Follows the turn the message sent at <paramref name="mark"/> started (a send's), or — no mark — the turn
    /// the conversation is in now (a subscription's); <paramref name="awaiting"/> first waits for the transcript to grow
    /// past the mark.</summary>
    public async IAsyncEnumerable<A2aStreamEvent> FollowAsync(
        string id, string? authorization, TalkMark? mark, bool awaiting, int waitSeconds,
        [EnumeratorCancellation] CancellationToken ct)
    {
        var follower = new A2aStreamFollower(id, mark, awaiting, waitSeconds, clock, milestones, composer);
        while (!follower.Done)
        {
            await clock.PollAsync(ct);
            var (view, failure) = await ReadAsync(id, authorization, ct);
            if (failure is not null)
            {
                yield return failure;
                yield break;
            }
            foreach (var next in follower.Next(view!)) yield return next;
        }
    }

    private async Task<(TalkView? View, A2aStreamEvent? Failure)> ReadAsync(string id, string? authorization, CancellationToken ct)
    {
        try
        {
            return (await routes.ReadAsync(id, authorization, ct), null);
        }
        catch (TalkRouteRefusedException refused)
        {
            return (null, new A2aStreamEvent(null, A2aRefusals.Of(refused, id).Error));
        }
        catch (Exception unread) when (A2aMessageSender.IsUnread(unread))
        {
            return (null, new A2aStreamEvent(null, new A2aRpcError(A2aErrors.Internal,
                $"Internal error: conversation {id} could not be read, so this stream closes. Call GetTask for its state.")));
        }
    }
}
