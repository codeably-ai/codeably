using AgentSmith.Application.Services.Filing;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Domain.Models;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Services.Acts;
using AgentSmith.Server.Services.Investigations;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace AgentSmith.Tests.Investigations;

/// <summary>2026-12-20-7534h: a conversation an investigation's finding came back to is marked; a revised draft keeps the
/// mark and carries it into its filing, and the mark clears once the marked proposal is filed.</summary>
public sealed class ConversationReviewMarkTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly AgentSmithDbContext _context;
    private readonly IServiceScopeFactory _scopes;

    public ConversationReviewMarkTests()
    {
        _connection.Open();
        _context = new AgentSmithDbContext(Options());
        MigratedStoreTemplate.CopyInto(_context);
        var services = new ServiceCollection();
        services.AddScoped<IUnitOfWork>(_ => new AgentSmithDbContext(Options()));
        _scopes = services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task SpecDialogOutcomeFlow_RevisedDraft_KeepsHumanReview()
    {
        var harness = new SpecDialogDecisionHarness(_context, sink: Mock.Of<IOutcomeSink>());
        var opened = await harness.OpenAsync("dashboard", "d-7534h");
        await MarkAsync(opened.JobId);
        var state = (await harness.Sessions.GetOpenByThreadAsync("dashboard", "d-7534h", default))!;

        await harness.Flow().HandleAsync(state, Spec("p1"), default);
        await harness.Flow().HandleAsync(state, Spec("p1-revised"), default);

        var revised = (await harness.Sessions.GetOpenByThreadAsync("dashboard", "d-7534h", default))!;
        revised.HumanReview.Should().BeTrue("a revision of the fix is the same fix a person has to review");
        ConversationApproval.Request(revised, Spec("p1-revised"), mayStartRuns: true).HumanReview.Should().BeTrue();
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(0, true)]
    public async Task SpecFiling_MarkedProposalFiled_ClearsConversationMark(int filed, bool stillMarked)
    {
        var harness = new SpecDialogDecisionHarness(_context, sink: Mock.Of<IOutcomeSink>());
        var opened = await harness.OpenAsync("dashboard", "d-7534h-file");
        await MarkAsync(opened.JobId);
        FilingRequest? sent = null;
        var runs = new Mock<IActRun>();
        runs.Setup(r => r.RunAsync("sample", PipelinePresets.FileName, It.IsAny<IReadOnlyDictionary<string, object>>(), null, null))
            .Callback<string, string, IReadOnlyDictionary<string, object>, TicketId?, string?>((_, _, seeds, _, _) =>
            {
                sent = (FilingRequest)seeds[ContextKeys.FilingRequest];
                ((FilingReportSlot)seeds[ContextKeys.FilingReport]).Report = new FilingReport(
                    [.. Enumerable.Range(1, filed).Select(i => new FiledTicket($"https://tracker/{i}", "fix") { TicketId = $"{i}" })], null);
            })
            .ReturnsAsync(CommandResult.Ok("filed"));

        await new FilingRun(runs.Object, new ConversationReviewMark(_scopes)).RunAsync(opened with { HumanReview = true }, Spec("p1"), true);

        sent!.HumanReview.Should().BeTrue("the filing marks the tickets it files");
        (await new ConversationReviewMark(_scopes).IsMarkedAsync(opened.JobId, default)).Should().Be(stillMarked);
    }

    private async Task MarkAsync(string conversation)
    {
        await using var db = new AgentSmithDbContext(Options());
        await db.Set<SpecDialogSession>().Where(s => s.SessionId == conversation)
            .ExecuteUpdateAsync(r => r.SetProperty(s => s.HumanReview, true));
        _context.ChangeTracker.Clear();
    }

    private static SpecOutcome Spec(string id) => new(new SpecDraft(id, $"goal of {id}", $"spec: {id}", []));

    private DbContextOptions<AgentSmithDbContext> Options() =>
        new DbContextOptionsBuilder<AgentSmithDbContext>().UseSqlite(_connection).Options;
}
