using AgentSmith.Application.Models;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-12-06-d153d: hands the front desk's reply back to the runner that posts it. A desk proposes nothing, so unlike
/// CollectSpecDialogReply there is no outcome — only the text, and a turn that wrote none failed.
/// </summary>
public sealed class CollectFrontDeskReplyHandler : ICommandHandler<CollectFrontDeskReplyContext>
{
    public Task<CommandResult> ExecuteAsync(CollectFrontDeskReplyContext context, CancellationToken cancellationToken)
    {
        if (!context.Pipeline.TryGet<FrontDeskReplySlot>(ContextKeys.FrontDeskReplySlot, out var slot) || slot is null)
            return Task.FromResult(CommandResult.Fail(
                $"A front-desk run has no reply slot — the runner must seed ContextKeys.{nameof(ContextKeys.FrontDeskReplySlot)}."));
        var answer = context.Pipeline.TryGet<string>(ContextKeys.MasterAnswer, out var a) ? a : null;
        if (string.IsNullOrWhiteSpace(answer))
            return Task.FromResult(CommandResult.Fail("The front desk produced no reply text."));
        slot.Reply = answer;
        return Task.FromResult(CommandResult.Ok("Front-desk reply collected"));
    }
}
