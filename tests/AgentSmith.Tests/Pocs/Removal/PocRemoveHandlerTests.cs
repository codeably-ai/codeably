using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Admin;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Commit;
using AgentSmith.Application.Services.Pocs.Database;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Application.Services.Pocs.Removal;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Infrastructure.Persistence.Services.Secrets;
using AgentSmith.Tests.Pocs.Variables;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using PreviewRow = AgentSmith.Infrastructure.Persistence.Entities.Preview;

namespace AgentSmith.Tests.Pocs.Removal;

/// <summary>2026-12-02-765fb, on a migrated SQLite copy: the PocRemove step deletes the PoC's secret values, its source branch,
/// its own uploads (another PoC of the same owner keeps its own), its picture, audit, revisions, makers and row; a vault that
/// cannot delete its values fails it with everything left; a source branch already gone does not.</summary>
public sealed class PocRemoveHandlerTests : IDisposable
{
    private const string Session = "poc-upload:0123456789abcdef";
    private readonly SecretStoreRig _rig = new();
    private readonly Mock<ISourceProvider> _provider = new();
    private readonly Mock<IWorkBranchCleanup> _host;
    private readonly Mock<IPocDatabaseProvisioner> _database = new();

    public PocRemoveHandlerTests()
    {
        _host = _provider.As<IWorkBranchCleanup>();
        _provider.Setup(p => p.BranchExistsAsync(It.IsAny<BranchName>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _host.Setup(h => h.DeleteBranchAsync(It.IsAny<WorkBranchTip>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _database.SetupGet(d => d.Provider).Returns(PocDatabaseProviders.Postgres);
    }

    private sealed class RepositoryRemoval(SecretStoreRig rig) : IPocRemovalStore
    {
        public async Task RemoveAsync(long pocId, CancellationToken ct)
        {
            await using var db = rig.Db();
            await new PocRemovalRepository(db).RemoveAsync(pocId, ct);
        }
    }

    [Fact]
    public async Task Execute_DeletesThePocsSecretsBranchUploadsPictureAuditRevisionsAndRow_AnotherPocKeepsItsOwn()
    {
        var (gone, kept) = (await SeedAsync("gone-app", "up-gone"), await SeedAsync("kept-app", "up-kept"));

        var result = await RunAsync(gone);

        result.IsSuccess.Should().BeTrue(result.Message);
        result.Message.Should().Contain("1 secret value(s)").And.Contain($"source branch {gone.Branch} is deleted").And.Contain("are free");
        _host.Verify(h => h.DeleteBranchAsync(new WorkBranchTip(gone.Branch, "sha-up-gone"), It.IsAny<CancellationToken>()));
        await using var db = _rig.Db();
        (await db.Set<Poc>().AsNoTracking().Select(p => p.Id).ToListAsync()).Should().Equal(kept.Id);
        (await db.Set<PocRevision>().AsNoTracking().Select(r => r.PocId).ToListAsync()).Should().Equal(kept.Id);
        (await db.Set<PocAuditEntry>().AsNoTracking().Select(e => e.PocId).ToListAsync()).Should().Equal(kept.Id);
        (await db.Set<PocMaker>().AsNoTracking().Select(m => m.PocId).ToListAsync()).Should().Equal(kept.Id);
        (await db.Set<ReferenceFile>().AsNoTracking().Select(f => f.SetId).ToListAsync()).Should().BeEquivalentTo("up-kept", kept.ImageSetId);
        (await _rig.Vault().StatesAsync(SecretScope.Poc(gone.Id), default)).Should().BeEmpty();
        (await _rig.Vault().StatesAsync(SecretScope.Poc(kept.Id), default)).Should().ContainSingle();
    }

    [Fact]
    public async Task Execute_AVaultThatCannotDeleteTheValues_FailsAndLeavesEverything()
    {
        var poc = await SeedAsync("locked-app", "up-locked");
        var keyless = new StoredSecretRepository(_rig.Db(), new MasterKeyRing(_ => null), new SecretEnvelope(), TimeProvider.System);

        var result = await RunAsync(poc, keyless);

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain("is not deleted").And.Contain("1 secret value(s) cannot be deleted");
        _host.Verify(h => h.DeleteBranchAsync(It.IsAny<WorkBranchTip>(), It.IsAny<CancellationToken>()), Times.Never);
        await using var db = _rig.Db();
        (await db.Set<Poc>().AsNoTracking().CountAsync(p => p.Id == poc.Id)).Should().Be(1);
        (await db.Set<ReferenceFile>().AsNoTracking().CountAsync(f => f.SetId == "up-locked")).Should().Be(1);
        (await _rig.Vault().StatesAsync(SecretScope.Poc(poc.Id), default)).Should().ContainSingle();
    }

    [Fact]
    public async Task Execute_ASourceBranchAlreadyGone_StillDeletesThePoc()
    {
        var poc = await SeedAsync("branchless-app", "up-branchless");
        _provider.Setup(p => p.BranchExistsAsync(It.IsAny<BranchName>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await RunAsync(poc);

        result.IsSuccess.Should().BeTrue(result.Message);
        result.Message.Should().Contain("already gone");
        await using var db = _rig.Db();
        (await db.Set<Poc>().AsNoTracking().CountAsync()).Should().Be(0);
    }

    // 2026-12-21-20d2: the PoC's preview row goes with the row, by the foreign key's cascade; another PoC keeps its own.
    [Fact]
    public async Task Execute_PocRemoved_PreviewRowGone()
    {
        var (gone, kept) = (await SeedAsync("preview-app", "up-preview"), await SeedAsync("kept-preview-app", "up-kept-preview"));
        await using (var seed = _rig.Db())
        {
            seed.AddRange(new PreviewRow { PocId = gone.Id, State = PocPreviewStates.Asleep }, new PreviewRow { PocId = kept.Id, State = PocPreviewStates.Asleep });
            await seed.SaveChangesAsync();
        }

        (await RunAsync(gone)).IsSuccess.Should().BeTrue();

        await using var db = _rig.Db();
        (await db.Set<PreviewRow>().AsNoTracking().Select(p => p.PocId).ToListAsync()).Should().Equal(kept.Id);
    }

    // 2026-12-07-77d3b: a PoC that kept data in the target's database loses its and its preview's schema first.
    [Fact]
    public async Task Execute_APocWithADatabase_DropsItsAndItsPreviewsSchema()
    {
        var poc = await SeedAsync("data-app", "up-data", PocDatabaseKinds.Database);

        var result = await RunAsync(poc);

        result.IsSuccess.Should().BeTrue(result.Message);
        result.Message.Should().Contain($"{PocDatabaseNames.For(poc.Id).Schema} and {PocDatabaseNames.PreviewFor(poc.Id).Schema}");
        _database.Verify(d => d.DropAsync(AdminConnection, PocDatabaseNames.For(poc.Id), It.IsAny<CancellationToken>()));
        _database.Verify(d => d.DropAsync(AdminConnection, PocDatabaseNames.PreviewFor(poc.Id), It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task Execute_ASchemaThatCannotBeDropped_FailsAndLeavesEverything()
    {
        var poc = await SeedAsync("stuck-app", "up-stuck", PocDatabaseKinds.Database);
        _database.Setup(d => d.DropAsync(It.IsAny<string>(), It.IsAny<PocDatabaseNames>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("the database is down"));

        var result = await RunAsync(poc);

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain("is not deleted").And.Contain("the database is down");
        await using var db = _rig.Db();
        (await db.Set<Poc>().AsNoTracking().CountAsync(p => p.Id == poc.Id)).Should().Be(1);
        (await _rig.Vault().StatesAsync(SecretScope.Poc(poc.Id), default)).Should().ContainSingle();
    }

    [Fact]
    public async Task Execute_APocReshapedToNoDatabase_StillDropsBothSchemas()
    {
        var poc = await SeedAsync("plain-app", "up-plain");

        (await RunAsync(poc)).IsSuccess.Should().BeTrue();

        _database.Verify(d => d.DropAsync(AdminConnection, PocDatabaseNames.For(poc.Id), It.IsAny<CancellationToken>()));
        _database.Verify(d => d.DropAsync(AdminConnection, PocDatabaseNames.PreviewFor(poc.Id), It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task Execute_APocWithoutData_IsDeletedEvenWhenTheDatabaseRefuses()
    {
        var poc = await SeedAsync("plain-down-app", "up-plain-down");
        _database.Setup(d => d.DropAsync(It.IsAny<string>(), It.IsAny<PocDatabaseNames>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("the database is down"));

        var result = await RunAsync(poc);

        result.IsSuccess.Should().BeTrue(result.Message);
        result.Message.Should().Contain("the database is down");
        await using var db = _rig.Db();
        (await db.Set<Poc>().AsNoTracking().CountAsync(p => p.Id == poc.Id)).Should().Be(0);
    }

    private const string AdminConnection = "Host=db.example.internal;Database=pocs;Username=admin;Password=admin-pass";

    private async Task<Poc> SeedAsync(string name, string upload, string? databaseKind = null)
    {
        var poc = await _rig.PocAsync(name, "poc-ann");
        await using var db = _rig.Db();
        db.Add(new PocRevision { PocId = poc.Id, Number = 1, UploadSession = Session, UploadId = upload, State = "validated", Actor = "ann-sub", CommitSha = $"sha-{upload}" });
        db.Add(new ReferenceFile { SessionId = Session, SetId = upload, Kind = "file", RelativePath = "a.zip", MediaType = "application/zip", Content = [1] });
        db.Add(PocRows.Entry(poc.Id, PocActs.Imported, $"run-{name}"));
        db.Add(new PocMaker { PocId = poc.Id, Principal = $"bob-{name}", Name = "Bob", AddedBy = "Ann" });
        await db.SaveChangesAsync();
        if (databaseKind is not null) // 2026-12-07-77d3b
            await db.Set<Poc>().Where(p => p.Id == poc.Id).ExecuteUpdateAsync(set => set.SetProperty(p => p.DatabaseKind, databaseKind));
        poc.ImageSetId = await new PocImageRepository(db, new ReferenceFileRepository(db)).ReplaceAsync(poc.Id, "image/png", [1, 2], default);
        await _rig.SetAsync(SecretScope.Poc(poc.Id), "API_KEY", $"secret-value-{name}");
        return poc;
    }

    private Task<CommandResult> RunAsync(Poc poc, ISecretVault? vault = null)
    {
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.PocId, poc.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
        pipeline.Set(ContextKeys.RunId, "remove-1");
        return Handler(poc, vault ?? _rig.Vault()).ExecuteAsync(new PocRemoveContext(pipeline, new ResolvedProject { Name = "poc-ann" }, PocSeeds.From(pipeline)), default);
    }

    private PocRemoveHandler Handler(Poc poc, ISecretVault vault)
    {
        var pocs = PocsConfigTests.Sound();
        pocs.Targets[0].Database = new PocDatabaseConfig { Provider = PocDatabaseProviders.Postgres, AdminSecret = "poc_db_admin" };
        var config = new AgentSmithConfig
        {
            Pocs = pocs,
            Repos = new() { [pocs.Targets[0].SourceRepo] = new RepoConnection { Name = "poc-src", Type = RepoType.GitHub, Url = "https://github.com/example/poc-src" } },
        };
        var source = new PocsConfigSource(Mock.Of<IConfigurationLoader>(l => l.LoadConfig(It.IsAny<string>()) == config), new ServerContext("c.yml"));
        var subject = new PocGitOpsSubject(poc.Id, poc.Name, poc.Project, pocs.Targets[0].Name, 1, null, null, null, null, null, poc.Address)
        {
            Branch = poc.Branch, State = PocStates.Undeployed, SourceSha = $"sha-up-{poc.Name.Replace("-app", string.Empty)}",
        };
        var store = Mock.Of<IPocGitOpsStore>(s => s.ReadAsync(poc.Id, It.IsAny<CancellationToken>()) == Task.FromResult<PocGitOpsSubject?>(subject));
        var factory = Mock.Of<ISourceProviderFactory>(f => f.Create(It.IsAny<RepoConnection>()) == _provider.Object);
        return new PocRemoveHandler(store, new RepositoryRemoval(_rig), new PocSecretRemoval(vault, new SecretWrite(vault, Mock.Of<IConfigStore>())),
            source, new PocTargetRepos(Mock.Of<IConnectionRepoUrlBuilder>()), new PocSourceBranchDelete(factory, NullLogger<PocSourceBranchDelete>.Instance),
            Databases(source), new AgentSmith.Application.Services.Pocs.Chat.PocChatRemoval(
                new AgentSmith.Application.Services.Pocs.Chat.NoPocChatStore(), Mock.Of<AgentSmith.Contracts.Sandbox.IHeldSandboxRegister>()), NullLogger<PocRemoveHandler>.Instance);
    }

    private PocDatabaseRemoval Databases(PocsConfigSource source)
    {
        var secrets = Mock.Of<ISecretValues>(s => s.Resolve("poc_db_admin") == AdminConnection);
        var provisioning = new PocDatabaseProvisioning(new PocDatabaseAdmin([_database.Object], secrets), new PocDatabasePasswordMint(),
            NullLogger<PocDatabaseProvisioning>.Instance);
        return new PocDatabaseRemoval(_rig.Variables(), source, provisioning);
    }

    public void Dispose() => _rig.Dispose();
}
