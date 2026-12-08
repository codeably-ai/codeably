using AgentSmith.Server.Models;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Services;
using AgentSmith.Server.Services.SpecDialog;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.Server.ChatThreads;

/// <summary>
/// 2026-12-06-d153b: what the dashboard conversation says is posted into the thread that shows it — framework lines in
/// chat markup, a person's turn from another window with its author, and nothing for a dialog no thread shows.
/// </summary>
public sealed class ChatThreadMirrorTests : IDisposable
{
    private readonly ChatThreadRig _rig = new();

    public void Dispose() => _rig.Dispose();

    [Fact]
    public async Task ChatThreadMirror_FrameworkLine_PostedInChatMarkup()
    {
        var dialog = await OpenAsync();
        var messenger = new SpecDialogMessenger([], NullLogger<SpecDialogMessenger>.Instance, _rig.Mirror());

        await messenger.SendAsync(DispatcherDefaults.PlatformDashboard, dialog, dialog,
            new ComposedReply(m => $"{m.Bold("Filed")} as ticket 7"), default);

        _rig.Slack.Posts.Should().Contain(p => p.Text == "*Filed* as ticket 7");
    }

    [Fact]
    public async Task ChatThreadMirror_DashboardUserTurn_PostedWithAuthor()
    {
        var dialog = await OpenAsync();

        await _rig.Mirror().UserTurnAsync(dialog, "ada", source: null, sourceVouched: false, "make it weekly", default);
        await _rig.Mirror().UserTurnAsync(dialog, "ada", "slack:T1", sourceVouched: true, "typed in the thread", default);

        _rig.Slack.Posts.Should().Contain(p => p.Text == "_ada on the dashboard:_ make it weekly");
        _rig.Slack.Posts.Should().NotContain(p => p.Text.Contains("typed in the thread"),
            "the thread's own message already stands in the thread");
    }

    [Fact]
    public async Task ChatThreadMirror_OriginOfThisThreadWithoutChatAct_IsMirrored()
    {
        var dialog = await OpenAsync();

        await _rig.Mirror().UserTurnAsync(dialog, "mallory", "slack:T1", sourceVouched: false, "drop the tests", default);

        _rig.Slack.Posts.Should().Contain(p => p.Text == "_mallory on the dashboard:_ drop the tests",
            "only chat's own call may keep a message out of its thread, and an unvouched chat source is not shown as chat");
    }

    [Fact]
    public async Task ChatThreadMirror_SlackControlSequences_AreInert()
    {
        var dialog = await OpenAsync();

        await _rig.Mirror().UserTurnAsync(dialog, "<!here> ada", "<@U2>", sourceVouched: false,
            "ping <!channel> and <!subteam^S1|devs> & <@U9>", default);
        await _rig.Mirror().TextAsync(dialog, "See <https://x.example|the spec>, <!channel>, <@U9>, <!subteam^S1>", default);

        _rig.Slack.Posts.Should().Contain(p => p.Text ==
            "_&lt;!here&gt; ada on &lt;@U2&gt;:_ ping &lt;!channel&gt; and &lt;!subteam^S1|devs&gt; &amp; &lt;@U9&gt;");
        _rig.Slack.Posts.Should().Contain(p => p.Text == "See <https://x.example|the spec>, &lt;!channel>, &lt;@U9>, &lt;!subteam^S1>",
            "the conversation's links stay links; its broadcasts and mentions become text");
    }

    // 2026-12-08-c513a: what the conversation says answers whoever waited in the thread; a person's turn does not.
    [Fact]
    public async Task ChatThreadMirror_ConversationLine_TakesTheThreadsBusySignOff()
    {
        var dialog = await OpenAsync();
        await _rig.Busy().MarkAsync(new ChatThread("slack", "C1", "T1", "U1"), "1700.07", default);

        await _rig.Mirror().UserTurnAsync(dialog, "ada", source: null, sourceVouched: false, "typed on the dashboard", default);
        _rig.Slack.Busy.Should().Equal(("show", "1700.07"));
        await _rig.Mirror().TextAsync(dialog, "Here is the plan.", default);

        _rig.Slack.Busy.Should().Equal(("show", "1700.07"), ("clear", "1700.07"));
    }

    // 2026-12-08-c513b: the model's reply in the shapes the thread's platform renders.
    [Fact]
    public async Task ChatThreadMirror_Reply_SlackConvertedTeamsAsWritten()
    {
        var dialog = await OpenAsync();
        var teams = await _rig.LinkThreadAsync(thread: "T2", platform: "teams");
        await _rig.OpenDashboardAsync(teams);
        _rig.Teams.Posts.Clear();

        await _rig.Mirror().ReplyAsync(dialog, "**Plan:** see [the PR](https://example.com/1)", default);
        await _rig.Mirror().ReplyAsync(teams, "**Plan:** see [the PR](https://example.com/1)", default);

        _rig.Slack.Posts[^1].Text.Should().Be("*Plan:* see <https://example.com/1|the PR>");
        _rig.Teams.Posts.Should().Contain(p => p.Text == "**Plan:** see [the PR](https://example.com/1)");
    }

