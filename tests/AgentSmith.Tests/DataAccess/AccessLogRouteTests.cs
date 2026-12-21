using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Services.Acts;
using AgentSmith.Server.Services.Data;
using AgentSmith.Tests.Pocs;
using AgentSmith.Tests.Pocs.Variables;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static AgentSmith.Tests.Pocs.PocsAuthorityFixture;

namespace AgentSmith.Tests.DataAccess;

/// <summary>
/// 2026-12-20-7534f, on an enforcing SQLite-backed server: the access log route filters by PoC and period, narrows a maker to
/// the PoCs they act on, answers no anonymous caller; the purge run deletes what is older than
/// data_layer.access_log_retention_days, and a pass right after a purge starts none.
/// </summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class AccessLogRouteTests(PocVariablesFixture fixture) : IClassFixture<PocVariablesFixture>
{
    private readonly PocImportClient _client = new(fixture);

    [Fact]
    public async Task AccessLogRoute_FilterByPocAndPeriod_ReturnsOnlyThose()
    {
        var (mine, other) = (await SeedPocAsync("log-period", "poc-ann"), await SeedPocAsync("log-period-b", "poc-bob"));
        var now = DateTimeOffset.UtcNow;
        await SeedEntriesAsync(Entry(mine, now.AddDays(-1)), Entry(mine, now.AddDays(-10)), Entry(other, now.AddDays(-1)));

        var page = await PageAsync(Admins, $"poc={mine}&from={Uri.EscapeDataString(now.AddDays(-2).ToString("O"))}&to={Uri.EscapeDataString(now.ToString("O"))}");

        page.Should().ContainSingle().Which.GetProperty("pocId").GetInt64().Should().Be(mine);
    }

    [Fact]
    public async Task AccessLogRoute_Maker_SeesOnlyOwnPocs()
    {
        var (mine, other) = (await SeedPocAsync("log-maker", "poc-ann"), await SeedPocAsync("log-maker-b", "poc-bob"));
        await SeedEntriesAsync(Entry(mine, DateTimeOffset.UtcNow), Entry(other, DateTimeOffset.UtcNow), Entry(null, DateTimeOffset.UtcNow));

        var ann = await PageAsync(Ann, string.Empty);
        var admin = await PageAsync(Admins, string.Empty);

        ann.Select(e => e.GetProperty("pocId").GetInt64()).Should().OnlyContain(id => id == mine).And.NotBeEmpty();
        admin.Select(e => e.GetProperty("pocId").ValueKind == JsonValueKind.Null ? 0 : e.GetProperty("pocId").GetInt64())
            .Should().Contain([mine, other, 0], "connections.write reads every entry, runs without a PoC included");
    }

    [Fact]
    public async Task AccessLogRoute_Anonymous_Returns401()
    {
        var answer = await fixture.Server.Client.GetAsync("/api/data/access-log");

        answer.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AccessLogPurge_OlderThanRetention_Deleted()
    {
        var poc = await SeedPocAsync("log-purge", "poc-ann");
        await SeedEntriesAsync(Entry(poc, DateTimeOffset.UtcNow.AddDays(-400)), Entry(poc, DateTimeOffset.UtcNow.AddDays(-300)));

        await using var scope = fixture.Server.Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<IActRun>()
            .RunAsync(InstallationScope.Name, PipelinePresets.DataAccessPurgeName, new Dictionary<string, object>());

        result.IsSuccess.Should().BeTrue(result.Message);
        var left = await _client.ReadAsync(db => db.Set<DataAccessEntry>().Where(e => e.PocId == poc).ToListAsync());
        left.Should().ContainSingle().Which.AtTicks.Should().BeGreaterThan(DateTimeOffset.UtcNow.AddDays(-365).UtcTicks);
    }

    [Fact]
    public async Task AccessLogPurgePass_PurgedWithinADay_StartsNone()
    {
        var service = fixture.Server.Services.GetRequiredService<DataAccessPurgeHostedService>();
        // The run projection that records a run's row does not run on this host: the purge's row is written as it would be.
        await _client.ReadAsync(db =>
        {
            db.Add(new Run
            {
                Id = "2026-12-21T00-00-00Z-purge", Project = InstallationScope.Name, Pipeline = PipelinePresets.DataAccessPurgeName,
                TicketId = string.Empty, Status = AgentSmith.Contracts.Runs.RunStatuses.Success,
                StartedAt = DateTimeOffset.UtcNow.AddHours(-2), FinishedAt = DateTimeOffset.UtcNow.AddHours(-1),
            });
            return db.SaveChangesAsync();
        });

        (await service.PassAsync(default)).Should().BeFalse("the purge finished an hour ago");
    }

    private async Task<List<JsonElement>> PageAsync(string group, string query)
    {
        var answer = await _client.CallAsync(group, HttpMethod.Get, $"/api/data/access-log?{query}");
        answer.StatusCode.Should().Be(HttpStatusCode.OK, await answer.Content.ReadAsStringAsync());
        var body = await answer.Content.ReadFromJsonAsync<JsonElement>();
        return [.. body.GetProperty("entries").EnumerateArray()];
    }

    private Task<long> SeedPocAsync(string name, string project) =>
        _client.ReadAsync(async db => (await PocRows.AddAsync(db, PocRows.Poc(name, project))).Id);

    private Task SeedEntriesAsync(params DataAccessEntry[] entries) => _client.ReadAsync(async db =>
    {
        db.AddRange(entries);
        return await db.SaveChangesAsync();
    });

    private static DataAccessEntry Entry(long? poc, DateTimeOffset at) => new()
    {
        AtTicks = at.UtcTicks, Connection = "shop", CallerKind = poc is null ? DataAccessWords.Agent : DataAccessWords.App,
        PocId = poc, RunId = poc is null ? "run-log" : null, Principal = poc is null ? null : "ann-person",
        Action = DataAccessWords.Query, Outcome = DataAccessWords.Answered,
    };
}
