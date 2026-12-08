using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Models;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Tests.Server.ChatThreads;

/// <summary>
/// 2026-12-06-d153b: /spec links a thread to a dialog id; the person's messages and clicks there reach the dashboard
/// conversation through the operator tools, as that person, and what the tools refuse is said in the thread.
/// </summary>
public sealed class ChatThreadWindowTests : IDisposable
{
    private readonly ChatThreadRig _rig = new();

    public void Dispose() => _rig.Dispose();

    [Fact]
    public async Task SpecCommand_LinkedUser_NextMessageOpensDashboardConversation()
    {
        var person = _rig.Link("U1", "ada");
        var dialog = await _rig.LinkThreadAsync();

        await MessageAsync("U1", "we need an export");

        _rig.Slack.Posts.Should().ContainSingle(p => p.Text.Contains("next message here opens"));
        var call = _rig.Tools.Calls.Should().ContainSingle().Subject;
        call.Tool.Should().Be("work_it_out");
        call.Person.Should().BeSameAs(person);
        call.Arguments.Should().Contain(new KeyValuePair<string, string?>("action", "open"))
            .And.Contain(new KeyValuePair<string, string?>("dialog_id", dialog))
            .And.Contain(new KeyValuePair<string, string?>("project", "shop"))
            .And.Contain(new KeyValuePair<string, string?>("source", "slack:T1"));
    }

    /// <summary>2026-12-07-a771d: words after the project and ticket are the first message, and open the conversation now.</summary>
    [Fact]
    public async Task ChatThreadWindow_SpecWithText_OpensTheConversationWithIt()
    {
        var person = _rig.Link("U1", "ada");

        await MessageAsync("U1", "/spec shop #12 the login fails");

        var call = _rig.Tools.Calls.Should().ContainSingle().Subject;
        call.Tool.Should().Be("work_it_out");
        call.Person.Should().BeSameAs(person);
        call.Arguments.Should().Contain(new KeyValuePair<string, string?>("action", "open"))
            .And.Contain(new KeyValuePair<string, string?>("text", "the login fails"))
            .And.Contain(new KeyValuePair<string, string?>("ticket_id", "#12"))
            .And.Contain(new KeyValuePair<string, string?>("project", "shop"));
        _rig.Slack.Posts.Should().ContainSingle().Which.Text.Should().Contain("is open");
        (await _rig.Links().ForThreadAsync("slack", "T1", default)).Should().NotBeNull();
    }

    /// <summary>2026-12-08-db59: a ticket the tracker does not return links nothing and calls no tool.</summary>
    [Fact]
    public async Task ChatThreadWindow_SpecWithUnknownTicket_RefusesAndLinksNothing()
    {
        _rig.Link("U1", "ada");

        await MessageAsync("U1", "/spec shop 999");

        _rig.Slack.Posts.Should().ContainSingle().Which.Text.Should()
            .Contain("can't find ticket 999").And.Contain("didn't start a conversation").And.Contain("/spec shop without a ticket");
        _rig.Tools.Calls.Should().BeEmpty();
        (await _rig.Links().ForThreadAsync("slack", "T1", default)).Should().BeNull();
    }

    [Fact]
    public async Task ChatThreadWindow_SpecWithUnknownTicketAndText_CallsNoTool()
    {
        _rig.Link("U1", "ada");

        await MessageAsync("U1", "/spec shop #999 the login fails");

        _rig.Tools.Calls.Should().BeEmpty();
        _rig.Slack.Posts.Should().ContainSingle().Which.Text.Should().Contain("can't find ticket #999");
        (await _rig.Links().ForThreadAsync("slack", "T1", default)).Should().BeNull();
    }

    /// <summary>2026-12-08-db59: without dialog.write in the project the tracker is never asked, and the reply is the
    /// same whether the ticket exists or not.</summary>
    [Theory]
    [InlineData("12")]
    [InlineData("999")]
    public async Task ChatThreadWindow_SpecWithTicketWithoutAccess_SameReplyAndNoTrackerCall(string ticket)
    {
        _rig.Enforcing = true;
        _rig.LinkReader("U1", "bob");

        await MessageAsync("U1", $"/spec shop {ticket}");

        _rig.Slack.Posts.Should().ContainSingle().Which.Text.Should()
            .Be("You can't start a Work it out conversation in *shop*: your sign-in has no access to write there.");
        _rig.TicketReads.Should().Be(0);
        _rig.Tools.Calls.Should().BeEmpty();
        (await _rig.Links().ForThreadAsync("slack", "T1", default)).Should().BeNull();
    }

