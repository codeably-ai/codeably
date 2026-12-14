using AgentSmith.Application.Services;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Tests.Delivery;

/// <summary>
/// 2026-12-14-666cf: the Delivery reads over a real migrated store — the search before the ceiling, the PoC runs by id,
/// the chip counts unbounded by the ceiling, the time split's sources and the PoC links; and their SQL on SQL Server and
/// PostgreSQL.
/// </summary>
public sealed class DeliveryFilterRepositoryTests : IDisposable
{
    private static readonly DateTimeOffset T = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly string From = RunIdGenerator.TimestampOf(T);
    private static readonly string To = RunIdGenerator.TimestampOf(T.AddDays(1));
    private readonly SqliteConnection _connection = MigratedStoreTemplate.OpenCopy();

    public void Dispose() => _connection.Dispose();

    [Fact]
    public async Task ReadAsync_Search_NarrowsBeforeTheCeiling_AndMatchesARepositoryName()
    {
        var old = Seed("alpha", T.AddHours(1), title: "Invoice export");
        for (var i = 0; i < 3; i++) Seed("alpha", T.AddHours(2 + i));
        await using (var ctx = Context())
        {
            ctx.RunRepos.Add(new RunRepo { RunId = old, RepoName = "billing-api" });
            await ctx.SaveChangesAsync();
        }

        var byRepo = await Attempts().ReadAsync(ProjectScope.Everything, From, To, "BILLING", 1, CancellationToken.None);
        var byTitle = await Attempts().ReadAsync(ProjectScope.Everything, From, To, "invoice", 1, CancellationToken.None);
        var byId = await Attempts().ReadAsync(ProjectScope.Everything, From, To, old[..19], 1, CancellationToken.None);

        byRepo.Rows.Select(r => r.RunId).Should().Equal([old], "the newer runs do not match and so take no place under the ceiling");
        byRepo.Truncated.Should().BeFalse();
        byTitle.Rows.Should().ContainSingle();
        byId.Rows.Should().ContainSingle();
    }

    [Fact]
    public async Task PocRunsAsync_ReadsTheNamedPocRunsOfTheWindow_WithoutATicket()
    {
        var deploy = Seed("poc-lena", T.AddHours(1), "poc-deploy", ticket: "", actor: "lena");
        var build = Seed("poc-lena", T.AddHours(2), "poc-build", ticket: "");
        var stop = Seed("poc-lena", T.AddHours(3), "poc-stop", ticket: "");
        var late = Seed("poc-lena", T.AddDays(2), "poc-deploy", ticket: "");

        var read = await Attempts().PocRunsAsync([deploy, build, stop, late], From, To, null, [], 10, CancellationToken.None);
        var searched = await Attempts().PocRunsAsync([deploy, build], From, To, "stock board", [deploy], 10, CancellationToken.None);

        read.Rows.Select(r => r.RunId).Should().Equal(build, deploy);
        read.Rows.Single(r => r.RunId == deploy).CauseActor.Should().Be("lena");
        searched.Rows.Select(r => r.RunId).Should().Equal([deploy], "the PoC's title matched, so its runs pass whole");
        (await Attempts().PocRunsAsync([], From, To, null, [], 10, CancellationToken.None)).Rows.Should().BeEmpty();
    }

    [Fact]
    public async Task TicketRunsAsync_CountsWholeWhenTheRowReadIsTruncated_WithTheStarter()
    {
        Seed("alpha", T.AddHours(1), actor: "lena");
        Seed("alpha", T.AddHours(2), actor: "lena");
        Seed("alpha", T.AddHours(3), channel: "pickup");
        Seed("alpha", T.AddHours(4), "spec-derive", trigger: "webhook");

        var read = await Attempts().ReadAsync(ProjectScope.Everything, From, To, null, 2, CancellationToken.None);
        await using var ctx = Context();
        var counts = await new DeliveryFacetRepository(ctx).TicketRunsAsync(ProjectScope.Everything, From, To, null, CancellationToken.None);

        read.Truncated.Should().BeTrue();
        counts.Where(c => c.Pipeline == "code").Sum(c => c.Count).Should().Be(3);
        counts.Should().Contain(c => c.Starter == "lena" && c.Count == 2 && c.IsFinished)
            .And.Contain(c => c.Starter == "pickup").And.Contain(c => c.Starter == "webhook" && c.Pipeline == "spec-derive");
    }

