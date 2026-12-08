using System.Security.Claims;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Pocs.Chat;
using AgentSmith.Server.Services.SpecDialog;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Chat;

/// <summary>2026-12-07-77d3f, after the code review of PR #1132: a PoC conversation is reached only by the PoC access rule —
/// the conversation's owner rule never lets anyone in, so the upload, deletion and watch routes ask the PoC rule.</summary>
public sealed class PocConversationReachTests
{
    private static readonly ClaimsPrincipal Bob = new(new ClaimsIdentity([new Claim("sub", "bob-person")], "test"));

    [Fact]
    public void TheOwnerRule_NeverReachesAPocConversation()
    {
        State(pocId: 7, opener: "bob-person").MayBeReachedBy("bob-person").Should().BeFalse();
        SpecDialogOwnership.MayReach(Session(pocId: 7, opener: "bob-person"), "bob-person").Should().BeFalse();
        State(pocId: null, opener: "ann-person", isPoc: false).MayBeReachedBy("ann-person").Should().BeTrue();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task APocConversation_IsReachedAsThePocRuleSays(bool mayReach)
    {
        var reach = new FixedReach(mayReach);
        var ownership = new SpecDialogOwnership(null!, reach);

        (await ownership.MayReachAsync(State(pocId: 7, opener: "ann-person"), Bob, default)).Should().Be(mayReach);
        (await ownership.MayReachAsync(Session(pocId: 7, opener: "ann-person"), Bob, default)).Should().Be(mayReach);
        reach.Asked.Should().AllBeEquivalentTo(("ann-person", (long?)7));
    }

    [Fact]
    public async Task WithoutThePocRule_APocConversationIsReachedByNobody() =>
        (await new SpecDialogOwnership(null!).MayReachAsync(State(pocId: null, opener: "bob-person"), Bob, default)).Should().BeFalse();

    private static ConversationState State(long? pocId, string opener, bool isPoc = true) => new()
    {
        JobId = "s-1", ChannelId = "d-1", UserId = opener, Platform = "dashboard", Project = "poc-ann", TicketId = string.Empty,
        StartedAt = DateTimeOffset.UnixEpoch, IsPocChat = isPoc, PocId = pocId,
    };

    private static SpecDialogSession Session(long? pocId, string opener) =>
        new() { SessionId = "s-1", UserId = opener, Origin = SpecDialogOrigin.Poc, PocId = pocId };

    private sealed class FixedReach(bool answer) : IPocConversationReach
    {
        public List<(string Opener, long? PocId)> Asked { get; } = [];

        public Task<bool> MayReachAsync(ClaimsPrincipal? user, string openerId, long? pocId, CancellationToken ct)
        {
            Asked.Add((openerId, pocId));
            return Task.FromResult(answer);
        }
    }
}
