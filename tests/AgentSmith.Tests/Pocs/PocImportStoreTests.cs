using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Infrastructure.Persistence.Services;
using AgentSmith.Infrastructure.Persistence.Services.Translators;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Tests.Pocs;

/// <summary>
/// 2026-11-23-933db: the rows an import writes and a poc-deploy run's intake records — a taken name and a passed limit
/// write nothing, revisions number per PoC, a lost claim's revision goes, the intake writes a revision once and turns a
/// never-ready PoC refused, the imported audit entry is written once per run, and a new upload replaces the earlier
/// un-imported ones.
/// </summary>
public sealed class PocImportStoreTests : IDisposable
{
    private readonly SqliteConnection _connection = MigratedStoreTemplate.OpenCopy();
    private readonly AgentSmithDbContext _db;
    private readonly CancellationToken _ct = CancellationToken.None;

    public PocImportStoreTests() => _db = MigratedStoreTemplate.Context(_connection);

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task Insert_AnAddressALivePocHolds_IsTaken_AndWritesNothing()
    {
        await PocRows.AddAsync(_db, PocRows.Poc("todo", "poc-bob"));

        (await Imports().InsertAsync(New("todo", "ann-sub"), null, Keep, _ct)).Should().Be(PocInsertOutcome.AddressTaken);
        (await _db.Set<Poc>().CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Insert_PastThePerPersonLimit_RollsBack()
    {
        await Imports().InsertAsync(New("one", "ann-sub"), 1, Keep, _ct);

        (await Imports().InsertAsync(New("two", "ann-sub"), 1, Keep, _ct)).Should().Be(PocInsertOutcome.OverLimit);
        (await _db.Set<Poc>().AsNoTracking().Select(p => p.Name).ToListAsync()).Should().Equal("one");
        (await Imports().LiveCountAsync("ann-sub", "main", _ct)).Should().Be(1);
    }

    [Fact]
    public async Task Revisions_NumberPerPoc_AndALostClaimsRevisionIsDeleted()
    {
        var poc = await PocRows.AddAsync(_db, PocRows.Poc("todo", "poc-ann"));
        var first = await Imports().AddRevisionAsync(poc.Id, "s", "u1", "ann-sub", _ct);
        var second = await Imports().AddRevisionAsync(poc.Id, "s", "u2", "ann-sub", _ct);

        await Imports().DeleteUnclaimedRevisionAsync(second.Id, _ct);

        (first.Number, second.Number).Should().Be((1, 2));
        (await Imports().RevisionOfUploadAsync("u2", _ct)).Should().BeNull();
        (await Imports().ImportedUploadIdsAsync("s", _ct)).Should().Equal("u1");
        (await Imports().OwnsInProjectAsync("ann-person", "poc-ann", _ct)).Should().BeTrue();
    }

    // 2026-12-15-1de8c characterisation: a new upload deletes the person's earlier uploads no revision names (was and is);
    // a set a revision claimed stays even when no revision names it by id yet (new).
    [Fact]
    public async Task UploadStore_ANewUpload_ReplacesUnimported_KeepsImportedAndClaimed()
    {
        var store = new AgentSmith.Server.Services.Pocs.Import.PocUploadStore(new ReferenceSetRepository(_db), Imports());
        var poc = await PocRows.AddAsync(_db, PocRows.Poc("todo", "poc-ann"));
        var imported = await store.ReplaceAsync("s", "a.zip", [1], _ct);
        await Imports().AddRevisionAsync(poc.Id, "s", imported, "ann-sub", _ct);
        var claimed = await store.ReplaceAsync("s", "b.zip", [2], _ct);
        (await store.ClaimAsync("s", claimed, 99, _ct)).Should().BeTrue();
        var pending = await store.ReplaceAsync("s", "c.zip", [3], _ct);

        var latest = await store.ReplaceAsync("s", "d.zip", [4], _ct);

        (await store.ReadAsync("s", imported, _ct)).Should().NotBeNull();
        (await store.ReadAsync("s", claimed, _ct)).Should().NotBeNull();
        (await store.ReadAsync("s", pending, _ct)).Should().BeNull();
        (await store.ReadAsync("s", latest, _ct)).Should().NotBeNull();
        (await store.ClaimAsync("s", pending, 100, _ct)).Should().BeFalse("a gone upload claims nothing");
    }

    [Fact]
    public async Task DeleteUnclaimedRevision_ReleasesClaim()
    {
        var sets = new ReferenceSetRepository(_db);
        var poc = await PocRows.AddAsync(_db, PocRows.Poc("todo", "poc-ann"));
        var upload = (await sets.AddAsync("s", [File()], _ct)).SetId;
        var revision = await Imports().AddRevisionAsync(poc.Id, "s", upload, "ann-sub", _ct);
        await sets.ClaimSetAsync("s", upload, revision.Id, _ct);

        await Imports().DeleteUnclaimedRevisionAsync(revision.Id, _ct);

        (await _db.Set<ReferenceFile>().AsNoTracking().SingleAsync(f => f.SetId == upload)).ClaimedByRevisionId.Should().BeNull();
        (await sets.DeleteUnclaimedSetsExceptAsync("s", [], _ct)).Should().Be(1, "a released upload is replaced like any other");
    }

    [Fact]
    public async Task UndoRevive_AndDeleteInserted_TakeBackWhatTheChoiceWrote()
    {
        var revived = PocRows.Poc("revived", "poc-ann");
        revived.State = PocStates.Refused;
        await PocRows.AddAsync(_db, revived);
        var inserted = await PocRows.AddAsync(_db, PocRows.Poc("inserted", "poc-ann"));
        await Revives().ReviveAsync(revived.Id, "New title", null, _ct);

        await Revives().UnreviveAsync(revived.Id, "revived", _ct);
        await Revives().DeleteInsertedAsync(inserted.Id, _ct);

        var row = await _db.Set<Poc>().AsNoTracking().SingleAsync();
        (row.Id, row.State, row.Title).Should().Be((revived.Id, PocStates.Refused, "revived"));
    }

    [Fact]
    public async Task Revive_ARefusedPoc_GoesBackToImporting()
    {
        var poc = PocRows.Poc("todo", "poc-ann");
        poc.State = PocStates.Refused;
        await PocRows.AddAsync(_db, poc);

        var outcome = await Revives().ReviveAsync(poc.Id, "To-do again", null, _ct);
        var again = await Revives().ReviveAsync(poc.Id, null, null, _ct);

        outcome.Should().Be(PocReviveOutcome.Revived);
        again.Should().Be(PocReviveOutcome.NotRefused, "only a refused row is revived");
        var revived = await _db.Set<Poc>().AsNoTracking().SingleAsync();
        (revived.State, revived.Title, revived.Name).Should().Be((PocStates.Importing, "To-do again", "todo"), "the key stays");
    }

    // 2026-12-15-1de8b: a revive without a title keeps the PoC's own; with a limit, the owner's re-count rolls it back.
    [Fact]
    public async Task Revive_NoTitleKeepsItsOwn_OverTheOwnersLimitRollsBack()
    {
        var kept = PocRows.Poc("kept", "poc-ann");
        var over = PocRows.Poc("over", "poc-ann");
        kept.State = over.State = PocStates.Refused;
        await PocRows.AddAsync(_db, kept);
        await PocRows.AddAsync(_db, over);
        await PocRows.AddAsync(_db, PocRows.Poc("running", "poc-ann"));
        var owner = (await _db.Set<Poc>().AsNoTracking().SingleAsync(p => p.Id == over.Id)).Owner;
        var live = await Imports().LiveCountAsync(owner, over.Target, _ct);

        var revived = await Revives().ReviveAsync(kept.Id, null, null, _ct);
        var refused = await Revives().ReviveAsync(over.Id, null, live + 1, _ct);

        revived.Should().Be(PocReviveOutcome.Revived);
        refused.Should().Be(PocReviveOutcome.OverLimit);
        var rows = await _db.Set<Poc>().AsNoTracking().Where(p => p.Id == kept.Id || p.Id == over.Id).ToDictionaryAsync(p => p.Id);
        (rows[kept.Id].State, rows[kept.Id].Title).Should().Be((PocStates.Importing, kept.Title));
        rows[over.Id].State.Should().Be(PocStates.Refused);
    }

    [Fact]
    public async Task Intake_ARefusal_RefusesANeverReadyPoc_AndIsWrittenOnce()
    {
        var poc = PocRows.Poc("todo", "poc-ann");
        poc.State = PocStates.Importing;
        await PocRows.AddAsync(_db, poc);
        await Imports().AddRevisionAsync(poc.Id, "s", "u1", "ann-sub", _ct);
        var intake = new PocIntakeRepository(_db, new ReferenceSetRepository(_db));

        await intake.RecordAsync(new PocIntakeOutcome(poc.Id, 1, "run-1", PocRevisionStates.Refused, null, null, null, null, "'.env' is forbidden"), _ct);
        await intake.RecordAsync(new PocIntakeOutcome(poc.Id, 1, "run-2", PocRevisionStates.Validated, "{}", 8000, null, null, null), _ct);

        var subject = await intake.ReadAsync(poc.Id, 1, _ct);
        subject!.RevisionState.Should().Be(PocRevisionStates.Refused);
        subject.PocState.Should().Be(PocStates.Refused);
        (await _db.Set<PocRevision>().AsNoTracking().SingleAsync()).Reason.Should().Be("'.env' is forbidden");
        (await intake.ReadAsync(poc.Id, 2, _ct)).Should().BeNull();
    }

    [Fact]
    public async Task Intake_ReadsTheStoredArchive_OnlyUnderItsSession()
    {
        var files = new ReferenceSetRepository(_db);
        var set = await files.AddAsync("poc-upload:a", [new ReferenceFile { RelativePath = "app.zip", MediaType = "application/zip", Content = [1, 2] }], _ct);
        var intake = new PocIntakeRepository(_db, files);

        (await intake.ArchiveAsync("poc-upload:a", set.SetId, _ct)).Should().Equal(1, 2);
        (await intake.ArchiveAsync("poc-upload:b", set.SetId, _ct)).Should().BeNull();
    }

    [Fact]
    public async Task Uploads_DeleteSetsExcept_KeepsTheNamedSetsAndOtherSessions()
    {
        var files = new ReferenceSetRepository(_db);
        var kept = await files.AddAsync("s", [File()], _ct);
        await files.AddAsync("s", [File()], _ct);
        var other = await files.AddAsync("t", [File()], _ct);

        (await files.DeleteSetsExceptAsync("s", [kept.SetId], _ct)).Should().Be(1);
        (await files.ListAsync("s", _ct)).Select(x => x.SetId).Should().Equal(kept.SetId);
        (await files.ListAsync("t", _ct)).Select(x => x.SetId).Should().Equal(other.SetId);
    }

    [Fact]
    public async Task ImportedProjection_WritesTheAuditEntryOncePerRun()
    {
        var projection = new PocImportedProjection();
        var imported = new PocImportedEvent("run-1", DateTimeOffset.UtcNow, 7, 1, "ann-sub");

        await projection.ApplyAsync(_db, imported, null, _ct);
        await projection.ApplyAsync(_db, imported, null, _ct);

        var entry = (await new PocAuditRepository(_db).ListAsync(7, _ct)).Should().ContainSingle().Subject;
        (entry.Act, entry.Actor, entry.RunId, entry.Revision).Should().Be((PocActs.Imported, "ann-sub", "run-1", 1)); // 29a3b
    }

    private PocImportRepository Imports() => new(_db, new SqliteUniqueViolationTranslator());

    private PocReviveRepository Revives() => new(_db, Imports());

    private static ReferenceFile File() => new() { RelativePath = "app.zip", MediaType = "application/zip", Content = [1] };

    // 2026-12-01-b518d: the key a test row keeps — its name.
    private static readonly Action<Poc> Keep = _ => { };

    private static Poc New(string name, string owner) => new()
    {
        Name = name, Title = name, Address = name, LiveName = name, Project = "poc-ann", Target = "main",
        Folder = $"pocs/{name}", Branch = $"poc/main/{name}", Owner = owner, OwnerName = owner, State = PocStates.Importing,
    };

    // 2026-12-01-b518d: a new row's key is minted from its id and title in the insert's transaction; a key an older
    // non-deleted PoC carries is refused and nothing is written.
    [Fact]
    public async Task Insert_MintsTheKeyFromTheIdAndTitle_AndRefusesAKeyAnOlderPocCarries()
    {
        var poc = New("shop", "ann-sub");
        poc.Title = "My Shop";
        var mint = (Action<Poc>)(p => { p.Name = AgentSmith.Application.Services.Pocs.PocNameProposal.Key(p.Id, p.Title); p.Folder = $"pocs/{p.Name}"; });

        (await Imports().InsertAsync(poc, null, mint, _ct)).Should().Be(PocInsertOutcome.Inserted);
        var stored = await _db.Set<Poc>().AsNoTracking().SingleAsync();
        (stored.Name, stored.Folder).Should().Be(($"{stored.Id}-my-shop", $"pocs/{stored.Id}-my-shop"));

        var clash = New("other", "ann-sub");
        clash.Title = "Shop";
        (await Imports().InsertAsync(clash, null, p => p.Name = stored.Name, _ct)).Should().Be(PocInsertOutcome.KeyTaken);
        (await _db.Set<Poc>().CountAsync()).Should().Be(1);
    }
}
