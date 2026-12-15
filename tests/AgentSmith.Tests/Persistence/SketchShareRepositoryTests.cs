using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Data.Sqlite;

namespace AgentSmith.Tests.Persistence;

/// <summary>2026-12-14-666cb: a share is found by its token until it is revoked, listed by conversation while it stands, and
/// revoked only within its own conversation.</summary>
public sealed class SketchShareRepositoryTests : IDisposable
{
    private readonly SqliteConnection _connection = MigratedStoreTemplate.OpenCopy();

    public void Dispose() => _connection.Dispose();

    [Fact]
    public async Task FindActiveByToken_AfterRevoke_ResolvesToNothing()
    {
        var row = Share("tok-1", "s1");
        await Repository().AddAsync(row, default);

        (await Repository().FindActiveByTokenAsync("tok-1", default))!.SetId.Should().Be("mock-1");
        (await Repository().FindActiveByTokenAsync("tok-unknown", default)).Should().BeNull();

        (await Repository().RevokeAsync("s1", row.Id, "ann", DateTimeOffset.UtcNow, default)).Should().BeTrue();

        (await Repository().FindActiveByTokenAsync("tok-1", default)).Should().BeNull();
        (await Repository().ActiveOfAsync(["s1"], default)).Should().BeEmpty();
    }

    [Fact]
    public async Task Revoke_AShareOfAnotherConversation_ChangesNothing()
    {
        var row = Share("tok-2", "s1");
        await Repository().AddAsync(row, default);
        await Repository().AddAsync(Share("tok-3", "s2"), default);

        (await Repository().RevokeAsync("s2", row.Id, "bob", DateTimeOffset.UtcNow, default)).Should().BeFalse();

        (await Repository().FindActiveByTokenAsync("tok-2", default)).Should().NotBeNull();
        (await Repository().ActiveOfAsync(["s1", "s2"], default)).Select(s => s.Token).Should().Equal("tok-2", "tok-3");
    }

    private SketchShareRepository Repository() => new(MigratedStoreTemplate.Context(_connection));

    private static SketchShare Share(string token, string sessionId) =>
        new() { Token = token, SessionId = sessionId, SetId = "mock-1", CreatedBy = "ann" };
}
