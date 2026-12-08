using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs.Chat;
using AgentSmith.Contracts.Commands;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>2026-12-07-77d3f: opens a PoC conversation's turn (<see cref="PocBuildCheckout"/>). What cannot be opened is
/// said by the tools that need it; the step never fails the turn on it.</summary>
public sealed class PocBuildCheckoutHandler(PocBuildCheckout checkout) : ICommandHandler<PocBuildCheckoutContext>
{
    public async Task<CommandResult> ExecuteAsync(PocBuildCheckoutContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!context.Pipeline.TryGet<PocBuildTurn>(ContextKeys.PocBuildTurn, out var turn) || turn is null)
            return CommandResult.Fail("A poc-build turn needs the turn its runner seeds; none was found.");
        turn.Project = context.Project;
        return CommandResult.Ok(await checkout.OpenAsync(turn, cancellationToken));
    }
}
