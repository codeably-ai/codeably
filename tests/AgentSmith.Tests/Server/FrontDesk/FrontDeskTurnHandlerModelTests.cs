using AgentSmith.Application.Models;
using AgentSmith.Application.Services.FrontDesk;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Application.Services.Loop;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Services;
using FluentAssertions;
using Microsoft.Extensions.AI;
using Moq;

namespace AgentSmith.Tests.Server.FrontDesk;

/// <summary>2026-12-09-44e4b: a front-desk turn runs on the admin agent's primary model, not its scout model.</summary>
public sealed class FrontDeskTurnHandlerModelTests
{
    [Fact]
    public async Task FrontDeskTurn_RunsOnThePrimaryModel()
    {
        AgenticLoopRequest? asked = null;
        var loop = new Mock<IAgenticLoopRunner>();
        loop.Setup(l => l.RunAsync(It.IsAny<AgenticLoopRequest>(), It.IsAny<CancellationToken>()))
            .Callback<AgenticLoopRequest, CancellationToken>((request, _) => asked = request)
            .ReturnsAsync(new AgenticLoopResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "open")), TimeSpan.Zero));
        var handler = new FrontDeskTurnHandler(loop.Object, Mock.Of<IPromptCatalog>(p => p.Get(It.IsAny<string>()) == "body"),
            Mock.Of<IFrontDeskToolSurface>(s => s.Tools(It.IsAny<PipelineContext>()) == new List<AITool>()));
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.FrontDeskExchange, new FrontDeskExchange([], "Welche Agenten gibt es?"));

        await handler.ExecuteAsync(new FrontDeskTurnContext(pipeline, new ResolvedProject { Name = "@agent-smith" }), default);

        asked!.TaskType.Should().Be(TaskType.Primary);
    }
}
