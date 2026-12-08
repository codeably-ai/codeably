using AgentSmith.Contracts.Models;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services;
using AgentSmith.Server.Services.ChatThreads;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Contracts.Models.Access;
using AgentSmith.Server.Security;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;

namespace AgentSmith.Tests.Server.ChatThreads;

/// <summary>
/// 2026-12-08-8126b: "end", "beenden" or "/spec end" in a chat thread or direct message frees it for a new conversation;
/// the conversation stays on the dashboard. Only who linked the thread, or who may write into its conversation, ends it.
/// </summary>
public sealed class ChatConversationEndingTests : IDisposable
{
    private readonly ChatThreadRig _rig = new();

    public void Dispose() => _rig.Dispose();

    [Theory]
    [InlineData("end", "Word")]
    [InlineData("  Beenden! ", "Word")]
    [InlineData("END.", "Word")]
    [InlineData("/spec end", "Command")]
    [InlineData("/SPEC  Beenden", "Command")]
    [InlineData("end the export", "None")]
    [InlineData("the end", "None")]
    [InlineData("/spec shop", "None")]
    [InlineData("", "None")]
    public void ChatEndWords_Of_ReadsOnlyTheWholeWord(string text, string expected) =>
        ChatEndWords.Of(text).ToString().Should().Be(expected);

    [Fact]
    public async Task ChatThreadWindow_EndInLinkedThread_UnlinksAndSaysSo()
    {
        _rig.Link("U1", "ada");
        await _rig.LinkThreadAsync();

        (await MessageAsync("U1", "end")).Should().BeTrue();

        (await _rig.Links().ForThreadAsync("slack", "T1", default)).Should().BeNull();
        _rig.Slack.Posts[^1].Text.Should().Be(new ChatThreadReplies().Ended("shop"));
        _rig.Tools.Calls.Should().BeEmpty("the word goes to no conversation");
    }

    [Fact]
    public async Task ChatThreadWindow_EndInDirectMessage_FreesItForANewSpec()
    {
        _rig.Link("U1", "ada");
        var dialog = await _rig.LinkThreadAsync(thread: "D1");
        await _rig.OpenDashboardAsync(dialog);
        (await _rig.Links().ForDialogAsync(dialog, default)).Should().NotBeNull("the link is bound to the open conversation");

        await DirectAsync("beenden");
        await DirectAsync("/spec shop");

        var link = await _rig.Links().ForThreadAsync("slack", "D1", default);
        link!.DialogId.Should().NotBe(dialog, "a new conversation's dialog is linked");
        (await _rig.Harness().Sessions.GetOpenByThreadAsync(DispatcherDefaults.PlatformDashboard, dialog, default))
            .Should().NotBeNull("the ended conversation stays on the dashboard");
    }

    [Fact]
    public async Task ChatThreadWindow_EndByAnotherPersonOnUnboundLink_Refused()
    {
        _rig.Link("U1", "ada");
        _rig.Link("U2", "bob");
        await _rig.LinkThreadAsync();

        await MessageAsync("U2", "end");

        (await _rig.Links().ForThreadAsync("slack", "T1", default)).Should().NotBeNull();
        _rig.Slack.Posts[^1].Text.Should().Be(new ChatThreadReplies().NotYoursToEnd());
    }

    [Fact]
    public async Task ChatThreadWindow_SpecEndUnlinked_SaysNothingToEnd()
    {
        _rig.Link("U1", "ada");

        (await MessageAsync("U1", "/spec end")).Should().BeTrue();

        _rig.Slack.Posts.Should().ContainSingle().Which.Text.Should().Be(new ChatThreadReplies().NothingToEnd());
        (await _rig.Links().ForThreadAsync("slack", "T1", default)).Should().BeNull("/spec end opens no project named end");
    }

    [Fact]
    public async Task ChatThreadWindow_BareEndUnlinked_IsLeftToTheCaller() =>
        (await MessageAsync("U1", "end")).Should().BeFalse();

    [Fact]
    public async Task ChatThreadWindow_EndWithStandingCard_ClearsIt()
    {
        _rig.Link("U1", "ada");
        var dialog = await _rig.LinkThreadAsync();
        var state = await _rig.OpenDashboardAsync(dialog);
        await _rig.Harness().Flow().HandleAsync(state, new SpecOutcome(new SpecDraft("p1", "goal", "spec: p1", [])), default);

        await MessageAsync("U1", "end");

        _rig.Slack.Cleared.Should().ContainSingle().Which.Outcome.Should().Be(ChatConversationEnding.Ended);
        (await _rig.Links().ForThreadAsync("slack", "T1", default)).Should().BeNull();
    }

    // Review fix 1: a link read unbound and bound since is removed as it now is.
    [Fact]
    public async Task ChatConversationEnding_LinkBoundSinceItWasRead_RetriesAndEnds()
    {
        var person = _rig.Link("U1", "ada");
        var dialog = await _rig.LinkThreadAsync();
        var stale = (await _rig.Links().ForThreadAsync("slack", "T1", default))!;
        await _rig.OpenDashboardAsync(dialog);
        (await _rig.Links().ForDialogAsync(dialog, default))!.Link.SessionId.Should().NotBeNull("bound after it was read");

        (await _rig.Links().RemoveAsync(stale, default)).Should().BeFalse("the unbound removal misses a bound row");
        await Ending().EndAsync(stale, Message("U1", "end"), default);

        (await _rig.Links().ForThreadAsync("slack", "T1", default)).Should().BeNull();
        _rig.Slack.Posts[^1].Text.Should().Be(new ChatThreadReplies().Ended("shop"));
    }

