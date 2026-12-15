using System.Security.Cryptography;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Infrastructure.Persistence.Services.Secrets;
using AgentSmith.Infrastructure.Persistence.Services.Translators;
using AgentSmith.Server.Services.A2a;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Tests.Server.A2a;

/// <summary>
/// 2026-12-15-4d80c: the webhooks over the migrated store and the real vault — a create writes the row and its two sealed
/// values or nothing at all, a second create of one id by one registrant is a conflict, a delete removes both, a
/// delivery opens them into the Authorization value and the token and skips a scheme without credentials, each
/// registrant sees only their own, and without a master key the targets say so.
/// </summary>
public sealed class A2aPushTargetsTests : IDisposable
{
    private readonly SqliteConnection _connection = MigratedStoreTemplate.OpenCopy();
    private readonly MasterKeyRing _keys = new(name => name == MasterKeyRing.Variable ? Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)) : null);

    public void Dispose() => _connection.Dispose();

    [Fact]
    public async Task Create_WritesTheRowAndItsValues_AndADeliveryOpensThem()
    {
        var targets = Targets();

        var stored = await targets.AddAsync(Input("p-1"), "Ann", default);

        stored.Should().Be(new A2aPushTarget("p-1", "d-1", "https://93.184.216.34/hook", "Bearer"));
        (await RowsAsync()).Select(r => (r.Name, r.SetBy)).Should().BeEquivalentTo([("credentials", "Ann"), ("token", "Ann")]);
        var delivery = (await targets.DeliveriesAsync(Ann, default)).Single();
        (delivery.Authorization!.Reveal(), delivery.Token!.Reveal(), delivery.Unreadable).Should().Be(("Bearer cred-1", "tok-1", null));
    }

    [Fact]
    public async Task Create_AVaultWriteThatFails_LeavesNeitherRowNorValue()
    {
        var create = () => Targets(failToken: true).AddAsync(Input("p-1"), "Ann", default);

        await create.Should().ThrowAsync<InvalidOperationException>();
        (await Targets().ListAsync(Ann, default)).Should().BeEmpty();
        (await RowsAsync()).Should().BeEmpty("the row and its values are written in one transaction");
    }

    [Fact]
    public async Task Delete_RemovesTheRowAndItsValues()
    {
        var targets = Targets();
        await targets.AddAsync(Input("p-1"), "Ann", default);
        await targets.AddAsync(Input("p-2"), "Ann", default);

        (await targets.DeleteAsync(Ann with { Registrant = "bob" }, "p-1", default)).Should().BeFalse("bob does not hold ann's webhook");
        (await targets.DeleteAsync(Ann, "p-1", default)).Should().BeTrue();
        (await targets.DeleteAsync(Ann, "p-1", default)).Should().BeFalse();

        (await targets.ListAsync(Ann, default)).Select(t => t.ConfigId).Should().Equal("p-2");
        (await targets.CountAsync(Ann, default)).Should().Be(1);
        (await targets.FindAsync(Ann, "p-2", default)).Should().NotBeNull();
        (await RowsAsync()).Should().HaveCount(2, "p-2's two values stay");
    }

    [Fact]
    public async Task Registrants_SeeOnlyTheirOwn_AndMayUseOneIdEach()
    {
        var targets = Targets();
        await targets.AddAsync(Input("p-1"), "Ann", default);
        await targets.AddAsync(Input("p-1", "bob"), "Bob", default);

        (await targets.ListAsync(Ann with { Registrant = "bob" }, default)).Should().ContainSingle();
        (await targets.FindAsync(Ann with { Registrant = "carol" }, "p-1", default)).Should().BeNull();
        (await targets.DeliveriesAsync(Ann with { Registrant = "carol" }, default)).Should().BeEmpty();
        (await targets.CountAsync(Ann, default)).Should().Be(1, "the cap counts the caller's own");
        (await targets.ListAsync(Ann with { SessionId = "s-reopened" }, default)).Should().BeEmpty();
    }

    [Fact]
    public async Task Create_TheSameIdTwice_IsAConflict()
    {
        var targets = Targets();
        await targets.AddAsync(Input("p-1"), "Ann", default);

        var again = () => targets.AddAsync(Input("p-1"), "Ann", default);

        (await again.Should().ThrowAsync<A2aPushConflictException>()).Which.Message.Should().Contain("p-1");
    }

    [Fact]
    public async Task Delivery_ASchemeWhoseCredentialsAreNotStored_IsUnreadable()
    {
        var targets = Targets();
        await targets.AddAsync(Input("p-1") with { Credentials = null }, "Ann", default);

        var delivery = (await targets.DeliveriesAsync(Ann, default)).Single();

        delivery.Authorization.Should().BeNull();
        delivery.Unreadable.Should().Contain("Bearer credentials are not stored");
    }

    [Fact]
    public void Unavailable_WithoutAMasterKey_SaysSo() =>
        Targets(keys: new MasterKeyRing(_ => null)).Unavailable.Should().Contain("No master key");

    [Fact]
    public void Unavailable_WithAMasterKey_IsNull() => Targets().Unavailable.Should().BeNull();

    private static readonly A2aPushOwner Ann = new("d-1", "s-1", "ann");

    private A2aPushTargets Targets(bool failToken = false, MasterKeyRing? keys = null)
    {
        var ring = keys ?? _keys;
        var services = new ServiceCollection()
            .AddScoped(_ => MigratedStoreTemplate.Context(_connection))
            .AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<AgentSmithDbContext>())
            .AddScoped<A2aPushConfigRepository>()
            .AddSingleton<IUniqueViolationTranslator, SqliteUniqueViolationTranslator>()
            .AddScoped<ISecretVault>(sp => new FailingVault(
                new StoredSecretRepository(sp.GetRequiredService<IUnitOfWork>(), ring, new SecretEnvelope(), TimeProvider.System), failToken))
            .BuildServiceProvider();
        var scopes = services.GetRequiredService<IServiceScopeFactory>();
        return new A2aPushTargets(scopes, new A2aPushSecretValues(scopes, ring, new SecretEnvelope()), ring);
    }

    private async Task<List<StoredSecret>> RowsAsync()
    {
        await using var db = MigratedStoreTemplate.Context(_connection);
        return await db.Set<StoredSecret>().AsNoTracking().ToListAsync();
    }

    private static A2aPushTargetInput Input(string id, string registrant = "ann") => new("d-1", "s-1", registrant, id, "https://93.184.216.34/hook", "Bearer",
        new SecretInput("cred-1"), new SecretInput("tok-1"));

    // The vault as it is, but a token write fails after the credentials were written.
    private sealed class FailingVault(ISecretVault inner, bool failToken) : ISecretVault
    {
        public string? Unavailable => inner.Unavailable;

        public string? KeySource => inner.KeySource;

        public Task SetAsync(SecretScope scope, string name, SecretInput value, string setBy, CancellationToken ct) =>
            failToken && name == A2aPushSecretValues.Token
                ? throw new InvalidOperationException("the vault failed")
                : inner.SetAsync(scope, name, value, setBy, ct);

        public Task<bool> DeleteAsync(SecretScope scope, string name, CancellationToken ct) => inner.DeleteAsync(scope, name, ct);

        public Task<int> RewrapAsync(CancellationToken ct) => inner.RewrapAsync(ct);

        public Task<IReadOnlyList<StoredSecretState>> StatesAsync(SecretScope scope, CancellationToken ct) => inner.StatesAsync(scope, ct);
    }
}