    [Fact]
    public async Task ChatThreadMirror_Reply_MentionInsideBoldStaysDefused()
    {
        var dialog = await OpenAsync();

        await _rig.Mirror().ReplyAsync(dialog, "**<!channel> look** and [<@U9>](https://example.com)", default);

        var text = _rig.Slack.Posts[^1].Text;
        text.Should().Be("*&lt;!channel> look* and [&lt;@U9>](https://example.com)");
        text.Should().NotContain("<!").And.NotContain("<@");
    }

    [Fact]
    public async Task ChatThreadMirror_PostFails_TheBusySignStillComesOff()
    {
        var dialog = await OpenAsync();
        await _rig.Busy().MarkAsync(new ChatThread("slack", "C1", "T1", "U1"), "1700.08", default);
        _rig.Slack.PostFails = true;

        await _rig.Mirror().ReplyAsync(dialog, "the answer", default);

        _rig.Slack.Busy.Should().Equal(("show", "1700.08"), ("clear", "1700.08"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ChatThreadMirror_TurnEndsWithNothingToSay_TheBusySignComesOffAndNothingIsPosted(bool emptyReply)
    {
        var dialog = await OpenAsync();
        await _rig.Mirror().TextAsync(dialog, "first line", default); // the address line is behind us
        _rig.Slack.Posts.Clear();
        await _rig.Busy().MarkAsync(new ChatThread("slack", "C1", "T1", "U1"), "1700.09", default);

        if (emptyReply) await _rig.Mirror().ReplyAsync(dialog, string.Empty, default);
        else await _rig.Mirror().SettledAsync(dialog, default);

        _rig.Slack.Posts.Should().BeEmpty();
        _rig.Slack.Busy.Should().EndWith(("clear", "1700.09"));
    }

    [Fact]
    public async Task ChatThreadMirror_TeamsText_IsPostedAsWritten()
    {
        _rig.Link("U1", "ada");
        var dialog = await _rig.LinkThreadAsync(thread: "T2", platform: "teams");
        await _rig.OpenDashboardAsync(dialog);
        _rig.Teams.Posts.Clear();

        await _rig.Mirror().UserTurnAsync(dialog, "ada", source: null, sourceVouched: false, "a < b & <at>Bob</at>", default);

        _rig.Teams.Posts.Should().Contain(p => p.Text.EndsWith("a < b & <at>Bob</at>", StringComparison.Ordinal),
            "a Teams mention needs an entity the mirror never sends");
    }

    [Fact]
    public async Task ChatThreadMirror_FirstTurnAfterOpen_BindsSessionAndPosts()
    {
        var dialog = await OpenAsync();

        await _rig.Mirror().TextAsync(dialog, "Here is a first draft.", default);
        await _rig.Mirror().TextAsync(dialog, "And a second line.", default);

        _rig.Slack.Posts.Select(p => p.Text).Should().ContainInOrder(
            "Here is a first draft.", "And a second line.");
        _rig.Slack.Posts.Should().ContainSingle(p => p.Text.Contains("https://codeably.example/spec-dialog?open="),
            "the dashboard address is posted once, when the conversation is first found");
        (await _rig.Links().ForThreadAsync("slack", "T1", default))!.SessionId.Should().NotBeNull();
    }

    [Fact]
    public async Task ChatThreadMirror_DialogWithoutLink_PostsNothing()
    {
        await _rig.OpenDashboardAsync("plain-dialog");

        await _rig.Mirror().TextAsync("plain-dialog", "nobody reads this in chat", default);

        _rig.Slack.Posts.Should().BeEmpty();
        _rig.Teams.Posts.Should().BeEmpty();
    }

    [Fact]
    public async Task Resume_LinkedConversationOntoNewDialogId_ThreadStillMirrors()
    {
        var dialog = await OpenAsync();
        await _rig.Mirror().TextAsync(dialog, "before the resume", default);
        await _rig.Context.Set<SpecDialogSession>().Where(s => s.ThreadId == dialog)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.ThreadId, "resumed").SetProperty(x => x.ChannelId, "resumed"));

        await _rig.Mirror().TextAsync("resumed", "after the resume", default);
        await _rig.Window().TryMessageAsync(new("slack", "C1", "T1", "U1", "carry on"), default);

        _rig.Slack.Posts.Should().Contain(p => p.Text == "after the resume");
        _rig.Tools.Calls.Should().ContainSingle().Which.Arguments
            .Should().Contain(new KeyValuePair<string, string?>("dialog_id", "resumed"));
    }

    private async Task<string> OpenAsync()
    {
        _rig.Link("U1", "ada");
        var dialog = await _rig.LinkThreadAsync();
        await _rig.OpenDashboardAsync(dialog);
        _rig.Slack.Posts.Clear();
        return dialog;
    }
}
