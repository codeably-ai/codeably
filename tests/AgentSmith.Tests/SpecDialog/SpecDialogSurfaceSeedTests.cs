using AgentSmith.Application.Services.SpecDialog;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Models;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.SpecDialog;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.SpecDialog;

/// <summary>
/// 2026-12-06-9801a: a design turn's surface. Only this process's own nonce makes a message an agent's; none, a wrong
/// one or another process's is a person's. The poster's surface is seeded on every turn, a person's when no poster is
/// known. The ingest end of the chain is DashboardDialogChannelTests' Ingest_SurfaceNonce_*.
/// </summary>
public sealed class SpecDialogSurfaceSeedTests
{
    private readonly AgentSurfaceNonce _nonce = new();

    [Fact]
    public void SurfaceOf_ThisProcessesNonce_IsAgent()
    {
        _nonce.SurfaceOf(_nonce.Value).Should().Be(TurnSurface.Agent);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-the-nonce")]
    public void SurfaceOf_NoOrAWrongNonce_IsPerson(string? presented)
    {
        _nonce.SurfaceOf(presented).Should().Be(TurnSurface.Person);
    }

    [Fact]
    public void SurfaceOf_AnotherProcessesNonce_IsPerson()
    {
        _nonce.SurfaceOf(new AgentSurfaceNonce().Value).Should().Be(TurnSurface.Person,
            "a nonce is minted per process and never shared");
        _nonce.Value.Should().HaveLength(64);
    }

    [Theory]
    [InlineData(TurnSurface.Agent)]
    [InlineData(TurnSurface.Person)]
    public void TurnSeeds_ThePostersSurface_IsSeeded(TurnSurface surface)
    {
        Seeds(new TurnPoster("person-a", false, "Ada", surface))[ContextKeys.TurnSurface].Should().Be(surface);
    }

    [Fact]
    public void TurnSeeds_NoPoster_SeedPerson()
    {
        Seeds(poster: null)[ContextKeys.TurnSurface].Should().Be(TurnSurface.Person);
    }

    [Fact]
    public void TurnPoster_NamedNoSurface_IsAPerson()
    {
        new TurnPoster("person-a", true).Surface.Should().Be(TurnSurface.Person);
    }

    private static Dictionary<string, object> Seeds(TurnPoster? poster) =>
        SpecDialogTurnSeeds.Build(
            new ConversationState
            {
                JobId = "s-1", Project = "p", ChannelId = "d-1", UserId = "person-a",
                Platform = "dashboard", TicketId = string.Empty, StartedAt = DateTimeOffset.UnixEpoch,
            },
            [new RepoConnection { Name = "sample-api" }],
            new Dictionary<string, Contracts.Sandbox.ISandbox>(), new SpecDialogReplySlot(),
            DialogImageSet.None, new SpecDialogTurnFacts(Mock.Of<IFiledTicketWithdrawal>()), poster: poster);
}
