using AgentSmith.Application.Services.Connections;
using AgentSmith.Application.Services.Investigation;
using AgentSmith.Application.Services.Tools;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Tests.RunConnections;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.Investigations;

/// <summary>2026-12-20-7534h: investigate is offered on every design turn and says why when it cannot act — a poster without
/// runs.control, a project with no connection the investigate run's agent may read — and answers the running run's id while
/// one is out; nothing is launched in any of those cases.</summary>
public sealed class InvestigateToolHostTests
{
    private readonly Mock<IInvestigationLauncher> _launcher = new();

    public InvestigateToolHostTests() => _launcher.Setup(l => l.AgentOf("p")).Returns(("coder", "claude"));

    [Fact]
    public async Task InvestigateToolHost_PosterWithoutRunsControl_OfferedAndSaysWhy()
    {
        var factory = new InvestigateToolFactory(Selection(ConnectionDoubles.Grafana()), _launcher.Object);
        var pipeline = ConnectionDoubles.Pipeline();
        pipeline.Set(AgentSmith.Contracts.Commands.ContextKeys.SpecDialogInvestigationTurn, Turn(mayStartRuns: false));

        var tool = factory.Tool(pipeline);
        var answer = await Host(Turn(mayStartRuns: false), ConnectionDoubles.Grafana()).InvestigateAsync("look at the logs");

        tool.Name.Should().Be(InvestigateToolHost.Name);
        answer.Should().Be(MergedDialogTools.PosterMayNot);
        NothingLaunched();
    }

    [Fact]
    public async Task InvestigateToolHost_NoMountableConnection_OfferedAndSaysWhy()
    {
        var answer = await Host(Turn(mayStartRuns: true), ConnectionDoubles.Grafana(approved: ["someone-else"]))
            .InvestigateAsync("look at the logs");

        answer.Should().StartWith("Not started: no connection of project 'p' would answer an investigation by agent 'coder'.")
            .And.Contain("mcp_servers.grafana.approved_agents");
        NothingLaunched();
    }

    [Fact]
    public async Task InvestigateToolHost_RunningInvestigation_AnswersItsRunId()
    {
        _launcher.Setup(l => l.RunningAsync("conv-1", It.IsAny<CancellationToken>())).ReturnsAsync("run-earlier");

        var answer = await Host(Turn(mayStartRuns: true), ConnectionDoubles.Grafana()).InvestigateAsync("look again");

        answer.Should().Contain("already running as run run-earlier");
        NothingLaunched();
    }

    [Fact]
    public async Task InvestigateToolHost_MountableConnection_LaunchesAndAnswersTheRunId()
    {
        _launcher.Setup(l => l.LaunchAsync(It.IsAny<InvestigationTurn>(), "look at the logs", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InvestigationLaunch("run-new"));

        var answer = await Host(Turn(mayStartRuns: true), ConnectionDoubles.Grafana()).InvestigateAsync("look at the logs");

        answer.Should().StartWith("started as run run-new");
    }

    [Fact]
    public async Task InvestigateToolHost_NoTurnSeeded_SaysItCannot()
    {
        var answer = await new InvestigateToolHost(_launcher.Object, Selection(ConnectionDoubles.Grafana()), null).InvestigateAsync("q");

        answer.Should().Be(InvestigateToolHost.Unavailable);
    }

    private InvestigateToolHost Host(InvestigationTurn turn, params McpServerEntity[] connections) =>
        new(_launcher.Object, Selection(connections), turn);

    private static ConnectionSelection Selection(params McpServerEntity[] connections) =>
        new(new ConnectionDoubles(connections).Data.Store.Object);

    private static InvestigationTurn Turn(bool mayStartRuns) => new("p", "conv-1", "ann", "Ann", mayStartRuns);

    private void NothingLaunched() =>
        _launcher.Verify(l => l.LaunchAsync(It.IsAny<InvestigationTurn>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
}
