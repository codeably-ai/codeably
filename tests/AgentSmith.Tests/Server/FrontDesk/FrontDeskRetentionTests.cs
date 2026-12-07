using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Infrastructure.Persistence.Services.Translators;
using AgentSmith.Server.Services.Hosting;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Server.FrontDesk;

/// <summary>
/// 2026-12-07-dce3d: the daily retention pass deletes a front-desk exchange idle past dialogue.front_desk_retention_days,
/// never one a turn holds; 0 keeps them; a failing run prune does not skip it.
/// </summary>
public sealed class FrontDeskRetentionTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
    private readonly SqliteConnection _connection = MigratedStoreTemplate.OpenCopy();
    private readonly ServiceProvider _services;
    private readonly AgentSmithConfig _config = new();

    public FrontDeskRetentionTests() =>
        _services = new ServiceCollection()
            .AddScoped<IUnitOfWork>(_ => MigratedStoreTemplate.Context(_connection))
            .AddSingleton<IUniqueViolationTranslator, SqliteUniqueViolationTranslator>()
            .AddScoped<FrontDeskThreadRepository>()
            .BuildServiceProvider(); // no RunRetentionService: the run prune fails on every pass

    public void Dispose()
    {
        _services.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task FrontDeskRetention_IdleExchange_IsRemoved()
    {
        await ExchangeAsync("T-old", lastMessage: Now.AddDays(-31));

        (await RemoveIdleAsync()).Should().Be(1);
        (await HasExchangeAsync("T-old")).Should().BeFalse();
    }

    [Fact]
    public async Task FrontDeskRetention_RecentExchange_IsKept()
    {
        await ExchangeAsync("T-new", lastMessage: Now.AddDays(-29));

        (await RemoveIdleAsync()).Should().Be(0);
        (await HasExchangeAsync("T-new")).Should().BeTrue();
    }

    [Fact]
    public async Task FrontDeskRetention_ClaimedThread_IsKeptWhateverItsAge()
    {
        await InScopeAsync(r => r.TryClaimAsync("slack", "T-held", "tok", Now.AddMinutes(5).UtcTicks, Now.AddDays(-90), default));

        (await RemoveIdleAsync()).Should().Be(0);
        (await HasExchangeAsync("T-held")).Should().BeTrue("a turn holds the thread");
    }

    [Fact]
    public async Task FrontDeskRetention_ZeroDays_RemovesNothing()
    {
        await ExchangeAsync("T-old", lastMessage: Now.AddDays(-400));
        _config.Dialogue.FrontDeskRetentionDays = 0;

        await Pass().PassAsync(default);

        (await HasExchangeAsync("T-old")).Should().BeTrue();
    }

    [Fact]
    public async Task RunRetentionPass_RunPruneFailure_StillRemovesIdleExchanges()
    {
        await ExchangeAsync("T-old", lastMessage: Now.AddDays(-31));

        await Pass().PassAsync(default);

        (await HasExchangeAsync("T-old")).Should().BeFalse("the front-desk removal runs in a try of its own");
    }

    private RunRetentionHostedService Pass()
    {
        var loader = new Mock<IConfigurationLoader>();
        loader.Setup(l => l.LoadConfig(It.IsAny<string>())).Returns(_config);
        return new RunRetentionHostedService(_services, loader.Object, new ServerContext("codeably.yml"),
            new SettableClock { Now = Now }, NullLogger<RunRetentionHostedService>.Instance);
    }

    private async Task ExchangeAsync(string threadId, DateTimeOffset lastMessage)
    {
        await InScopeAsync(r => r.TryClaimAsync("slack", threadId, "tok", lastMessage.AddMinutes(5).UtcTicks, lastMessage, default));
        await InScopeAsync(r => r.ReleaseAsync("slack", threadId, "tok", "[]", lastMessage, default));
    }

    private Task<int> RemoveIdleAsync() => InScopeAsync(r => r.RemoveIdleAsync(Now.AddDays(-30), Now.UtcTicks, default));

    private async Task<bool> HasExchangeAsync(string threadId) =>
        await InScopeAsync(r => r.TranscriptAsync("slack", threadId, default)) is not null;

    private async Task<T> InScopeAsync<T>(Func<FrontDeskThreadRepository, Task<T>> op)
    {
        await using var scope = _services.CreateAsyncScope();
        return await op(scope.ServiceProvider.GetRequiredService<FrontDeskThreadRepository>());
    }
}
