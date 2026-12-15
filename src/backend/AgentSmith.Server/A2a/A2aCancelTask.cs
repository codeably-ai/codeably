using AgentSmith.Server.Mcp.Talk;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80a: CancelTask deletes the conversation over its delete route — for good, transcript and all, so a
/// later GetTask is TaskNotFound. While a turn runs the route refuses (409): not cancelable. The route answers 204 alike
/// to a caller who does not own the conversation, so the view is read again: still open means only its owner can cancel.
/// Only a conversation an agent leads is the agent's to cancel: one a person leads, or that no agent has written in, is
/// not cancelable (a canceled task, led by the page, among them) and is never deleted.
/// </summary>
internal sealed class A2aCancelTask(A2aConversationTasks tasks, TalkRoutes routes) : IA2aMethod
{
    public string Name => "CancelTask";

    public async Task<object> InvokeAsync(A2aCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);
        var id = A2aParams.RequiredText(call.Params, "id");
        var view = await tasks.OpenViewAsync(id, call.Authorization, ct);
        if (view.LedBy != DialogWriterClaims.Agent) throw A2aErrors.NotCancelable(id, "only a conversation an agent leads can be canceled; a person leads this one, or nobody has written in it yet");
        await DeleteAsync(id, view.SessionId ?? throw A2aErrors.NotFound(id), call.Authorization, ct);
        if ((await tasks.ViewAsync(id, call.Authorization, ct)).Open)
            throw A2aErrors.NotCancelable(id, "only its owner can cancel it");
        return new A2aTask(id, id, new A2aTaskStatus(A2aTaskStates.Canceled));
    }

    private async Task DeleteAsync(string id, string session, string? authorization, CancellationToken ct)
    {
        try
        {
            await routes.SendAsync(A2aBindings.Delete, authorization, ct, (A2aBindings.Session, session));
        }
        catch (TalkRouteRefusedException refused) when (refused.Answer.Status == StatusCodes.Status409Conflict)
        {
            throw A2aErrors.NotCancelable(id, "a turn runs in it; cancel it once the turn has answered");
        }
        catch (TalkRouteRefusedException refused)
        {
            throw A2aRefusals.Of(refused, id);
        }
    }
}
