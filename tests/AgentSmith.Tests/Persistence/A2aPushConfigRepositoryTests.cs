using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Tests.Persistence;

/// <summary>2026-12-15-4d80c: a push config is stored and read back within its conversation and registrant, counted and
/// found by its client id there, unique per (conversation, registrant, id) — a dialog id reopened as another conversation
/// sees none of an earlier one's — removed by row, and swept with its conversation without touching another's.</summary>
public sealed class A2aPushConfigRepositoryTests : IDisposable
{
    private readonly SqliteConnection _connection = MigratedStoreTemplate.OpenCopy();

    public void Dispose() => _connection.Dispose();

    [Fact]
    public async Task Add_RoundTripsWithinItsConversationAndRegistrant()
    {
        var row = await Repository().AddAsync(Config("p-1", "s1", "d-1"), default);
        await Repository().AddAsync(Config("p-1", "s2", "d-2"), default);
        await Repository().AddAsync(Config("p-1", "s1", "d-1", "bob"), default);

        var listed = await Repository().OfOwnerAsync("s1", "ann", default);

        listed.Should().ContainSingle().Which.Should().BeEquivalentTo(new { row.Id, ConfigId = "p-1", SessionId = "s1",
            Url = "https://93.184.216.34/hook", AuthScheme = "Bearer", Registrant = "ann" });
        (await Repository().CountAsync("s1", "ann", default)).Should().Be(1, "bob's config is his own");
        (await Repository().FindAsync("s1", "ann", "p-1", default))!.Id.Should().Be(row.Id);
        (await Repository().FindAsync("s1", "ann", "p-9", default)).Should().BeNull();
        (await Repository().DeleteAsync(row.Id, default)).Should().Be(1);
        (await Repository().OfOwnerAsync("s1", "ann", default)).Should().BeEmpty();
        (await Repository().OfOwnerAsync("s1", "bob", default)).Should().ContainSingle();
    }

    [Fact]
    public async Task ADialogIdReopenedAsAnotherConversation_SeesNoneOfTheEarlierOnes()
    {
        await Repository().AddAsync(Config("p-1", "s-closed", "d-1"), default);

        (await Repository().CountAsync("s-reopened", "ann", default)).Should().Be(0);
        (await Repository().OfOwnerAsync("s-reopened", "ann", default)).Should().BeEmpty();
        (await Repository().FindAsync("s-reopened", "ann", "p-1", default)).Should().BeNull();
        await Repository().AddAsync(Config("p-1", "s-reopened", "d-1"), default); // the same id, the new conversation
    }

    [Fact]
    public async Task Add_TheSameIdTwiceForOneRegistrant_ViolatesTheUniqueIndex()
    {
        await Repository().AddAsync(Config("p-1", "s1", "d-1"), default);

        var again = () => Repository().AddAsync(Config("p-1", "s1", "d-1"), default);

        await again.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task DeleteBySession_SweepsThatConversationsConfigsOnly()
    {
        var gone = await Repository().AddAsync(Config("p-1", "s1", "d-1"), default);
        await Repository().AddAsync(Config("p-2", "s1", "d-1"), default);
        await Repository().AddAsync(Config("p-1", "s2", "d-2"), default);

        (await Repository().IdsOfSessionAsync("s1", default)).Should().HaveCount(2).And.Contain(gone.Id);
        (await Repository().DeleteBySessionAsync("s1", default)).Should().Be(2);

        (await Repository().OfOwnerAsync("s1", "ann", default)).Should().BeEmpty();
        (await Repository().OfOwnerAsync("s2", "ann", default)).Should().ContainSingle();
    }

    private A2aPushConfigRepository Repository() => new(MigratedStoreTemplate.Context(_connection));

    private static A2aPushConfig Config(string configId, string sessionId, string dialogId, string registrant = "ann") => new()
    {
        ConfigId = configId, SessionId = sessionId, DialogId = dialogId, Url = "https://93.184.216.34/hook", AuthScheme = "Bearer",
        Registrant = registrant,
    };
}
