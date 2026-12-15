using System.Security.Cryptography;
using AgentSmith.Contracts.Models;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Infrastructure.Persistence.Services.Secrets;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Tests.Secrets;

/// <summary>2026-12-15-4d80c: a stored secret opens under the key that wrapped it, and says why not — no key, another key,
/// a tampered value; and a ring without a key is unavailable, naming the variable to set.</summary>
public sealed class StoredSecretOpenerTests : IDisposable
{
    private readonly SqliteConnection _connection = MigratedStoreTemplate.OpenCopy();
    private readonly MasterKeyRing _keys = Ring();

    public void Dispose() => _connection.Dispose();

    [Fact]
    public async Task Open_UnderItsKey_ReturnsTheValue()
    {
        var row = await StoredAsync();

        StoredSecretOpener.Open(_keys, new SecretEnvelope(), row, out var reason, out var failure).Should().Be("tok-1");
        (reason, failure).Should().Be((null, null));
    }

    [Fact]
    public async Task Open_WithoutAKey_OrUnderAnother_SaysWhy()
    {
        var row = await StoredAsync();

        StoredSecretOpener.Open(new MasterKeyRing(_ => null), new SecretEnvelope(), row, out var none, out _).Should().BeNull();
        StoredSecretOpener.Open(Ring(), new SecretEnvelope(), row, out var other, out _).Should().BeNull();

        none.Should().Be("no master key is configured");
        other.Should().Contain("neither the current nor the previous one");
    }

    [Fact]
    public async Task Open_ATamperedValue_CarriesTheFailure()
    {
        var row = await StoredAsync();
        row.Ciphertext[0] ^= 0xFF;

        StoredSecretOpener.Open(_keys, new SecretEnvelope(), row, out var reason, out var failure).Should().BeNull();

        reason.Should().Contain("did not open under its key");
        failure.Should().NotBeNull();
    }

    [Fact]
    public void UnavailableOf_NamesTheVariable_OrIsNullWithAKey()
    {
        StoredSecretRepository.UnavailableOf(new MasterKeyRing(_ => null)).Should().Contain(MasterKeyRing.Variable);
        StoredSecretRepository.UnavailableOf(_keys).Should().BeNull();
    }

    private async Task<StoredSecret> StoredAsync()
    {
        await using (var db = MigratedStoreTemplate.Context(_connection))
            await new StoredSecretRepository(db, _keys, new SecretEnvelope(), TimeProvider.System)
                .SetAsync(SecretScope.A2aPush(1), A2aPushSecretValues.Token, new SecretInput("tok-1"), "ann", default);
        await using var read = MigratedStoreTemplate.Context(_connection);
        return await read.Set<StoredSecret>().AsNoTracking().SingleAsync();
    }

    private static MasterKeyRing Ring()
    {
        var key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        return new MasterKeyRing(name => name == MasterKeyRing.Variable ? key : null);
    }
}
