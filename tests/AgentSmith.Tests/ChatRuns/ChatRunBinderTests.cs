using AgentSmith.Contracts.Services;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.ChatRuns;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;

namespace AgentSmith.Tests.ChatRuns;

/// <summary>
/// 2026-12-06-d153e: the follower's pass binds each run on a ticket a chat-linked conversation follows — filed by it or
/// bound to it — started after the thread was linked, once, and posts the end of one that already ended.
/// </summary>
public sealed class ChatRunBinderTests : IDisposable
{
    private static readonly ChatThread Thread = new("teams", "19:conv", "19:conv", "alice", "https://smba.example/emea");
    private readonly ChatRunHarness _chat = new();

    public void Dispose() => _chat.Dispose();

    [Fact]
    public async Task ChatRunFollower_RunOnTicketFiledFromLinkedThread_IsBound()
    {
        _chat.LinkThread(Thread, [ChatRunHarness.Ticket]);
        _chat.Clock.Now += TimeSpan.FromMinutes(1);
        _chat.SeedRunOn("run-1", ChatRunHarness.Ticket, "running", finished: false);

        await FollowAsync(_chat);

        var binding = (await Store(_chat).ListOpenAsync(default)).Should().ContainSingle().Subject;
        (binding.RunId, binding.ThreadId, binding.RequestedBy, binding.ReplyEndpoint)
            .Should().Be(("run-1", "19:conv", "alice", "https://smba.example/emea"));
    }

    [Fact]
    public async Task ChatRunFollower_RunOnBoundTicket_IsBound()
    {
        _chat.LinkThread(Thread, [], boundTicket: "77");
        _chat.Clock.Now += TimeSpan.FromMinutes(1);
        _chat.SeedRunOn("run-1", "77", "running", finished: false);

        await FollowAsync(_chat);

        (await Store(_chat).ListOpenAsync(default)).Should().ContainSingle().Which.RunId.Should().Be("run-1");
    }

    [Fact]
    public async Task ChatRunFollower_RunStartedBeforeLink_IsNotBound()
    {
        _chat.SeedRunOn("run-old", ChatRunHarness.Ticket, "running", finished: false);
        _chat.Clock.Now += TimeSpan.FromMinutes(1);
        _chat.LinkThread(Thread, [ChatRunHarness.Ticket]);

        await FollowAsync(_chat);

        (await Store(_chat).ListOpenAsync(default)).Should().BeEmpty("a run the thread never saw start is not its news");
    }

    [Fact]
    public async Task ChatRunFollower_ConversationWithoutLink_BindsNothing()
    {
        _chat.LinkThread(Thread, [ChatRunHarness.Ticket], linked: false);
        _chat.Clock.Now += TimeSpan.FromMinutes(1);
        _chat.SeedRunOn("run-1", ChatRunHarness.Ticket, "running", finished: false);

        await FollowAsync(_chat);

        (await Store(_chat).ListOpenAsync(default)).Should().BeEmpty();
    }

    [Fact]
    public async Task ChatRunFollower_RunEndedWithinOnePass_PostsItsEnd()
    {
        _chat.LinkThread(Thread, [ChatRunHarness.Ticket]);
        _chat.Clock.Now += TimeSpan.FromMinutes(1);
        _chat.SeedRunOn("run-1", ChatRunHarness.Ticket, "success", finished: true, "Fixed.", "https://github.com/acme/app/pull/9");

        await FollowAsync(_chat);

        _chat.Teams.Posts.Should().ContainSingle().Which.Text.Should().Contain("https://github.com/acme/app/pull/9");
        (await Store(_chat).ListOpenAsync(default)).Should().BeEmpty();
    }

    [Fact]
    public async Task ChatRunFollower_TwoConcurrentPassesSameRun_BindOnce()
    {
        _chat.LinkThread(Thread, [ChatRunHarness.Ticket]);
        _chat.Clock.Now += TimeSpan.FromMinutes(1);
        _chat.SeedRunOn("run-1", ChatRunHarness.Ticket, "success", finished: true);
        using var replica = new ChatRunHarness(_chat.Connection);
        replica.Clock.Now = _chat.Clock.Now;

        await Task.WhenAll(FollowAsync(_chat), FollowAsync(replica));

        _chat.Teams.Posts.Concat(replica.Teams.Posts).Should().ContainSingle("one binding, one end posted");
    }

    private static Task FollowAsync(ChatRunHarness chat) => chat.Get<ChatRunFollower>().FollowOnceAsync(CancellationToken.None);

    private static IChatRunBindingStore Store(ChatRunHarness chat) => chat.Get<IChatRunBindingStore>();
}
