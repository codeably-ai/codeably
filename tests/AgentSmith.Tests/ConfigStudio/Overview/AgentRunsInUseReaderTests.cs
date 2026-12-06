using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Models.ConfigOverview;
using AgentSmith.Server.Services.Config.Overview;
using AgentSmith.Tests.Server.Auth;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Data.Sqlite;

namespace AgentSmith.Tests.ConfigStudio.Overview;

/// <summary>
/// 2026-12-06-6e96a: model places are counted per deployment, so two agents on one deployment show the same count and the
/// lowest limit set on it; an agent on another deployment counts its own, and no limit is null.
/// </summary>
public sealed class AgentRunsInUseReaderTests : IDisposable
{
    private readonly SqliteConnection _connection = MigratedStoreTemplate.OpenCopy();
    private readonly AgentSmithDbContext _db;

    public AgentRunsInUseReaderTests() => _db = MigratedStoreTemplate.Context(_connection);

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task AgentRunsInUse_TwoAgentsOnOneDeployment_ShareTheCountAndTheLimit()
    {
        var claude = new AgentConfig { Type = "claude", Model = "sonnet", MaxConcurrentRuns = 2 };
        var reviewer = new AgentConfig { Type = "claude", Model = "sonnet" };
        var openai = new AgentConfig { Type = "openai", Model = "gpt-5" };
        Hold(claude, "run-1", "run-2");
        Hold(openai, "run-3");
        await _db.SaveChangesAsync();
        var config = new AgentSmithConfig { Agents = { ["claude"] = claude, ["reviewer"] = reviewer, ["openai"] = openai } };

        var views = await new AgentRunsInUseReader(new ProjectScopeUnderTest.FixedLoader(config), _db).ReadAsync(CancellationToken.None);

        views.Should().Equal(
            new AgentRunsInUseView("claude", 2, 2),
            new AgentRunsInUseView("openai", 1, null),
            new AgentRunsInUseView("reviewer", 2, 2));
    }

    private void Hold(AgentConfig agent, params string[] runs)
    {
        for (var slot = 0; slot < runs.Length; slot++)
            _db.Add(new ModelRunSlot { Key = ModelRunSlotKey.For(agent), Slot = slot, RunId = runs[slot], AcquiredAt = DateTimeOffset.UtcNow });
    }
}