    [Fact]
    public async Task DeliveryTime_StepSumsAndLaunches_KeepTheCiAndDeployStepsApart()
    {
        var run = Seed("poc-lena", T.AddHours(1), "poc-deploy", ticket: "");
        await using (var ctx = Context())
        {
            ctx.RunSteps.AddRange(
                Step(run, 1, "PocPipelineBuildCommand", 600, 1000, 2000), Step(run, 2, "GitOpsCommitCommand:poc", 30, 0, 0),
                Step(run, 3, "PocIntakeCommand", 20, 500, 0));
            ctx.Set<RunSegment>().Add(new RunSegment { RunId = run, EventSeq = 1, StartedAt = T, EndedAt = T.AddMinutes(20), EndStatus = "success" });
            await ctx.SaveChangesAsync();
        }
        await using var read = Context();
        var times = new DeliveryTimeRepository(read);

        var sums = await times.StepSumsAsync([run], CancellationToken.None);
        var segments = await times.SegmentsAsync([run], CancellationToken.None);

        sums.Should().BeEquivalentTo([new DeliveryStepSum(run, true, 630, 1000, 2000), new DeliveryStepSum(run, false, 20, 500, 0)]);
        segments.Should().ContainSingle().Which.EndStatus.Should().Be("success");
    }

    [Fact]
    public async Task DeliveryPocLinks_ReadTheAuditEntriesRevisionsAndConversationsOfThePocs()
    {
        await using (var ctx = Context())
        {
            ctx.Set<PocAuditEntry>().AddRange(
                new PocAuditEntry { PocId = 7, Act = "deployed", Actor = "p-1", RunId = "r-old" },
                new PocAuditEntry { PocId = 7, Act = "stopped", Actor = "p-1" },
                new PocAuditEntry { PocId = 8, Act = "deployed", Actor = "p-2", RunId = "r-other" });
            ctx.Set<PocRevision>().Add(new PocRevision { PocId = 7, Number = 1, Actor = "p-1", RunId = "r-new", State = "validated" });
            ctx.Set<SpecDialogSession>().Add(new SpecDialogSession { SessionId = "s1", PocId = 7, TranscriptJson = "[]" });
            ctx.Set<SpecDialogSession>().Add(new SpecDialogSession { SessionId = "s2", TranscriptJson = "[]" });
            await ctx.SaveChangesAsync();
        }
        await using var read = Context();
        var links = new DeliveryPocLinkRepository(read);

        var runs = await links.RunLinksAsync([7], CancellationToken.None);
        var conversations = await links.ConversationsAsync([7], CancellationToken.None);

        runs.Should().BeEquivalentTo([new DeliveryPocRunLink(7, "r-old", "p-1", "deployed"), new DeliveryPocRunLink(7, "r-new", "p-1", null)]);
        conversations.Should().ContainSingle().Which.PocId.Should().Be(7);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DeliveryQueries_TranslateOnSqlServerAndPostgres(bool sqlServer)
    {
        var builder = new DbContextOptionsBuilder<AgentSmithDbContext>();
        var options = sqlServer
            ? builder.UseSqlServer("Server=localhost;Database=x;TrustServerCertificate=True").Options
            : builder.UseNpgsql("Host=localhost;Database=x").Options;
        using var ctx = new AgentSmithDbContext(options);

        var facets = new DeliveryFacetRepository(ctx).TicketRunGroups(ProjectScope.Of(["alpha"]), From, To, "lena").ToQueryString();
        var steps = new DeliveryTimeRepository(ctx).StepSums(["r1"]).ToQueryString();

        facets.Should().Contain("GROUP BY").And.Contain("CASE");
        steps.Should().Contain("GROUP BY");
    }

    private DeliveryAttemptRepository Attempts() => new(Context());

    private string Seed(
        string project, DateTimeOffset at, string pipeline = "code", string ticket = "T-1", string? title = null,
        string? actor = null, string? channel = null, string? trigger = null)
    {
        var id = RunIdGenerator.Generate(at);
        using var ctx = Context();
        ctx.Runs.Add(new Run
        {
            Id = id, Project = project, Pipeline = pipeline, TicketId = ticket, TicketTitle = title, Trigger = trigger,
            Status = "success", StartedAt = at, FinishedAt = at.AddMinutes(5),
        });
        if (actor is not null || channel is not null)
            ctx.Set<RunAttempt>().Add(new RunAttempt { RunId = id, CauseActor = actor, CauseChannel = channel });
        ctx.SaveChanges();
        return id;
    }

    private static RunStep Step(string runId, int index, string command, double seconds, long llmMs, long sandboxMs) => new()
    {
        RunId = runId, EventSeq = index, StepIndex = index, StepName = command, CommandName = command, Status = "success",
        DurationSeconds = seconds, LlmMs = llmMs, SandboxMs = sandboxMs,
    };

    private AgentSmithDbContext Context() =>
        new(new DbContextOptionsBuilder<AgentSmithDbContext>().UseSqlite(_connection).Options);
}
