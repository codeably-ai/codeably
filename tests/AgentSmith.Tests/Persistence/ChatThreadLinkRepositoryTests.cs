using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Infrastructure.Persistence.Services.Translators;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Data.Sqlite;

namespace AgentSmith.Tests.Persistence;

/// <summary>
/// 2026-12-06-d153b: one link per thread, bound to one conversation once, and a card taken off it by one caller only —
/// so two replicas never link a thread twice, bind it twice or clear one card twice.
/// </summary>
public sealed class ChatThreadLinkRepositoryTests : IDisposable
{
    private readonly SqliteConnection _connection = MigratedStoreTemplate.OpenCopy();

    public void Dispose() => _connection.Dispose();

    [Fact]
    public async Task AddAsync_TheSameThreadTwice_TheSecondIsRefused()
    {
        (await Repository().AddAsync(Link("d1"), default)).Should().BeTrue();
        (await Repository().AddAsync(Link("d2"), default)).Should().BeFalse();

        (await Repository().FindByThreadAsync("SLACK", "T1", default))!.DialogId.Should().Be("d1");
    }

    [Fact]
    public async Task BindAsync_ABoundLink_IsNotBoundAgain()
    {
        await Repository().AddAsync(Link("d1"), default);
        var id = (await Repository().FindUnboundByDialogAsync("d1", default))!.Id;

        (await Repository().BindAsync(id, "s1", default)).Should().BeTrue();
        (await Repository().BindAsync(id, "s2", default)).Should().BeFalse();

        (await Repository().FindBySessionAsync("s1", default)).Should().NotBeNull();
        (await Repository().FindUnboundByDialogAsync("d1", default)).Should().BeNull();
    }

    [Fact]
    public async Task TakeCardAsync_TwoCallers_OnlyTheFirstTakesIt()
    {
        await Repository().AddAsync(Link("d1"), default);
        var id = (await Repository().FindByThreadAsync("slack", "T1", default))!.Id;
        await Repository().SetCardAsync(id, "m-1", "p1", default);

        (await Repository().TakeCardAsync(id, "p0", default)).Should().BeFalse("another proposal's card is not this one");
        (await Repository().TakeCardAsync(id, "p1", default)).Should().BeTrue();
        (await Repository().TakeCardAsync(id, "p1", default)).Should().BeFalse();
        (await Repository().FindByThreadAsync("slack", "T1", default))!.CardMessageId.Should().BeNull();
    }

    private ChatThreadLinkRepository Repository() =>
        new(MigratedStoreTemplate.Context(_connection), new SqliteUniqueViolationTranslator());

    private static ChatThreadLink Link(string dialogId) => new()
    {
        Platform = "slack", ChannelId = "C1", ThreadId = "T1", DialogId = dialogId, Project = "shop", LinkedBy = "ada",
        LinkedAt = DateTimeOffset.UtcNow,
    };
}
