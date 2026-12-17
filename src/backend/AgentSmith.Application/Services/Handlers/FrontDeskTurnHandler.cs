using AgentSmith.Contracts.Runs;
using AgentSmith.Application.Models;
using AgentSmith.Application.Services.FrontDesk;
using AgentSmith.Application.Services.Loop;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-12-06-d153d: one turn of the chat front desk. Its master is embedded in the server, its tools are the server's
/// (<see cref="IFrontDeskToolSurface"/>), and it runs on the admin agent's primary model: choosing between answering and
/// opening a conversation is a routing decision, and on the scout model the desk announced the tool call instead of
/// making it (2026-12-09-44e4b). The reply goes to CollectFrontDeskReply.
/// </summary>
public sealed class FrontDeskTurnHandler(IAgenticLoopRunner loopRunner, IPromptCatalog prompts, IFrontDeskToolSurface surface)
    : ICommandHandler<FrontDeskTurnContext>
{
    public async Task<CommandResult> ExecuteAsync(FrontDeskTurnContext context, CancellationToken cancellationToken)
    {
        var pipeline = context.Pipeline;
        if (!pipeline.TryGet<FrontDeskExchange>(ContextKeys.FrontDeskExchange, out var exchange) || exchange is null)
            return CommandResult.Fail("A front-desk turn has no message — the front-desk turn runner must seed it.");
        var agent = context.Project.Agent;
        var request = new AgenticLoopRequest(agent, ModelRoleUses.FrontDesk.Role, prompts.Get(PipelinePresets.FrontDeskMaster),
            FrontDeskTurnPrompt.Build(exchange), surface.Tools(pipeline), Name: "front-desk")
        {
            MaxIterations = agent.DialogMasterLoopIterations,
        };
        var result = await loopRunner.RunAsync(request, cancellationToken);
        PipelineCostTracker.GetOrCreate(pipeline).Track(result.Response);
        pipeline.Set(ContextKeys.MasterAnswer, result.Response.AnswerText());
        pipeline.Set(ContextKeys.MasterSkillName, PipelinePresets.FrontDeskMaster);
        return CommandResult.Ok("Front desk answered");
    }
}
