using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.DataAccess.Delegated;

/// <summary>2026-12-20-7534d: a delegated connection serves a PoC's app only for a person with a live grant who consented for
/// that PoC — a consent for another PoC, or none, refuses before any token is asked for; a refused token never reaches the
/// connector; a delegated database is read by no one.</summary>
public sealed class DelegatedDataLayerTests : IDisposable
{
    private readonly DelegatedRig _rig = new();
    private readonly DataLayerDoubles _d = new(DelegatedRig.MailConnection(), ["mailbox"]);

    public void Dispose() => _rig.Dispose();

    [Fact]
    public async Task DataLayer_ConsentForOtherPoc_Refused()
    {
        await _rig.GrantAsync("ann-person");
        await _rig.Store().AddConsentAsync("ann-person", "mailbox", 9, 1, default);

        var answer = await _d.Layer(delegated: _rig.Access()).QueryAsync("mailbox", new DataQuery("Inbox"), DataLayerDoubles.App(poc: 7), default);

        answer.Kind.Should().Be(DataRefusalKind.Forbidden);
        answer.Refusal.Should().Contain("No consent").And.Contain("PoC 7");
        _d.Tokens.VerifyNoOtherCalls();
        _d.Sent.Should().BeNull();
    }

    [Fact]
    public async Task DataLayer_ConsentForThisPoc_ReadsWithThePersonsToken()
    {
        await _rig.GrantAsync("ann-person");
        await _rig.Store().AddConsentAsync("ann-person", "MAILBOX", 7, 1, default);
        _d.Connector.SetupGet(c => c.Type).Returns(ConnectionTypes.Mail);
        _d.Tokens.Setup(t => t.AccessForAsync("ann-person", It.IsAny<McpServerEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DelegatedToken(new AgentSmith.Contracts.Models.SecretInput("person-access-token"), null));

        var answer = await _d.Layer(delegated: _rig.Access()).QueryAsync("mailbox", new DataQuery("Inbox"), DataLayerDoubles.App(poc: 7), default);

        answer.IsAnswered.Should().BeTrue(answer.Refusal);
        _d.Call!.AccessToken!.Reveal().Should().Be("person-access-token");
        _d.Call.ToString().Should().NotContain("person-access-token");
    }

    [Fact]
    public async Task DataLayer_ConsentWithoutGrant_Refused()
    {
        await _rig.Store().AddConsentAsync("ann-person", "mailbox", 7, 1, default);

        var answer = await _d.Layer(delegated: _rig.Access()).DescribeAsync("mailbox", DataLayerDoubles.App(poc: 7), default);

        answer.Refusal.Should().Contain("no live grant");
    }

    [Fact]
    public async Task DataLayer_TokenRefused_NeverReachesTheConnector()
    {
        _d.Connector.SetupGet(c => c.Type).Returns(ConnectionTypes.Mail);
        _d.Delegated.Setup(a => a.RefusalAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<long>(), It.IsAny<CancellationToken>())).ReturnsAsync((string?)null);
        _d.Tokens.Setup(t => t.AccessForAsync(It.IsAny<string>(), It.IsAny<McpServerEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(DelegatedToken.Refused("Your grant over connection 'mailbox' expired."));

        var answer = await _d.Layer().QueryAsync("mailbox", new DataQuery("Inbox"), DataLayerDoubles.App(), default);

        (answer.Kind, answer.Refusal).Should().Be((DataRefusalKind.Forbidden, "Your grant over connection 'mailbox' expired."));
        _d.Sent.Should().BeNull();
        _d.Logged.Should().ContainSingle().Which.Outcome.Should().Be(DataAccessWords.Refused);
    }

    [Fact]
    public async Task DataLayer_TechnicalMail_UntestedRefused()
    {
        _d.Entity = DelegatedRig.MailConnection() with { Mode = ConnectionModes.Technical };

        var answer = await _d.Layer().DescribeAsync("mailbox", DataLayerDoubles.App(), default);

        answer.Refusal.Should().Contain("has not been tested"); // 2026-12-21-09b1a: technical mail reads once a Test found it scoped
    }
}
