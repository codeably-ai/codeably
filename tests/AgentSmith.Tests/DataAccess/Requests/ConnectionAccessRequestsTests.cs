using System.Security.Claims;
using AgentSmith.Contracts.Data;
using AgentSmith.Server.Services.Connections.Requests;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.DataAccess.Requests;

/// <summary>2026-12-21-09b1b: a request is filed only for a delegated mail connection given to a PoC that admits the person,
/// while codeably's own refusal of their read stands; one open per connection and person; the admin's answer reaches them.</summary>
public sealed class ConnectionAccessRequestsTests : IDisposable
{
    private readonly ConnectionRequestRig _rig = new();

    public void Dispose() => _rig.Dispose();

    [Fact]
    public async Task ConnectionAccessRequests_Refused_FiledWithTheSteps()
    {
        await _rig.ReadAsync("ann-sub", ConnectionRequestRig.Denied);

        (await FileAsync()).Should().BeTrue();

        using var scope = _rig.Scope();
        var own = await _rig.Inbox(scope).OwnAsync(ConnectionRequestRig.Person(), default);
        own.Should().ContainSingle().Which.Steps.Should().Contain("-User 'ann@example.test' -AccessRights Reviewer").And.Contain(":\\Orders");
        own[0].State.Should().Be(ConnectionAccessRequestStates.Open);
    }

    // Review fix 2026-12-21: the email claim can be a display name (PocSignInPerson falls back to the name claim); the request
    // is filed and its steps say why no PowerShell was written, so the admin still sees it.
    [Fact]
    public async Task ConnectionAccessRequests_RequesterNotAPlainAddress_FiledWithTheReasonOnly()
    {
        await _rig.ReadAsync("ann-sub", ConnectionRequestRig.Denied);

        (await FileAsync(person: ConnectionRequestRig.Person("ann-sub", "Ann O\u2019Brien"))).Should().BeTrue();

        using var scope = _rig.Scope();
        var steps = (await _rig.Inbox(scope).OwnAsync(ConnectionRequestRig.Person(), default)).Single().Steps;
        steps.Should().StartWith("# The user").And.Contain("is not a plain address").And.NotContain("Add-MailboxFolderPermission");
        steps.Split('\n').Should().ContainSingle();
    }

    [Fact]
    public async Task ConnectionAccessRequests_SecondOpen_Refused()
    {
        await _rig.ReadAsync("ann-sub", ConnectionRequestRig.Denied);

        (await FileAsync()).Should().BeTrue();
        (await FileAsync()).Should().BeFalse();
    }

    // Review fix 2026-12-21: the refusal stands by its structured code; a refusal whose words merely quote Graph's does not.
    [Fact]
    public async Task ConnectionAccessRequests_RefusalWordsWithoutCode_NothingFiled()
    {
        await _rig.ReadAsync("ann-sub", "Folder 'Graph answered 403 (ErrorAccessDenied)' is not in the slice.", code: null);

        (await FileAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task ConnectionAccessRequests_NotAdmitted_NothingFiled()
    {
        await _rig.ReadAsync("ann-sub", ConnectionRequestRig.Denied);
        _rig.Admission.Setup(a => a.RefusalAsync(It.IsAny<AgentSmith.Contracts.Pocs.PocSignInViewer>(), It.IsAny<CancellationToken>())).ReturnsAsync("not listed");

        (await FileAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task ConnectionAccessRequests_RefusalNoLongerStands_NothingFiled()
    {
        await _rig.ReadAsync("ann-sub", ConnectionRequestRig.Denied);
        await _rig.ReadAsync("ann-sub", null);

        (await FileAsync()).Should().BeFalse();
        (await FileAsync(person: ConnectionRequestRig.Person("bob-sub", "bob@example.test"))).Should().BeFalse("bob was never refused");
    }

    [Fact]
    public async Task ConnectionAccessRequests_NotAssignedOrNotDelegated_NothingFiled()
    {
        await _rig.ReadAsync("ann-sub", ConnectionRequestRig.Denied);

        (await FileAsync(poc: 999)).Should().BeFalse();
        _rig.Mail = _rig.Mail with { Mode = AgentSmith.Contracts.Models.ConfigStudio.ConnectionModes.Technical };
        (await FileAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task ConnectionAccessRequests_Done_RequesterSeesNote()
    {
        await _rig.ReadAsync("ann-sub", ConnectionRequestRig.Denied);
        await FileAsync();
        using var scope = _rig.Scope();
        var inbox = _rig.Inbox(scope);
        var id = (await inbox.OwnAsync(ConnectionRequestRig.Person(), default))[0].Id;

        (await inbox.AnswerAsync(Admin(), id, ConnectionAccessRequestStates.Done, new ConnectionAccessAnswer(" Granted Reviewer on Inbox and Orders. "), default)).Should().BeTrue();
        (await inbox.AnswerAsync(Admin(), id, ConnectionAccessRequestStates.Declined, null, default)).Should().BeFalse("an answered request stays answered");

        var own = (await inbox.OwnAsync(ConnectionRequestRig.Person(), default)).Single();
        (own.State, own.Note, own.AnsweredBy).Should().Be((ConnectionAccessRequestStates.Done, "Granted Reviewer on Inbox and Orders.", "admin-sub"));
        (await inbox.OwnAsync(ConnectionRequestRig.Person("bob-sub"), default)).Should().BeEmpty();
    }

    private async Task<bool> FileAsync(long? poc = null, ClaimsPrincipal? person = null)
    {
        using var scope = _rig.Scope();
        return await _rig.Filing(scope).FileAsync(person ?? ConnectionRequestRig.Person(), "MAILBOX", new ConnectionAccessAsk(poc ?? _rig.PocId), default);
    }

    private static ClaimsPrincipal Admin() => new(new ClaimsIdentity([new Claim("sub", "admin-sub")], "test"));
}
