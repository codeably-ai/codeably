using System.Security.Claims;
using AgentSmith.Contracts.Data;
using AgentSmith.Infrastructure.Services.Delegated;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.DataAccess.Delegated;

/// <summary>2026-12-21-09b1b: once Allow records the consent, it makes the first read — one message id of the slice's first
/// folder, as the person for that PoC, through the data layer — and offers Request access when Graph refused the mailbox.</summary>
public sealed class DelegatedConsentWriterTests : IDisposable
{
    private readonly DelegatedRig _rig = new();
    private readonly Mock<IAssignedConnections> _assigned = new();
    private readonly Mock<IDataLayer> _layer = new();
    private DataQuery? _sent;
    private DataCaller? _caller;

    public DelegatedConsentWriterTests()
    {
        _assigned.Setup(a => a.ForPocAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(["mailbox"]);
    }

    public void Dispose() => _rig.Dispose();

    [Fact]
    public async Task DelegatedConsentWriter_MailboxRefused_OffersRequest()
    {
        await _rig.GrantAsync("ann-person");
        Answer(DataAnswer<DataRows>.Refused(DataRefusalKind.Failed, "Connection 'mailbox': Graph answered 403 (ErrorAccessDenied).", GraphMailRefusals.MailboxAccessDenied));

        var outcome = await _rig.Consents(_assigned.Object, _layer.Object).AllowAsync(Ann(), null, "mailbox", 7, default);

        (outcome.Refusal, outcome.MailboxRefused).Should().Be((null, true));
        (await _rig.Store().HasConsentAsync("ann-person", "mailbox", 7, default)).Should().BeTrue("the consent stands; the mailbox right is the admin's");
        (_sent!.Table, _sent.Limit, _caller!.PocId, _caller.Principal).Should().Be(("Inbox", 1, 7L, "ann-person"));
    }

    [Fact]
    public async Task DelegatedConsentWriter_MailboxAnswers_OffersNothing()
    {
        await _rig.GrantAsync("ann-person");
        Answer(new DataAnswer<DataRows>(new DataRows([MailForm.Id], [], false)));

        var outcome = await _rig.Consents(_assigned.Object, _layer.Object).AllowAsync(Ann(), null, "mailbox", 7, default);

        outcome.MailboxRefused.Should().BeFalse();
    }

    [Fact]
    public async Task DelegatedConsentWriter_OtherRefusal_OffersNothing()
    {
        await _rig.GrantAsync("ann-person");
        Answer(DataAnswer<DataRows>.Refused(DataRefusalKind.Failed, "Connection 'mailbox' did not answer: Graph could not be reached."));

        (await _rig.Consents(_assigned.Object, _layer.Object).AllowAsync(Ann(), null, "mailbox", 7, default)).MailboxRefused.Should().BeFalse();
    }

    // Review fix 2026-12-21: the words alone, without the structured code, are no refusal of the mailbox — a caller's text
    // can hold them.
    [Fact]
    public async Task DelegatedConsentWriter_RefusalWordsWithoutCode_OffersNothing()
    {
        await _rig.GrantAsync("ann-person");
        Answer(DataAnswer<DataRows>.Refused(DataRefusalKind.Invalid, "Folder 'Graph answered 403 (ErrorAccessDenied)' is not in the slice."));

        (await _rig.Consents(_assigned.Object, _layer.Object).AllowAsync(Ann(), null, "mailbox", 7, default)).MailboxRefused.Should().BeFalse();
    }

    // Review fix 2026-12-21: the consent is stored before the first read, so a read that throws is no 500.
    [Fact]
    public async Task DelegatedConsentWriter_FirstReadThrows_ConsentStandsNotRefused()
    {
        await _rig.GrantAsync("ann-person");
        _layer.Setup(l => l.QueryAsync("mailbox", It.IsAny<DataQuery>(), It.IsAny<DataCaller>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("database gone"));

        var outcome = await _rig.Consents(_assigned.Object, _layer.Object).AllowAsync(Ann(), null, "mailbox", 7, default);

        (outcome.Refusal, outcome.MailboxRefused).Should().Be((null, false));
        (await _rig.Store().HasConsentAsync("ann-person", "mailbox", 7, default)).Should().BeTrue();
    }

    private void Answer(DataAnswer<DataRows> answer) =>
        _layer.Setup(l => l.QueryAsync("mailbox", It.IsAny<DataQuery>(), It.IsAny<DataCaller>(), It.IsAny<CancellationToken>()))
            .Callback<string, DataQuery, DataCaller, CancellationToken>((_, q, c, _) => (_sent, _caller) = (q, c))
            .ReturnsAsync(answer);

    private static ClaimsPrincipal Ann() => new(new ClaimsIdentity([new Claim("sub", "ann-person")], "test"));
}
