using AgentSmith.Application.Services.Loop;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.SubAgents;

/// <summary>
/// 2026-12-07-b471c: a child's pass ends its member before it posts its notice. A wait in that gap answered "none
/// running" while the answer was still on its way, and a lead that ended on that answer never read it.
/// </summary>
public sealed class SubAgentTeamTests
{
    [Fact]
    public async Task WaitAsync_ChildEndedButNoticeNotYetPosted_WaitsForTheNotice()
    {
        var team = new SubAgentTeam(NullLogger.Instance);
        var member = team.Enlist(new SubAgentSpec("Child", "build", "build it", new InheritedContext("goal", "slice")));
        var pass = new TaskCompletionSource();
        member.Begin();
        member.Pass = pass.Task;
        member.End();

        var waiting = team.WaitAsync(CancellationToken.None);
        waiting.IsCompleted.Should().BeFalse("the child's pass has not posted its answer yet");

        team.Notices.Post("built it", SubAgentTeam.NoticeHeading);
        pass.SetResult();
        await waiting;

        team.Notices.Count.Should().Be(1);
    }

    [Fact]
    public void WaitAsync_NoPassOpen_ReturnsAtOnce()
    {
        var team = new SubAgentTeam(NullLogger.Instance);
        team.Enlist(new SubAgentSpec("Child", "build", "build it", new InheritedContext("goal", "slice")));

        team.WaitAsync(CancellationToken.None).IsCompletedSuccessfully.Should().BeTrue();
    }
}
