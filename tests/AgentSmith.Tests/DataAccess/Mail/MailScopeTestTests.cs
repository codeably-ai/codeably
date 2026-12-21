using System.Net;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Infrastructure.Persistence.Entities;
using System.Security.Claims;
using System.Text.Json;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Services.Connections.Mail;
using AgentSmith.Server.Services.Connections.Requests;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Moq;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Tests.DataAccess.Mail;

/// <summary>2026-12-21-09b1a: the scope Test against stubbed Entra and Graph — roles first, then the mailbox, then the probe;
/// stored with the connection's fingerprint, Graph's status and code only, both reads in the access log.</summary>
public sealed class MailScopeTestTests : IDisposable
{
    private static readonly ConnectionOwner Admin = new("admin-sub", "Ada Admin");
    private readonly TechnicalMailRig _rig = new();

    public void Dispose() => _rig.Dispose();

    [Fact]
    public async Task MailScopeTest_MailboxAnswers_ProbeRefused_Scoped()
    {
        var outcome = await _rig.Test().RunAsync(_rig.Connection, Admin, default);

        outcome.Test.State.Should().Be(ConnectionScopeStates.Scoped, outcome.Reason);
        (outcome.Test.MailboxStatus, outcome.Test.ProbeStatus, outcome.Test.ProbeCode).Should().Be((200, 403, "ErrorAccessDenied"));
        var stored = await _rig.Stored().LatestAsync("MAILBOX", default);
        stored!.Fingerprint.Should().Be(_rig.Fingerprints.Of(_rig.Connection));
        (stored.State, stored.By).Should().Be((ConnectionScopeStates.Scoped, "Ada Admin"));
        _rig.Data.Logged.Should().HaveCount(2).And.OnlyContain(e => e.Action == DataAccessWords.Test && e.Caller.Principal == "admin-sub");
    }

    [Fact]
    public async Task MailScopeTest_ProbeAnswers_Unrestricted()
    {
        _rig.Probe = HttpStatusCode.OK;

        var outcome = await _rig.Test().RunAsync(_rig.Connection, Admin, default);

        outcome.Test.State.Should().Be(ConnectionScopeStates.Unrestricted);
        outcome.Reason.Should().Contain("ceo@example.test");
    }

    [Fact]
    public async Task MailScopeTest_RolesHoldMailRead_Unrestricted()
    {
        _rig.Roles = ["Mail.Read"];

        var outcome = await _rig.Test().RunAsync(_rig.Connection, Admin, default);

        outcome.Test.State.Should().Be(ConnectionScopeStates.Unrestricted);
        outcome.Reason.Should().Contain("Mail.Read");
        _rig.Http.Requests.Should().NotContain(r => r.Url.Contains("graph.microsoft.com"), "a tenant-wide grant needs no read to be seen");
    }

    [Fact]
    public async Task MailScopeTest_MailboxRefused_NoAccess()
    {
        _rig.Mailbox = HttpStatusCode.Forbidden;

        var outcome = await _rig.Test().RunAsync(_rig.Connection, Admin, default);

        outcome.Test.State.Should().Be(ConnectionScopeStates.NoAccess);
        _rig.Http.Requests.Should().NotContain(r => r.Url.Contains("ceo@example.test"), "the probe is read only once the mailbox answered");
    }

    [Fact]
    public async Task MailScopeTest_ProbeNotFound_Failed()
    {
        (_rig.Probe, _rig.ProbeCode) = (HttpStatusCode.NotFound, "ErrorInvalidUser");

        var outcome = await _rig.Test().RunAsync(_rig.Connection, Admin, default);

        outcome.Test.State.Should().Be(ConnectionScopeStates.Failed);
        (outcome.Test.ProbeStatus, outcome.Test.ProbeCode).Should().Be((404, "ErrorInvalidUser"));
    }

    [Fact]
    public async Task MailScopeTest_StoresNoMessageIds()
    {
        await _rig.Test().RunAsync(_rig.Connection, Admin, default);

        var row = await _rig.Delegated.Db().Set<ConnectionScopeTest>().AsNoTracking().SingleAsync();
        System.Text.Json.JsonSerializer.Serialize(row).Should().NotContain(TechnicalMailRig.MessageId);
        _rig.Data.Logged.Should().NotContain(e => (e.QueryJson ?? string.Empty).Contains(TechnicalMailRig.MessageId));
        _rig.Http.Requests.Where(r => r.Url.Contains("graph.microsoft.com")).Should().OnlyContain(r => r.Url.Contains("$top=1") && r.Url.Contains("$select=id"));
    }

    [Fact]
    public async Task MailScopeTest_LogCannotBeWritten_Failed()
    {
        _rig.Data.LogFails = true;

        var outcome = await _rig.Test().RunAsync(_rig.Connection, Admin, default);

        outcome.Test.State.Should().Be(ConnectionScopeStates.Failed);
        outcome.Reason.Should().Contain("access log");
    }

    // 2026-12-21-09b1b: the Test's reader is the admin who would run the steps, so a no_access result carries them.
    [Fact]
    public async Task MailScopeTestRoute_NoAccess_CarriesTheScopeSteps()
    {
        _rig.Mailbox = HttpStatusCode.Forbidden;
        var store = new Mock<IConfigStore>();
        store.Setup(s => s.GetMcpServers()).Returns([_rig.Connection]);
        var route = new MailScopeTestRoute(store.Object, _rig.Test(), _rig.Stored(), _rig.Fingerprints, new ConnectionRequestSteps());

        var result = await route.RunAsync(_rig.Connection.Id, new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "admin-sub")])), default);

        var view = JsonSerializer.SerializeToElement(((IValueHttpResult)result).Value);
        view.GetProperty("state").GetString().Should().Be(ConnectionScopeStates.NoAccess);
        view.GetProperty("steps").GetString().Should().Contain("New-ManagementScope").And.Contain("support@example.test");
    }
}
