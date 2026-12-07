using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Acts;

namespace AgentSmith.Server.Services.FrontDesk;

/// <summary>
/// 2026-12-06-d153d: runs one front-desk turn as a front-desk-turn pipeline run on the installation — run id,
/// transcript and cost like an admin turn — seeded with the thread's exchange, the message and who wrote it; answers
/// the reply the run collected, or the line saying it could not.
/// </summary>
internal sealed class FrontDeskTurn(IActRun runs, FrontDeskReplies replies)
{
    public async Task<string> AnswerAsync(FrontDeskCaller caller, FrontDeskExchange exchange)
    {
        var slot = new FrontDeskReplySlot();
        var seeds = new Dictionary<string, object>
        {
            [ContextKeys.FrontDeskReplySlot] = slot,
            [ContextKeys.FrontDeskExchange] = exchange,
            [ContextKeys.FrontDeskCaller] = caller,
        };
        var result = await runs.RunAsync(InstallationScope.Name, PipelinePresets.FrontDeskTurnName, seeds);
        return slot.Reply is { Length: > 0 } reply ? reply : replies.Failed(result.Message);
    }
}
