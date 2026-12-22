using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Tests.DataAccess.Delegated;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.DataAccess.Mail;

/// <summary>2026-12-21-09b1a: a technical mail connection reads only after its last Test found it scoped under its current
/// fingerprint, then with the app's token; a token turned tenant-wide refuses the read and marks the Test unrestricted.</summary>
public sealed class TechnicalMailReadTests : IDisposable
{
    private readonly TechnicalMailRig _rig = new();
    private readonly DataLayerDoubles _d;

    public TechnicalMailReadTests()
    {
        _d = new DataLayerDoubles(_rig.Connection, ["mailbox"]);
        _d.Connector.SetupGet(c => c.Type).Returns(ConnectionTypes.Mail);
    }

    public void Dispose() => _rig.Dispose();

    [Fact]
    public async Task DataAccessRule_TechnicalMailUntested_Refused()
    {
        var refusal = await _d.Rule().RefusalAsync(_rig.Connection, DataLayerDoubles.App(), DataAccessWords.Query, default);

        refusal.Should().Contain("has not been tested");
    }

    [Fact]
    public async Task DataAccessRule_FingerprintChanged_Refused()
    {
        Tested(ConnectionScopeStates.Scoped, _d.Fingerprints.Of(_rig.Connection with { ProbeMailbox = "other@example.test" }));

        var refusal = await _d.Rule().RefusalAsync(_rig.Connection, DataLayerDoubles.App(), DataAccessWords.Query, default);

        refusal.Should().Contain("changed since its scope Test");
    }

    [Fact]
    public async Task DataAccessRule_Scoped_Admitted()
    {
        Tested(ConnectionScopeStates.Scoped, _d.Fingerprints.Of(_rig.Connection));

        (await _d.Rule().RefusalAsync(_rig.Connection, DataLayerDoubles.App(), DataAccessWords.Query, default)).Should().BeNull();
        (await _d.Rule().RefusalAsync(_rig.Connection, DataLayerDoubles.Agent(), DataAccessWords.Query, default)).Should().BeNull();
    }

    [Fact]
    public async Task DataAccessRule_TestedUnrestricted_Refused()
    {
        Tested(ConnectionScopeStates.Unrestricted, _d.Fingerprints.Of(_rig.Connection));

        (await _d.Rule().RefusalAsync(_rig.Connection, DataLayerDoubles.App(), DataAccessWords.Query, default)).Should().Contain("found it unrestricted");
    }

    [Fact]
    public async Task DataLayer_Scoped_ReadsWithTheAppToken()
    {
        Tested(ConnectionScopeStates.Scoped, _d.Fingerprints.Of(_rig.Connection));
        _d.AppTokens.Setup(t => t.AccessForAsync(It.IsAny<McpServerEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DelegatedToken(new SecretInput("app-token"), null));

        var answer = await _d.Layer().QueryAsync("mailbox", new DataQuery("Inbox"), DataLayerDoubles.App(), default);

        answer.IsAnswered.Should().BeTrue(answer.Refusal);
        _d.Call!.AccessToken!.Reveal().Should().Be("app-token");
        _d.Tokens.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task MailAppTokens_TokenTurnedTenantWide_RefusedAndTestMarkedUnrestricted()
    {
        var stored = _rig.Stored();
        await stored.SaveAsync(new ConnectionScopeTestRecord("mailbox", _rig.Fingerprints.Of(_rig.Connection), ConnectionScopeStates.Scoped,
            200, null, 403, "ErrorAccessDenied", "Ada", DateTimeOffset.UtcNow), default);
        _rig.Roles = ["full_access_as_app"];

        var token = await _rig.Tokens().AccessForAsync(_rig.Connection, default);

        token.Token.Should().BeNull();
        token.Refusal.Should().Contain("full_access_as_app");
        (await stored.LatestAsync("mailbox", default))!.State.Should().Be(ConnectionScopeStates.Unrestricted);
    }

    [Fact]
    public async Task MailAppTokens_ScopedApp_GetsAGraphToken()
    {
        var token = await _rig.Tokens().AccessForAsync(_rig.Connection, default);

        token.Token.Should().NotBeNull(token.Refusal);
        _rig.Http.Requests.Single().Body.Should().Contain("client_id=mail-reader").And.Contain("scope=https://graph.microsoft.com/.default")
            .And.Contain(DelegatedRig.ClientSecret);
        _rig.Http.Requests.Single().Url.Should().Contain("/tenant-1/");
    }

    private void Tested(string state, string fingerprint) =>
        _d.ScopeTests.Setup(s => s.LatestAsync("mailbox", It.IsAny<CancellationToken>())).ReturnsAsync(
            new ConnectionScopeTestRecord("mailbox", fingerprint, state, 200, null, 403, "ErrorAccessDenied", "Ada", DateTimeOffset.UtcNow));
}