    [Fact]
    public async Task ChatConversationEnding_LinkGoneMeanwhile_SaysNothingToEnd()
    {
        _rig.Link("U1", "ada");
        await _rig.LinkThreadAsync();
        var stale = (await _rig.Links().ForThreadAsync("slack", "T1", default))!;
        await _rig.Links().RemoveAsync(stale, default);

        await Ending().EndAsync(stale, Message("U1", "end"), default);

        _rig.Slack.Posts[^1].Text.Should().Be(new ChatThreadReplies().NothingToEnd());
    }

    // Review fix 2: ending takes what writing takes — reach the conversation and hold dialog.write in its project.
    [Fact]
    public async Task ChatThreadWindow_EndOnBoundTicketConversationByAWriter_Ends()
    {
        await BoundTicketConversationAsync();
        _rig.LinkToken("U2", "bob", BuiltInRoles.Operator, PersonalTokenScopes.Act);
        _rig.Enforcing = true;

        await MessageAsync("U2", "end");

        (await _rig.Links().ForThreadAsync("slack", "T1", default)).Should().BeNull();
    }

    [Fact]
    public async Task ChatThreadWindow_EndOnBoundTicketConversationByAReader_Refused()
    {
        await BoundTicketConversationAsync();
        _rig.Enforcing = true;
        _rig.LinkReader("U2", "bob");

        await MessageAsync("U2", "end");

        (await _rig.Links().ForThreadAsync("slack", "T1", default)).Should().NotBeNull("reaching a ticket's conversation is not writing in it");
        _rig.Slack.Posts[^1].Text.Should().Be(new ChatThreadReplies().NotYoursToEnd());
    }

    [Fact]
    public async Task ChatThreadWindow_EndOnClosedConversationByAnyone_Frees()
    {
        var dialog = await BoundTicketConversationAsync();
        await _rig.Harness().Sessions.CloseAsync(DispatcherDefaults.PlatformDashboard, dialog, default);
        _rig.Enforcing = true;
        _rig.LinkReader("U2", "bob");

        await MessageAsync("U2", "end");

        (await _rig.Links().ForThreadAsync("slack", "T1", default)).Should().BeNull("a closed conversation keeps nobody's thread");
    }

    // Review fix 3: a waiting question takes the bare word as its answer; "/spec end" still ends.
    [Fact]
    public async Task ChatThreadWindow_EndWhileAQuestionWaits_IsTheAnswer()
    {
        var session = await BoundSessionAsync();
        _rig.Questions.Set(session, "q-1", "Which export format?");

        await MessageAsync("U1", "end");

        (await _rig.Links().ForThreadAsync("slack", "T1", default)).Should().NotBeNull();
        _rig.Tools.Calls.Should().ContainSingle().Which.Arguments.Should().Contain(new KeyValuePair<string, string?>("text", "end"));
    }

    [Fact]
    public async Task ChatThreadWindow_SpecEndWhileAQuestionWaits_Ends()
    {
        var session = await BoundSessionAsync();
        _rig.Questions.Set(session, "q-1", "Which export format?");

        await MessageAsync("U1", "/spec end");

        (await _rig.Links().ForThreadAsync("slack", "T1", default)).Should().BeNull();
        _rig.Tools.Calls.Should().BeEmpty();
    }

    private async Task<string> BoundSessionAsync()
    {
        _rig.Link("U1", "ada");
        var dialog = await _rig.LinkThreadAsync();
        var state = await _rig.OpenDashboardAsync(dialog);
        await _rig.Links().ForDialogAsync(dialog, default);
        return state.JobId;
    }

    // ada links T1 to a conversation on ticket #12 in shop, open on the dashboard and bound to the thread.
    private async Task<string> BoundTicketConversationAsync()
    {
        _rig.Link("U1", "ada");
        var dialog = await _rig.LinkThreadAsync();
        await ProjectScopeRows.SessionAsync(_rig.Context, "s-ticket", dialog, "shop", ticketKey: "#12", owner: "ada");
        (await _rig.Links().ForDialogAsync(dialog, default))!.Link.SessionId.Should().Be("s-ticket");
        return dialog;
    }

    private ChatConversationEnding Ending() => _rig.Ending();

    private static ChatThreadMessage Message(string user, string text) => new("slack", "C1", "T1", user, text);

    private Task<bool> MessageAsync(string user, string text) =>
        _rig.Window().TryMessageAsync(new ChatThreadMessage("slack", "C1", "T1", user, text), default);

    private Task<bool> DirectAsync(string text) =>
        _rig.Window().TryMessageAsync(new ChatThreadMessage("slack", "D1", "D1", "U1", text, IsDirectMessage: true), default);
}
