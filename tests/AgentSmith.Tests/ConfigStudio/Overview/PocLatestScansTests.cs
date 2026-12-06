using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Tests.Pocs;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Data.Sqlite;

namespace AgentSmith.Tests.ConfigStudio.Overview;

/// <summary>
/// 2026-12-06-6e96a: a PoC's scan on the overview is its LATEST revision's — blocked when a stage is recorded, and the
/// code and image blocks no overrule lifted; a PoC without a revision is absent.
/// </summary>
public sealed class PocLatestScansTests : IDisposable
{
    private readonly SqliteConnection _connection = MigratedStoreTemplate.OpenCopy();
    private readonly AgentSmithDbContext _db;

    public PocLatestScansTests() => _db = MigratedStoreTemplate.Context(_connection);

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task LatestScans_BlockedStageAndOverruledIds_CountOnlyTheLatestRevisionsOpenBlocks()
    {
        var todo = await PocRows.AddAsync(_db, PocRows.Poc("todo", "poc-ann"));
        var shop = await PocRows.AddAsync(_db, PocRows.Poc("shop", "poc-ann"));
        var bare = await PocRows.AddAsync(_db, PocRows.Poc("bare", "poc-ann"));
        _db.Add(Revision(todo.Id, 1, PocScanStages.Code, Verdict("a"), null, null));
        _db.Add(Revision(todo.Id, 2, PocScanStages.Image, Verdict("a", "b"), Verdict("c", "d"),
            PocOverruledIds.Empty.Append(PocScanStages.Code, ["a"]).Append(PocScanStages.Image, ["d"]).ToJson()));
        _db.Add(Revision(shop.Id, 1, null, Verdict(), null, null));
        await _db.SaveChangesAsync();

        var scans = await new PocRepository(_db).LatestScansAsync([todo.Id, shop.Id, bare.Id], CancellationToken.None);

        scans[todo.Id].Should().Be(new PocLatestScan(true, 2), "b and c stay; a and d were overruled");
        scans[shop.Id].Should().Be(new PocLatestScan(false, 0));
        scans.Should().NotContainKey(bare.Id);
    }

    private static PocRevision Revision(long pocId, int number, string? blockedStage, string? code, string? image, string? overruled) => new()
    {
        PocId = pocId, Number = number, UploadSession = "s", UploadId = $"u{pocId}-{number}", State = "validated", Actor = "a",
        BlockedStage = blockedStage, VerdictJson = code, ImageVerdictJson = image, OverruledIdsJson = overruled,
    };

    private static string Verdict(params string[] blockIds) => new PocScanVerdict(
        [.. blockIds.Select(id => new PocScanFinding(id, PocScanFindingKinds.Vulnerability, "rule", "f", null, "t", "d", null, null, []))],
        []).ToJson();
}
