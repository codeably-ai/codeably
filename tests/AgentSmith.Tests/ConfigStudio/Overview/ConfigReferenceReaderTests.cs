using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Infrastructure.Core.Services.Configuration.Studio;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Services;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;

namespace AgentSmith.Tests.ConfigStudio.Overview;

/// <summary>
/// 2026-12-06-6e96a: the stored reference graph read back as stored — every ConfigRef row once, the types spelled as
/// stored; the file-backed store stores none.
/// </summary>
public sealed class ConfigReferenceReaderTests : IDisposable
{
    private readonly ServerStateStore _store = new();

    public void Dispose() => _store.Dispose();

    [Fact]
    public async Task DbConfigReferenceReader_StoredRows_AreReadAsStored()
    {
        await using (var db = _store.Context())
        {
            db.ConfigEntities.Add(new ConfigEntity { EntityType = ConfigDocTypes.Agent, EntityId = "claude", Doc = "{}", Version = 1 });
            db.ConfigEntities.Add(new ConfigEntity { EntityType = ConfigDocTypes.Tracker, EntityId = "issues", Doc = "{}", Version = 1 });
            db.ConfigRefs.Add(new ConfigRef { FromType = ConfigDocTypes.Project, FromId = "beta", ToType = ConfigDocTypes.Agent, ToId = "claude" });
            db.ConfigRefs.Add(new ConfigRef { FromType = ConfigDocTypes.Project, FromId = "alpha", ToType = ConfigDocTypes.Tracker, ToId = "issues" });
            await db.SaveChangesAsync();
        }

        var references = await new DbConfigReferenceReader(_store.ScopeFactory).ReadAllAsync(CancellationToken.None);

        references.Should().Equal(
            new ConfigReference(ConfigDocTypes.Project, "alpha", ConfigDocTypes.Tracker, "issues"),
            new ConfigReference(ConfigDocTypes.Project, "beta", ConfigDocTypes.Agent, "claude"));
    }

    [Fact]
    public async Task FileConfigReferenceReader_AnswersNone()
    {
        (await new FileConfigReferenceReader().ReadAllAsync(CancellationToken.None)).Should().BeEmpty();
    }
}
