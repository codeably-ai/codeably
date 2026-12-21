using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Services.Data;
using AgentSmith.Tests.Pocs;
using AgentSmith.Tests.Pocs.Variables;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Tests.DataAccess;

/// <summary>2026-12-20-7534f, on a fresh SQLite-backed server: the access log's purge pass is not gated on pocs.enabled — runs
/// read connections without any PoC — so with PoCs off it starts the purge run all the same.</summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class AccessLogPurgePassTests(PocVariablesFixture fixture) : IClassFixture<PocVariablesFixture>
{
    [Fact]
    public async Task AccessLogPurgePass_PocsDisabled_StartsPurge()
    {
        fixture.Pocs.Enabled = false;
        try
        {
            var client = new PocImportClient(fixture);
            await client.ReadAsync(db =>
            {
                db.Add(new DataAccessEntry
                {
                    AtTicks = DateTimeOffset.UtcNow.AddDays(-400).UtcTicks, Connection = "old", CallerKind = "agent", RunId = "run-old",
                    Action = "query", Outcome = "answered",
                });
                return db.SaveChangesAsync();
            });

            var started = await fixture.Server.Services.GetRequiredService<DataAccessPurgeHostedService>().PassAsync(default);

            started.Should().BeTrue();
            (await client.ReadAsync(db => db.Set<DataAccessEntry>().CountAsync(e => e.Connection == "old"))).Should().Be(0, "the purge run ran");
        }
        finally
        {
            fixture.Pocs.Enabled = true;
        }
    }
}
