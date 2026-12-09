using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Models;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Tests.Server.ChatIdentity;

/// <summary>
/// 2026-12-07-8c7f: a link takes effect only when the chat account it names types the six-digit code the confirmed page
/// showed — the attacker who forwards their own link to a victim gets nothing from the victim's click alone.
/// </summary>
public sealed class ChatLinkCompletionTests : IDisposable
{
    private static readonly ChatAccount Attacker = new("slack", "U-ATTACKER");
    private readonly ChatLinkRig _rig = new();

    public void Dispose() => _rig.Dispose();

    [Fact]
    public async Task ChatLinkConfirm_IssuesNoToken_UntilChatTypesTheCode()
    {
        var digits = await ConfirmedAsync(Attacker, "victim");

        digits.Should().MatchRegex(@"^\d{6}$");
        (await _rig.Store().AllAsync(CancellationToken.None)).Should().BeEmpty("the victim's click alone issues nothing");
        (await _rig.Principals().OfAsync("slack", Attacker.ChatUserId, CancellationToken.None)).State
            .Should().Be(ChatLinkState.Unlinked);
    }

    [Fact]
    public async Task ChatLinkComplete_RightCodeFromSameAccount_LinksAndIssuesToken()
    {
        var digits = await ConfirmedAsync(Attacker, "alice");

        var done = await _rig.Completion().CompleteAsync(Attacker, $" {digits[..3]} {digits[3..]} ", CancellationToken.None);

        done!.Outcome.Should().Be(ChatLinkCompletionOutcome.Linked);
        done.Detail.Should().Be("alice", "the chat account is told whose sign-in it now acts as");
        var token = (await _rig.Store().AllAsync(CancellationToken.None)).Should().ContainSingle().Subject;
        token.Scope.Should().Be("assist", "2026-12-07-a771a: act plus the admin assistant");
        token.Label.Should().Be("Slack");
        (await _rig.Principals().OfAsync("slack", Attacker.ChatUserId, CancellationToken.None)).Principal!
            .FindFirst("sub")!.Value.Should().Be("alice");
        (await _rig.Completion().CompleteAsync(Attacker, digits, CancellationToken.None)).Should().BeNull("the code is single use");
    }

    [Fact]
    public async Task ChatLinkComplete_CodeFromAnotherAccount_LinksNothing()
    {
        var digits = await ConfirmedAsync(Attacker, "alice");

        var done = await _rig.Completion().CompleteAsync(new ChatAccount("slack", "U-OTHER"), digits, CancellationToken.None);

        done.Should().BeNull("only the account the link names can finish it");
        (await _rig.Store().AllAsync(CancellationToken.None)).Should().BeEmpty();
    }

    [Fact]
    public async Task ChatLinkComplete_WrongCodeThreeTimes_VoidsIt()
    {
        var digits = await ConfirmedAsync(Attacker, "alice");
        var wrong = digits == "000000" ? "111111" : "000000";

        var first = await _rig.Completion().CompleteAsync(Attacker, wrong, CancellationToken.None);
        var second = await _rig.Completion().CompleteAsync(Attacker, wrong, CancellationToken.None);
        var third = await _rig.Completion().CompleteAsync(Attacker, wrong, CancellationToken.None);
        var right = await _rig.Completion().CompleteAsync(Attacker, digits, CancellationToken.None);

        first!.Should().Be(new ChatLinkCompletionResult(ChatLinkCompletionOutcome.Missed, 2));
        second!.Remaining.Should().Be(1);
        third!.Outcome.Should().Be(ChatLinkCompletionOutcome.Voided, "dialogue.chat_link_attempts is 3 by default");
        right.Should().BeNull("a voided confirmation is gone, so the right code links nothing either");
        (await _rig.Store().AllAsync(CancellationToken.None)).Should().BeEmpty();
    }

    [Fact]
    public async Task ChatLinkComplete_ConcurrentWrongCodes_NeverExceedTheAttempts()
    {
        var digits = await ConfirmedAsync(Attacker, "alice");
        var guesses = Enumerable.Range(0, 12).Select(i => ((i * 83_331) % 1_000_000).ToString("D6"))
            .Where(g => g != digits).Take(10);

        var outcomes = await Task.WhenAll(guesses.Select(g => _rig.Completion().CompleteAsync(Attacker, g, CancellationToken.None)));

        outcomes.Count(o => o?.Outcome == ChatLinkCompletionOutcome.Missed).Should().BeLessThan(3,
            "every comparison spends an attempt first, so at most the configured number are compared");
        (await _rig.Completion().CompleteAsync(Attacker, digits, CancellationToken.None)).Should().BeNull();
    }

    [Fact]
    public async Task ChatLinkComplete_ExpiredConfirmation_LinksNothing()
    {
        var digits = await ConfirmedAsync(Attacker, "alice");
        _rig.Clock.Now = _rig.Clock.Now.AddMinutes(31);

        (await _rig.Completion().CompleteAsync(Attacker, digits, CancellationToken.None)).Should().BeNull();
        (await _rig.Store().AllAsync(CancellationToken.None)).Should().BeEmpty();
    }

    [Fact]
    public async Task ChatLinkConfirm_StoresNoPlainCode()
    {
        var digits = await ConfirmedAsync(Attacker, "alice");

        await using var db = MigratedStoreTemplate.Context(_rig.Connection);
        var row = await db.Set<ChatLinkCode>().SingleAsync();
        row.ConfirmationHash.Should().NotBeNull().And.NotContain(digits).And.HaveLength(64);
        row.Grant.Should().NotContain(digits).And.Contain("alice");
    }

    [Fact]
    public async Task ChatLinkPreview_ConfirmedLink_IsGone()
    {
        await ConfirmedAsync(Attacker, "alice");

        (await _rig.Confirmation().PreviewAsync(_rig.Person("bob"), _rig.LastCode()!, CancellationToken.None))
            .Status.Should().Be(410, "a confirmed link cannot be confirmed again by someone else");
    }

    [Fact]
    public async Task ChatLinkConfirm_TwoConfirmersOneLink_OneWins()
    {
        await _rig.Offer().OfferInDirectMessageAsync(Attacker, "D1", CancellationToken.None);
        var code = _rig.LastCode()!;

        var answers = await Task.WhenAll(
            _rig.Confirmation().ConfirmAsync(_rig.Person("alice"), code, "alice", CancellationToken.None),
            _rig.Confirmation().ConfirmAsync(_rig.Person("bob"), code, "bob", CancellationToken.None));

        answers.Count(a => a.Status == 200).Should().Be(1);
        answers.Count(a => a.Status == 410).Should().Be(1);
    }

    [Theory]
    [InlineData("<tel:123456|123456>")]
    [InlineData("123-456")]
    [InlineData(" 123456\n")]
    public void ChatLinkCompletion_SlackTelWrapperAndSpacedCode_AreRead(string text) =>
        _rig.Confirmations().Read(text).Should().Be("123456");

    [Theory]
    [InlineData("12345")]
    [InlineData("1234567")]
    [InlineData("my code is 123456")]
    public void ChatLinkCompletion_OtherText_IsNoCode(string text) =>
        _rig.Confirmations().Read(text).Should().BeNull();

    private async Task<string> ConfirmedAsync(ChatAccount account, string subject)
    {
        await _rig.Offer().OfferInDirectMessageAsync(account, "D1", CancellationToken.None);
        var answer = await _rig.Confirmation().ConfirmAsync(_rig.Person(subject), _rig.LastCode()!, subject, CancellationToken.None);
        return answer.Link?.ConfirmationCode ?? throw new InvalidOperationException($"{answer.Status}: {answer.Error}");
    }
}
