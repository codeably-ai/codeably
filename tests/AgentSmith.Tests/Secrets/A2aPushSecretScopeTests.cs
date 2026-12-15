using AgentSmith.Contracts.Models;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Infrastructure.Persistence.Services.Secrets;
using AgentSmith.Tests.Pocs.Variables;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Tests.Secrets;

/// <summary>2026-12-15-4d80c: a webhook's values live under 'a2a-push:{row id}' — the scope parses, fits the Scope column
/// for any row id, names its row and no other kind's; its rows open for a delivery, are covered by the master key
/// re-wrap, and an unopenable one says why.</summary>
public sealed class A2aPushSecretScopeTests : IDisposable
{
    private readonly SecretStoreRig _rig = new();
    private readonly CancellationToken _ct = CancellationToken.None;

    public void Dispose() => _rig.Dispose();

    [Fact]
    public void Scope_ParsesFitsTheColumnAndNamesItsRow()
    {
        var scope = SecretScope.A2aPush(long.MaxValue);

        scope.Text.Should().Be($"a2a-push:{long.MaxValue}");
        scope.Text.Length.Should().BeLessThanOrEqualTo(SecretScope.MaxLength);
        SecretScope.Parse(scope.Text).Should().Be(scope);
        scope.A2aPushConfigId.Should().Be(long.MaxValue);
        (scope.PocId, scope.ProjectEntityId, scope.IsInstallation).Should().Be(((long?)null, (long?)null, false));
        SecretScope.Parse("a2a-push:x").Should().BeNull();
    }

    [Fact]
    public async Task Read_OpensTheValues_AndARewrapCoversThem()
    {
        await _rig.SetAsync(SecretScope.A2aPush(7), A2aPushSecretValues.Credentials, "cred-value-1");
        await _rig.SetAsync(SecretScope.A2aPush(7), A2aPushSecretValues.Token, "token-value-1");
        using var other = new SecretStoreRig();
        var next = new MasterKeyRing(name => name switch
        {
            MasterKeyRing.Variable => other.Key, "CODEABLY_SECRET_MASTER_KEY_PREVIOUS" => _rig.Key, _ => null,
        });

        (await new StoredSecretRepository(_rig.Db(), next, new SecretEnvelope(), TimeProvider.System).RewrapAsync(_ct)).Should().Be(2);

        var opened = (await _rig.PushValues(next).ReadAsync([7, 8], _ct)).Should().ContainSingle().Which;
        opened.Key.Should().Be(7);
        (opened.Value.Credentials!.Reveal(), opened.Value.Token!.Reveal(), opened.Value.Unreadable).Should().Be(("cred-value-1", "token-value-1", null));
    }

    [Fact]
    public async Task Read_AValueWrappedByAnUnknownKey_SaysWhy()
    {
        await _rig.SetAsync(SecretScope.A2aPush(7), A2aPushSecretValues.Credentials, "cred-value-1");
        await using (var db = _rig.Db())
            await db.Database.ExecuteSqlRawAsync("UPDATE StoredSecrets SET KeyId = 'gone'", _ct);

        var opened = (await _rig.PushValues().ReadAsync([7], _ct))[7];

        opened.Credentials.Should().BeNull();
        opened.Unreadable.Should().Contain("credentials").And.Contain("master key gone");
    }
}