    [Fact]
    public async Task ChatThreadWindow_SpecWithTicketWithAccess_AsksTheTracker()
    {
        _rig.Enforcing = true;
        _rig.Link("U1", "ada");

        await MessageAsync("U1", "/spec shop 999");

        _rig.TicketReads.Should().Be(1);
        _rig.Slack.Posts.Should().ContainSingle().Which.Text.Should().Contain("can't find ticket 999");
    }

    [Fact]
    public async Task ChatThreadWindow_SpecWithKnownTicket_OpensAsBefore()
    {
        _rig.Link("U1", "ada");

        await MessageAsync("U1", "/spec shop 12");

        _rig.Slack.Posts.Should().ContainSingle(p => p.Text.Contains("next message here opens"));
        (await _rig.Links().ForThreadAsync("slack", "T1", default))!.TicketId.Should().Be("12");
    }

    [Fact]
    public async Task ChatThreadWindow_SpecWithUnknownProjectAndText_SaysTheProjectIsUnknown()
    {
        _rig.Link("U1", "ada");

        await MessageAsync("U1", "/spec new backend");

        _rig.Tools.Calls.Should().BeEmpty("no word is read as a ticket and nothing opens");
        _rig.Slack.Posts.Should().ContainSingle().Which.Text.Should().Contain("new");
        (await _rig.Links().ForThreadAsync("slack", "T1", default)).Should().BeNull();
    }

    [Fact]
    public async Task SpecCommand_UnlinkedUser_GetsTheLinkLineAndNoLink()
    {
        await MessageAsync("U1", "/spec shop");

        _rig.Slack.Posts.Should().ContainSingle(p => p.Text == ChatThreadRig.LinkLine);
        (await _rig.Links().ForThreadAsync("slack", "T1", default)).Should().BeNull();
    }

    [Fact]
    public async Task LinkedThreadMessage_ReachesConversationAsPoster()
    {
        _rig.Link("U1", "ada");
        var bob = _rig.Link("U2", "bob");
        var dialog = await _rig.LinkThreadAsync();
        await _rig.OpenDashboardAsync(dialog);

        await MessageAsync("U2", "and a CSV too");

        var call = _rig.Tools.Calls.Should().ContainSingle().Subject;
        call.Tool.Should().Be("send_message");
        call.Person.Should().BeSameAs(bob, "the tool runs as whoever wrote the message, never as the thread's opener");
        call.Arguments.Should().Contain(new KeyValuePair<string, string?>("dialog_id", dialog));
    }

    [Fact]
    public async Task LinkedThreadMessage_NonOwner_IsToldTheOwner()
    {
        _rig.Link("U1", "ada");
        _rig.Link("U2", "bob");
        await _rig.OpenDashboardAsync(await _rig.LinkThreadAsync());
        _rig.Tools.Answer = new ChatToolAnswer(ChatToolOutcome.NotOwner);

        await MessageAsync("U2", "let me in");

        _rig.Slack.Posts.Should().Contain(p => p.Text == "This conversation belongs to someone else.");
    }

    // 2026-12-08-c513a: a message sent on waits under a busy sign; one answered here with a line takes it off again.
    [Fact]
    public async Task LinkedThreadMessage_SentOn_KeepsTheBusySignForTheConversationsAnswer()
    {
        _rig.Link("U1", "ada");
        await _rig.OpenDashboardAsync(await _rig.LinkThreadAsync());

        await _rig.Window().TryMessageAsync(new ChatThreadMessage("slack", "C1", "T1", "U1", "make it weekly", MessageId: "1700.05"), default);

        _rig.Slack.Busy.Should().Equal(("show", "1700.05"));
        _rig.BusyMarks.Marks.Should().ContainSingle("the mirror takes it off once the conversation answers");
    }

