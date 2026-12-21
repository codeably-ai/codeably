using System.Text.Json;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Runs;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Services.Investigations;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Investigations;

/// <summary>2026-12-20-7534h: an ended investigation comes back to its conversation exactly once — the replica whose
/// compare-and-set clears the slot returns it — as the asking poster's message with the conversation marked, or, when it
/// failed, as its reason with no turn; a conversation someone holds waits for the next pass.</summary>
public sealed class InvestigationReturnTests : IDisposable
{
    private const string RunId = "run-inv";
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly Mock<IRunOutcomeReader> _outcomes = new();
    private readonly FakeReplies _replies = new();
    private readonly IServiceScopeFactory _scopes;

    public InvestigationReturnTests()
    {
        _connection.Open();
        using (var context = new AgentSmithDbContext(Options())) MigratedStoreTemplate.CopyInto(context);
        var services = new ServiceCollection();
        services.AddScoped<IUnitOfWork>(_ => new AgentSmithDbContext(Options()));
        services.AddScoped<IInvestigationReplies>(_ => _replies);
        _scopes = services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
    }

    public void Dispose() => _connection.Dispose();

    [Fact]
    public async Task InvestigationReturn_ClaimedTwice_ReturnsOnce()
    {
        await SeedAsync();
        Ended(RunStatuses.Success, "Investigation run-inv found (confidence high): the pool is exhausted");

        await Task.WhenAll(Return().ReturnOnceAsync(default), Return().ReturnOnceAsync(default));
        await Return().ReturnOnceAsync(default);

        _replies.Findings.Should().ContainSingle().Which.Should().Be(("ann", true, "Investigation run-inv found (confidence high): the pool is exhausted"));
        var row = await RowAsync();
        (row.InvestigationRunId, row.InvestigationPosterJson, row.HumanReview).Should().Be((null, null, true));
    }

    [Fact]
    public async Task InvestigationReturn_FailedRun_PostsReasonWithoutTurn()
    {
        await SeedAsync();
        Ended(RunStatuses.Failed, "The investigation master answered no finding");

        await Return().ReturnOnceAsync(default);

        _replies.Failures.Should().ContainSingle().Which.Should().Contain("answered no finding");
        _replies.Findings.Should().BeEmpty();
        (await RowAsync()).HumanReview.Should().BeFalse("nothing came back to review");
    }

    [Fact]
    public async Task InvestigationReturn_ConversationHeld_WaitsForNextPass()
    {
        await SeedAsync(holder: "bob");
        Ended(RunStatuses.Success, "found");

        await Return().ReturnOnceAsync(default);
        _replies.Findings.Should().BeEmpty();
        (await RowAsync()).InvestigationRunId.Should().Be(RunId);

        await using (var db = new AgentSmithDbContext(Options()))
            await db.Set<SpecDialogSession>().ExecuteUpdateAsync(r => r.SetProperty(s => s.HolderId, (string?)null));
        await Return().ReturnOnceAsync(default);
        _replies.Findings.Should().ContainSingle();
    }

    [Fact]
    public async Task InvestigationReturn_RunStillRunning_IsLeft()
    {
        await SeedAsync();
        _outcomes.Setup(o => o.ReadAsync(RunId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RunOutcome(RunStatuses.Running, false, null, []));

        await Return().ReturnOnceAsync(default);

        (_replies.Findings.Count + _replies.Failures.Count).Should().Be(0);
        (await RowAsync()).InvestigationRunId.Should().Be(RunId);
    }

    private InvestigationReturn Return() => new(_scopes, _outcomes.Object, NullLogger<InvestigationReturn>.Instance);

    private void Ended(string status, string summary) =>
        _outcomes.Setup(o => o.ReadAsync(RunId, It.IsAny<CancellationToken>())).ReturnsAsync(new RunOutcome(status, true, summary, []));

    private async Task SeedAsync(string? holder = null)
    {
        await using var db = new AgentSmithDbContext(Options());
        db.Set<SpecDialogSession>().Add(new SpecDialogSession
        {
            SessionId = "conv-1", Platform = "dashboard", ChannelId = "d-1", ThreadId = "d-1", UserId = "owner", Project = "p",
            LastActivityAt = DateTimeOffset.UtcNow, InvestigationRunId = RunId, HolderId = holder,
            InvestigationPosterJson = JsonSerializer.Serialize(new InvestigationPoster("ann", "Ann", true)),
        });
        await db.SaveChangesAsync();
    }

    private async Task<SpecDialogSession> RowAsync()
    {
        await using var db = new AgentSmithDbContext(Options());
        return await db.Set<SpecDialogSession>().AsNoTracking().SingleAsync();
    }

    private DbContextOptions<AgentSmithDbContext> Options() =>
        new DbContextOptionsBuilder<AgentSmithDbContext>().UseSqlite(_connection).Options;

    private sealed class FakeReplies : IInvestigationReplies
    {
        public List<(string Poster, bool MayStartRuns, string Text)> Findings { get; } = [];

        public List<string> Failures { get; } = [];

        public Task FailedAsync(SpecDialogSession session, string runId, string reason, CancellationToken ct)
        {
            lock (Failures) Failures.Add(reason);
            return Task.CompletedTask;
        }

        public Task FindingAsync(SpecDialogSession session, string runId, string finding, InvestigationPoster poster, CancellationToken ct)
        {
            lock (Findings) Findings.Add((poster.Id, poster.MayStartRuns, finding));
            return Task.CompletedTask;
        }
    }
}
