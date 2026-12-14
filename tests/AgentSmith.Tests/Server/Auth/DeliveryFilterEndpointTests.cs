using System.Net;
using System.Text.Json;
using AgentSmith.Application.Services;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using static AgentSmith.Tests.Server.Auth.ProjectScopeAuthorityFixture;

namespace AgentSmith.Tests.Server.Auth;

/// <summary>
/// 2026-12-14-666cf: GET /api/delivery's filters and PoC rows on a booted server. Each filter narrows the answer and a
/// value it does not know answers 400 naming the parameter; the PoC rows follow who may see a PoC — its owner and
/// co-makers, pocs.admin every one — and a project selection leaves them out. The server is shared by the class, so
/// every ticket and PoC is unique to its test.
/// </summary>
[Trait("TestProcess", "env-2")]
[Collection(EnvVarCollection.Name)]
public sealed class DeliveryFilterEndpointTests(ProjectScopeAuthorityFixture fixture) : IClassFixture<ProjectScopeAuthorityFixture>
{
    [Fact]
    public async Task Delivery_EachFilter_NarrowsTheRows()
    {
        var at = DateTimeOffset.UtcNow.AddHours(-1);
        await fixture.SeedAsync(async db =>
        {
            Add(db, "FX-1", at, title: "Checkout coupon", actor: "lena-fx");
            Add(db, "FX-2", at.AddMinutes(1), status: "failed", channel: "pickup");
            Add(db, "FX-3", at.AddMinutes(2), pipeline: "spec-derive");
            await db.SaveChangesAsync();
        });

        Ids(await ReadAsync(AlphaTeam, "q=coupon")).Should().Equal("FX-1");
        Ids(await ReadAsync(AlphaTeam, "kind=spec")).Should().Contain("FX-3").And.NotContain(["FX-1", "FX-2"]);
        Ids(await ReadAsync(AlphaTeam, "outcome=failed")).Should().Contain("FX-2").And.NotContain("FX-1");
        Ids(await ReadAsync(AlphaTeam, "startedBy=lena-fx")).Should().Equal("FX-1");
        var today = DateTimeOffset.UtcNow.ToString("yyyy-MM-dd");
        var range = await ReadAsync(AlphaTeam, $"from={today}&to={today}");
        (range.GetProperty("period").GetString(), range.GetProperty("slots").GetArrayLength()).Should().Be(("range", 24));
        Ids(range).Should().Contain("FX-1");
        Ids(await ReadAsync(AlphaTeam, "from=2020-01-01&to=2020-01-31")).Should().NotContain("FX-1");
    }

    [Fact]
    public async Task Delivery_Facets_CountUnderTheOtherSelections_AndEchoTheFilter()
    {
        await fixture.SeedAsync(async db =>
        {
            Add(db, "FC-1", DateTimeOffset.UtcNow.AddHours(-1), actor: "facet-fx");
            await db.SaveChangesAsync();
        });

        var root = await ReadAsync(AlphaTeam, "startedBy=facet-fx");

        Chip(root, "startedBy", "facet-fx").Should().Be(1);
        Chip(root, "kinds", "code").Should().Be(1, "the kind chips count under the started-by selection");
        root.GetProperty("filter").GetProperty("startedBy")[0].GetString().Should().Be("facet-fx");
        root.GetProperty("time").GetProperty("otherSeconds").GetDouble().Should().BeGreaterThan(0);
    }

