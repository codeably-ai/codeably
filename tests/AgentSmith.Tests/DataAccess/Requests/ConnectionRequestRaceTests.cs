using AgentSmith.Contracts.Data;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Infrastructure.Persistence.Services;
using AgentSmith.Infrastructure.Persistence.Services.Translators;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Tests.DataAccess.Requests;

/// <summary>
/// Review fix 2026-12-21 (09b1b): the races behind a check-then-insert, made deterministic — a row a concurrent writer
/// stored is slipped in just before this save. A second open request meets the unique open index and is answered as
/// already open; a second first Test of a connection meets the unique connection index and is answered as not stored.
/// </summary>
public sealed class ConnectionRequestRaceTests : IDisposable
{
    private readonly SqliteConnection _connection = MigratedStoreTemplate.OpenCopy();
    private readonly SlipInFirst _slip = new();
    private readonly ServiceProvider _services;

    public ConnectionRequestRaceTests() => _services = new ServiceCollection()
        .AddScoped(_ => new AgentSmithDbContext(new DbContextOptionsBuilder<AgentSmithDbContext>().UseSqlite(_connection).AddInterceptors(_slip).Options))
        .AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<AgentSmithDbContext>())
        .AddSingleton<IUniqueViolationTranslator, SqliteUniqueViolationTranslator>()
        .AddScoped<ConnectionAccessRequestRepository>()
        .BuildServiceProvider();

    public void Dispose()
    {
        _services.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task ConnectionAccessRequestRepository_ConcurrentFilingWonTheIndex_AlreadyOpen()
    {
        _slip.Row = Request();
        using var scope = _services.CreateScope();

        (await scope.ServiceProvider.GetRequiredService<ConnectionAccessRequestRepository>().AddOpenAsync(Request(), default)).Should().BeFalse();

        (await Rows().CountAsync(r => r.State == ConnectionAccessRequestStates.Open)).Should().Be(1);
    }

    [Fact]
    public async Task ConnectionAccessRequestRepository_AnsweredOneDoesNotBlockANewOne()
    {
        using (var scope = _services.CreateScope())
        {
            var requests = scope.ServiceProvider.GetRequiredService<ConnectionAccessRequestRepository>();
            (await requests.AddOpenAsync(Request(), default)).Should().BeTrue();
            (await requests.AnswerAsync((await Rows().SingleAsync()).Id, ConnectionAccessRequestStates.Done, null, "admin", 1, default)).Should().BeTrue();
        }

        using var next = _services.CreateScope();
        (await next.ServiceProvider.GetRequiredService<ConnectionAccessRequestRepository>().AddOpenAsync(Request(), default)).Should().BeTrue();
    }

    [Fact]
    public async Task DbConnectionScopeTests_ConcurrentFirstTestWonTheIndex_NotStored()
    {
        _slip.Row = new ConnectionScopeTest { Connection = "mailbox", Fingerprint = "f", State = ConnectionScopeStates.Scoped, By = "Bob" };
        var stored = new DbConnectionScopeTests(_services.GetRequiredService<IServiceScopeFactory>());

        var saved = await stored.SaveAsync(new ConnectionScopeTestRecord("MAILBOX", "f", ConnectionScopeStates.NoAccess, 403, null, null, null, "Ada", DateTimeOffset.UtcNow), default);

        saved.Should().BeFalse();
        (await stored.LatestAsync("mailbox", default))!.By.Should().Be("Bob");
    }

    private static ConnectionAccessRequest Request() => new()
    {
        Connection = "mailbox", Mailbox = "support@example.test", Principal = "ann-sub", Name = "Ann", PocId = 7, Steps = "# x",
        State = ConnectionAccessRequestStates.Open,
    };

    private IQueryable<ConnectionAccessRequest> Rows() => MigratedStoreTemplate.Context(_connection).Set<ConnectionAccessRequest>().AsNoTracking();

    /// <summary>Stores <see cref="Row"/> through a context of its own just before the intercepted save, once.</summary>
    private sealed class SlipInFirst : SaveChangesInterceptor
    {
        public object? Row { get; set; }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Row is { } row && eventData.Context?.Database.GetDbConnection() is SqliteConnection connection)
            {
                Row = null;
                await using var other = MigratedStoreTemplate.Context(connection);
                other.Add(row);
                await other.SaveChangesAsync(cancellationToken);
            }
            return result;
        }
    }
}