    [Fact]
    public async Task LinkedThreadMessage_Refused_TakesTheBusySignOff()
    {
        _rig.Link("U1", "ada");
        _rig.Link("U2", "bob");
        await _rig.OpenDashboardAsync(await _rig.LinkThreadAsync());
        _rig.Tools.Answer = new ChatToolAnswer(ChatToolOutcome.NotOwner);

        await _rig.Window().TryMessageAsync(new ChatThreadMessage("slack", "C1", "T1", "U2", "let me in", MessageId: "1700.06"), default);

        _rig.Slack.Busy.Should().Equal(("show", "1700.06"), ("clear", "1700.06"));
        _rig.BusyMarks.Marks.Should().BeEmpty();
    }

    [Fact]
    public async Task ChatDispatch_DashboardApiOff_SaysSo()
    {
        _rig.Link("U1", "ada");
        _rig.Tools.IsAvailable = false;

        await MessageAsync("U1", "/spec shop");

        _rig.Slack.Posts.Should().ContainSingle(p => p.Text.Contains("needs the dashboard API"));
        _rig.Tools.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task ChatCardClick_Approve_AnswersProposalAsClicker()
    {
        _rig.Link("U1", "ada");
        var bob = _rig.Link("U2", "bob");
        var dialog = await _rig.LinkThreadAsync();
        await _rig.OpenDashboardAsync(dialog);
        var link = (await _rig.Links().ForThreadAsync("slack", "T1", default))!;
        await _rig.Links().SetCardAsync(link, "m-1", "prop-1", default);

        var handled = await _rig.Window().TryClickAsync(new ChatThreadClick("slack", "C1", "T1", "U2", "prop-1", "approve"), default);
        var stale = await _rig.Window().TryClickAsync(new ChatThreadClick("slack", "C1", "T1", "U2", "prop-0", "approve"), default);

        handled.Should().BeTrue();
        stale.Should().BeFalse("a click on a card the thread no longer shows is not this window's");
        var call = _rig.Tools.Calls.Should().ContainSingle().Subject;
        call.Tool.Should().Be("answer");
        call.Person.Should().BeSameAs(bob);
        call.Arguments.Should().Contain(new KeyValuePair<string, string?>("proposal_id", "prop-1"))
            .And.Contain(new KeyValuePair<string, string?>("text", "approve"));
    }

    [Fact]
    public async Task LinkedThreadMessage_FirstFromSomeoneElse_OpensNothing()
    {
        _rig.Link("U1", "ada");
        _rig.Link("U2", "bob");
        await _rig.LinkThreadAsync();

        await MessageAsync("U2", "me first");

        _rig.Tools.Calls.Should().BeEmpty("the conversation opens as the person who linked the thread");
        _rig.Slack.Posts.Should().Contain(p => p.Text == "This conversation belongs to someone else.");
    }

    [Fact]
    public async Task SpecCommand_ThreadWhoseConversationClosed_LinksAgain()
    {
        _rig.Link("U1", "ada");
        var first = await _rig.LinkThreadAsync(thread: "D1");
        await _rig.OpenDashboardAsync(first);
        await _rig.Mirror().TextAsync(first, "bound now", default);
        await _rig.Context.Set<SpecDialogSession>().Where(s => s.ThreadId == first)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsOpen, false));

        var second = await _rig.LinkThreadAsync(thread: "D1");

        second.Should().NotBe(first, "a direct message is one thread for good, so a closed conversation frees it");
    }

    [Fact]
    public async Task SpecCommand_ThreadShowingAnOpenConversation_IsAlreadyLinked()
    {
        _rig.Link("U1", "ada");
        var first = await _rig.LinkThreadAsync();
        await _rig.OpenDashboardAsync(first);
        await _rig.Mirror().TextAsync(first, "bound now", default);

        (await _rig.LinkThreadAsync()).Should().Be(first);
        _rig.Slack.Posts.Should().Contain(p => p.Text.Contains("already shows a Work it out conversation"));
    }

    [Fact]
    public async Task TryMessage_ThreadWithoutLink_IsLeftToTheCaller() =>
        (await _rig.Window().TryMessageAsync(new ChatThreadMessage("slack", "C1", "T9", "U1", "hello"), default))
            .Should().BeFalse();

    private Task<bool> MessageAsync(string user, string text) =>
        _rig.Window().TryMessageAsync(new ChatThreadMessage("slack", "C1", "T1", user, text), default);
}