    [Theory]
    [InlineData("kind=year", "kind")]
    [InlineData("outcome=lost", "outcome")]
    [InlineData("from=yesterday&to=2026-12-01", "from")]
    [InlineData("from=2026-12-14&to=2026-12-01", "to")]
    [InlineData("from=0001-01-01&to=9999-12-31", "from/to")]
    public async Task Delivery_BadValue_Is400NamingTheParameter(string query, string named)
    {
        var response = await fixture.Server.Client.SendAsync(fixture.As(Admins, HttpMethod.Get, $"/api/delivery?{query}"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain(named);
    }

    [Fact]
    public async Task Delivery_PocRows_FollowWhoMaySeeThePoc()
    {
        var (shared, other, owned) = await SeedPocsAsync();

        var coMaker = await ReadAsync(AlphaTeam, "kind=poc");
        var admin = await ReadAsync(Admins, "kind=poc");
        var narrowed = await ReadAsync(AlphaTeam, "project=alpha");

        Ids(coMaker).Should().Contain([$"poc:{shared}", $"poc:{owned}"], "a co-maker and an owner see the PoC")
            .And.NotContain($"poc:{other}");
        Ids(admin).Should().Contain([$"poc:{shared}", $"poc:{other}"]);
        Ids(narrowed).Should().NotContain(id => id.StartsWith("poc:"));
        Strings(coMaker, "projects").Should().NotContain(p => p.StartsWith("poc-"));
    }

    [Fact]
    public async Task Delivery_PocRow_DeployIsMerged_BuildTurnContributes_AndStartersAreNamed()
    {
        var (shared, _, _) = await SeedPocsAsync();

        var row = (await ReadAsync(AlphaTeam, "kind=poc")).GetProperty("tickets").EnumerateArray()
            .Single(t => t.GetProperty("ticketId").GetString() == $"poc:{shared}");

        (row.GetProperty("kind").GetString(), row.GetProperty("title").GetString()).Should().Be(("poc", $"Board {shared}"));
        row.GetProperty("pocId").GetInt64().Should().Be(shared);
        row.GetProperty("mergedAt").ValueKind.Should().Be(JsonValueKind.String, "a delivered poc-deploy is deployed");
        row.GetProperty("attempts").EnumerateArray().Select(a => a.GetProperty("startedBy").GetString())
            .Should().Equal(["Alpha Person", "Xavier"], "the retried run through its audit entry, the deploy through its own");
        var turn = row.GetProperty("contributing").EnumerateArray().Should().ContainSingle().Subject;
        (turn.GetProperty("pipeline").GetString(), turn.GetProperty("startedBy").GetString()).Should().Be(("poc-build", "Lena"));
        row.GetProperty("costUsd").GetDecimal().Should().Be(3.6m, "two attempts and the build turn");
    }

    private async Task<(long Shared, long Other, long Owned)> SeedPocsAsync()
    {
        long shared = 0, other = 0, owned = 0;
        var at = DateTimeOffset.UtcNow.AddHours(-2);
        await fixture.SeedAsync(async db =>
        {
            var a = Poc("owner-x", "Xavier", ("alpha-team-person", "Alpha Person"));
            var b = Poc("owner-y", "Yara");
            var c = Poc("alpha-team-person", "Alpha Person");
            db.AddRange(a, b, c);
            await db.SaveChangesAsync();
            (shared, other, owned) = (a.Id, b.Id, c.Id);
            a.Title = $"Board {a.Id}";
            var retried = Add(db, "", at, pipeline: "poc-deploy", status: "failed", project: a.Project);
            var deployed = Add(db, "", at.AddMinutes(10), pipeline: "poc-deploy", project: a.Project);
            var built = Add(db, "", at.AddMinutes(20), pipeline: "poc-build", project: a.Project);
            var unshaped = Add(db, "", at.AddMinutes(25), pipeline: "poc-build", project: a.Project);
            var theirs = Add(db, "", at.AddMinutes(30), pipeline: "poc-deploy", project: b.Project);
            var mine = Add(db, "", at.AddMinutes(35), pipeline: "poc-deploy", project: c.Project);
            db.AddRange(
                new PocAuditEntry { PocId = a.Id, Act = "overruled", Actor = "alpha-team-person", RunId = retried },
                new PocAuditEntry { PocId = a.Id, Act = "deployed", Actor = "owner-x", RunId = deployed },
                new PocRevision { PocId = a.Id, Number = 1, Actor = "owner-x", RunId = deployed, State = "validated" },
                new PocRevision { PocId = b.Id, Number = 1, Actor = "owner-y", RunId = theirs, State = "validated" },
                new PocRevision { PocId = c.Id, Number = 1, Actor = "alpha-team-person", RunId = mine, State = "validated" },
                Conversation(a.Id, built, "Lena"), Conversation(null, unshaped, "Max"));
            await db.SaveChangesAsync();
        });
        return (shared, other, owned);
    }

    private static Poc Poc(string owner, string ownerName, params (string Principal, string Name)[] makers)
    {
        var key = Guid.NewGuid().ToString("N")[..8];
        return new Poc
        {
            Name = key, Title = key, Address = key, LiveName = key, Project = $"poc-{owner}", Target = "t", Owner = owner,
            OwnerName = ownerName, State = "running",
            Makers = [.. makers.Select(m => new PocMaker { Principal = m.Principal, Name = m.Name, AddedBy = owner })],
        };
    }

    private static SpecDialogSession Conversation(long? pocId, string runId, string author) => new()
    {
        SessionId = Guid.NewGuid().ToString("N"), PocId = pocId,
        TranscriptJson = SpecDialogSessionMapper.WriteTranscript(
        [
            new TranscriptTurn(TranscriptRole.User, "make it blue", DateTimeOffset.UtcNow, Author: author),
            new TranscriptTurn(TranscriptRole.Assistant, "done", DateTimeOffset.UtcNow, RunId: runId),
        ]),
    };

    private static string Add(
        AgentSmithDbContext db, string ticket, DateTimeOffset at, string pipeline = "code", string status = "success",
        string? title = null, string? actor = null, string? channel = null, string project = "alpha")
    {
        var id = RunIdGenerator.Generate(at);
        db.Add(new Run
        {
            Id = id, Project = project, Pipeline = pipeline, TicketId = ticket, TicketTitle = title, Status = status,
            StartedAt = at, FinishedAt = at.AddMinutes(10), CostTotalUsd = 1.2m,
        });
        if (actor is not null || channel is not null) db.Add(new RunAttempt { RunId = id, CauseActor = actor, CauseChannel = channel });
        return id;
    }

    private async Task<JsonElement> ReadAsync(string group, string query)
    {
        var response = await fixture.Server.Client.SendAsync(fixture.As(group, HttpMethod.Get, $"/api/delivery?period=day&{query}"));
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
    }

    private static List<string> Ids(JsonElement root) =>
        [.. root.GetProperty("tickets").EnumerateArray().Select(t => t.GetProperty("ticketId").GetString()!)
            .Where(id => !id.StartsWith("D-"))];

    private static int Chip(JsonElement root, string dimension, string value) =>
        root.GetProperty("facets").GetProperty(dimension).EnumerateArray()
            .Single(c => c.GetProperty("value").GetString() == value).GetProperty("count").GetInt32();

    private static List<string> Strings(JsonElement root, string name) =>
        [.. root.GetProperty(name).EnumerateArray().Select(n => n.GetString()!)];
}
