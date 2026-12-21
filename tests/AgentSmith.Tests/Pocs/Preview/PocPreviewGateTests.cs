using System.Data.Common;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using PreviewRow = AgentSmith.Infrastructure.Persistence.Entities.Preview;

namespace AgentSmith.Tests.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3e: the preview gate — a claim moves PreviewRunId (a compare-and-swap, as LastRunId's) and writes the queued
/// run in one transaction; a wake first takes a slot of pocs.preview.max_awake from the one counter row, so two wakes at
/// max − 1 let one through; a sleep takes none; leaving a slot-holding state gives the slot back once.
/// </summary>
public sealed partial class PocPreviewGateTests : IDisposable
{
    private static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(3);
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"poc-preview-gate-{Guid.NewGuid():N}.db");
    private readonly CancellationToken _ct = CancellationToken.None;

    public PocPreviewGateTests() => MigratedStoreTemplate.CopyToFile(_path);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        File.Delete(_path);
    }

    [Fact]
    public async Task Claim_AWake_TakesASlot_SetsWaking_AndWritesTheQueuedRun()
    {
        var poc = await SeedAsync("todo");

        var claim = await ClaimAsync(poc.Id, "run-1", wake: true, max: 2);

        claim.Should().Be(PocPreviewClaim.Taken);
        await using var db = Db();
        var row = await db.Set<PreviewRow>().SingleAsync(p => p.PocId == poc.Id);
        (row.RunId, row.State, row.ActiveAtTicks is > 0).Should().Be(("run-1", PocPreviewStates.Waking, true));
        (await db.Runs.SingleAsync(r => r.Id == "run-1")).Status.Should().Be("queued");
        (await Slots(db).AwakeAsync(_ct)).Should().Be(1);
    }

    // The PoC's own gate (LastRunId) and the preview's (PreviewRunId) are apart: a publish in flight does not hold a wake.
    [Fact]
    public async Task Claim_AWake_RunsWhileThePocsOwnRunHoldsItsGate()
    {
        var poc = await SeedAsync("todo");
        await using (var db = Db())
            (await new PocRunGateRepository(db, new InitRunRepository(db, TimeProvider.System), TimeProvider.System).ClaimAsync(
                new PocClaimRequest(poc.Id, "publish-1", "poc-ann", "poc-publish", [], "starting", StaleAfter), _ct)).Won.Should().BeTrue();

        (await ClaimAsync(poc.Id, "wake-1", wake: true, max: null)).Should().Be(PocPreviewClaim.Taken);
    }

    [Fact]
    public async Task Claim_AWakeAtMaxAwake_IsRefusedAsFull_AndWritesNothing()
    {
        var first = await SeedAsync("one");
        var second = await SeedAsync("two");
        await ClaimAsync(first.Id, "run-1", wake: true, max: 1);

        var claim = await ClaimAsync(second.Id, "run-2", wake: true, max: 1);

        claim.Should().Be(PocPreviewClaim.NoSlot);
        await using var db = Db();
        (await Previews(db).ReadAsync(second.Id, _ct))!.PreviewState.Should().BeNull();
        (await db.Runs.AnyAsync(r => r.Id == "run-2")).Should().BeFalse();
    }

    [Fact]
    public async Task Claim_TwoWakesAtMaxMinusOne_LetExactlyOneThrough()
    {
        var pocs = new[] { await SeedAsync("one"), await SeedAsync("two") };

        var claims = await Task.WhenAll(pocs.Select((p, i) => ClaimAsync(p.Id, $"run-{i}", wake: true, max: 1)));

        claims.Count(c => c.Won).Should().Be(1);
        await using var db = Db();
        (await Slots(db).AwakeAsync(_ct)).Should().Be(1);
    }

    [Fact]
    public async Task Claim_ALiveRun_IsRefusedNamingIt()
    {
        var poc = await SeedAsync("todo");
        await ClaimAsync(poc.Id, "run-1", wake: true, max: null);

        (await ClaimAsync(poc.Id, "run-2", wake: false, max: null)).Should().Be(PocPreviewClaim.HeldBy("run-1"));
    }

    [Fact]
    public async Task Claim_ASleep_TakesNoSlot_AndKeepsTheState()
    {
        var poc = await SeedAsync("todo", PocPreviewStates.Awake);

        (await ClaimAsync(poc.Id, "run-1", wake: false, max: 1)).Should().Be(PocPreviewClaim.Taken);

        await using var db = Db();
        (await Previews(db).ReadAsync(poc.Id, _ct))!.PreviewState.Should().Be(PocPreviewStates.Awake);
        (await Slots(db).AwakeAsync(_ct)).Should().Be(0);
    }

    [Fact]
    public async Task Record_LeavingAHoldingState_GivesTheSlotBackOnce()
    {
        var poc = await SeedAsync("todo");
        await ClaimAsync(poc.Id, "run-1", wake: true, max: null);

        await using (var db = Db()) await Previews(db).RecordAsync(poc.Id, PocPreviewStates.Asleep, "1.2.0", _ct);
        await using (var db = Db()) await Previews(db).RecordAsync(poc.Id, PocPreviewStates.Asleep, null, _ct);

        await using var read = Db();
        (await Slots(read).AwakeAsync(_ct)).Should().Be(0);
        var subject = await Previews(read).ReadAsync(poc.Id, _ct);
        (subject!.PreviewState, subject.PreviewTemplateVersion).Should().Be((PocPreviewStates.Asleep, "1.2.0"));
    }

    [Fact]
    public async Task Record_BetweenHoldingStates_KeepsTheSlot()
    {
        var poc = await SeedAsync("todo");
        await ClaimAsync(poc.Id, "run-1", wake: true, max: null);

        await using var db = Db();
        await Previews(db).RecordAsync(poc.Id, PocPreviewStates.Awake, null, _ct);

        (await Slots(db).AwakeAsync(_ct)).Should().Be(1);
    }

    [Fact]
    public async Task Forget_ClearsTheState_AndGivesTheSlotBack()
    {
        var poc = await SeedAsync("todo");
        await ClaimAsync(poc.Id, "run-1", wake: true, max: null);

        await using var db = Db();
        await Previews(db).ForgetAsync(poc.Id, _ct);

        (await Previews(db).ReadAsync(poc.Id, _ct))!.PreviewState.Should().BeNull();
        (await Slots(db).AwakeAsync(_ct)).Should().Be(0);
    }

    [Fact]
    public async Task Touch_MarksThePreviewActiveNow()
    {
        var poc = await SeedAsync("todo");
        var clock = new FixedClock(new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero));

        await using var db = Db();
        await new PocPreviewRepository(db, Slots(db), Rows(db), clock).TouchAsync(poc.Id, _ct);

        (await Previews(db).ReadAsync(poc.Id, _ct))!.PreviewActiveAtTicks.Should().Be(clock.GetUtcNow().UtcTicks);
    }

    [Fact]
    public async Task Holders_AreTheSlotHoldingPreviews_Only()
    {
        var waking = await SeedAsync("one", PocPreviewStates.Waking);
        await SeedAsync("two", PocPreviewStates.Asleep);
        var failed = await SeedAsync("three", PocPreviewStates.Failed);

        await using var db = Db();
        var holders = await Previews(db).HoldersAsync(_ct);

        holders.Select(h => h.PocId).Should().BeEquivalentTo([waking.Id, failed.Id]);
    }

    [Fact]
    public async Task Holder_IsAnotherLivePocWithTheAddressOrTheKey()
    {
        var self = await SeedAsync("todo");
        await SeedAsync("shop-preview");
        var other = PocRows.Poc("cart", "poc-ann");
        other.Address = "todo-preview";
        await using (var db = Db()) await PocRows.AddAsync(db, other);

        await using var read = Db();
        (await Places(read).HolderAsync("main", "todo-preview", "todo-preview", self.Id, _ct)).Should().Be("cart");
        (await Places(read).HolderAsync("main", "free-preview", "shop-preview", self.Id, _ct)).Should().Be("shop-preview");
        (await Places(read).HolderAsync("main", "free-preview", "free-preview", self.Id, _ct)).Should().BeNull();
    }

    [Fact]
    public async Task Slots_SetCreatesTheRow_AndGiveBackNeverGoesBelowZero()
    {
        await using var db = Db();
        var slots = Slots(db);

        await slots.GiveBackAsync(_ct);
        (await slots.SetAsync(0, 3, _ct)).Should().BeTrue();
        await slots.EnsureAsync(_ct);

        (await slots.AwakeAsync(_ct)).Should().Be(3);
        (await slots.TakeAsync(3, _ct)).Should().BeFalse();
        (await slots.TakeAsync(null, _ct)).Should().BeTrue();
        (await slots.SetAsync(4, 0, _ct)).Should().BeTrue();
        await slots.GiveBackAsync(_ct);
        (await slots.AwakeAsync(_ct)).Should().Be(0);
    }

    [Fact]
    public async Task Slots_ARecountAfterATakeItDidNotSee_WritesNothing()
    {
        await using var db = Db();
        var slots = Slots(db);
        await slots.EnsureAsync(_ct);
        var before = await slots.AwakeAsync(_ct);

        (await slots.TakeAsync(null, _ct)).Should().BeTrue();

        (await slots.SetAsync(before, 0, _ct)).Should().BeFalse("a wake took a slot between the sleeper's read and its write");
        (await slots.AwakeAsync(_ct)).Should().Be(1);
    }

    // 2026-12-21-20d2, characterised before the move and kept after it: through the gate and the store only.
    [Fact]
    public async Task LostClaim_SlotRolledBack()
    {
        var poc = await SeedAsync("todo");

        await using var db = Db(new RivalBeforeMove(poc.Id));
        var claim = await Gate(db).ClaimAsync(new PocClaimRequest(poc.Id, "run-1", "poc-ann", "poc-preview-wake", [], "waking", StaleAfter), true, null, _ct);

        claim.Won.Should().BeFalse("a rival moved the gate between the read and the compare-and-swap");
        await using var read = Db();
        (await Slots(read).AwakeAsync(_ct)).Should().Be(0, "the slot the wake took is rolled back with it");
        (await read.Runs.AnyAsync(r => r.Id == "run-1")).Should().BeFalse();
        (await Previews(read).ReadAsync(poc.Id, _ct))!.PreviewState.Should().BeNull();
    }

    [Fact]
    public async Task TwoFirstWakes_OneRowOneSlot()
    {
        var poc = await SeedAsync("todo");

        var claims = await Task.WhenAll(ClaimAsync(poc.Id, "run-a", wake: true, max: null), ClaimAsync(poc.Id, "run-b", wake: true, max: null));

        claims.Count(c => c.Won).Should().Be(1);
        await using var db = Db();
        (await Slots(db).AwakeAsync(_ct)).Should().Be(1);
        (await Previews(db).ReadAsync(poc.Id, _ct))!.PreviewState.Should().Be(PocPreviewStates.Waking);
        (await db.Set<PreviewRow>().CountAsync(p => p.PocId == poc.Id)).Should().Be(1);
    }

    // 2026-12-21-20d2: a PoC's Previews row is created by its first claim, before the claim's transaction.
    [Fact]
    public async Task NoPreviewRow_ClaimCreatesIt()
    {
        var poc = await SeedAsync("todo");
        await using (var db = Db()) (await db.Set<PreviewRow>().AnyAsync()).Should().BeFalse();

        (await ClaimAsync(poc.Id, "run-1", wake: false, max: null)).Should().Be(PocPreviewClaim.Taken);

        await using var read = Db();
        var row = await read.Set<PreviewRow>().SingleAsync();
        (row.Kind, row.PocId, row.RunId, row.State).Should().Be((PreviewKinds.Poc, (long?)poc.Id, "run-1", (string?)null));
    }

    // A never-woken draft's removal takes the gate for its own run, so no wake starts after it.
    [Fact]
    public async Task TakeOver_NoRow_HoldsGate()
    {
        var poc = await SeedAsync("todo");
        await using (var db = Db()) await new InitRunRepository(db, TimeProvider.System).CreateQueuedRunAsync("remove-1", "poc-ann", "poc-remove", [], "removing", _ct);

        await using (var db = Db()) (await Gate(db).TakeOverAsync(poc.Id, "remove-1", StaleAfter, _ct)).Should().BeNull();

        (await ClaimAsync(poc.Id, "wake-1", wake: true, max: null)).Should().Be(PocPreviewClaim.HeldBy("remove-1"));
        await using var read = Db();
        (await Slots(read).AwakeAsync(_ct)).Should().Be(0);
    }

    [Fact]
    public async Task RememberOrigin_ANeverWokenPoc_IsKept_AndTheSameOneIsNoChange()
    {
        var poc = await SeedAsync("todo");

        await using var db = Db();
        (await Previews(db).RememberOriginAsync(poc.Id, "https://dashboard.example.internal", _ct)).Should().BeTrue();
        (await Previews(db).RememberOriginAsync(poc.Id, "https://dashboard.example.internal", _ct)).Should().BeFalse();

        var subject = await Previews(db).ReadAsync(poc.Id, _ct);
        (subject!.PreviewOrigin, subject.PreviewState).Should().Be(("https://dashboard.example.internal", (string?)null));
    }

    [Fact]
    public async Task Forget_ANeverWokenPoc_GivesNoSlotBack()
    {
        var awake = await SeedAsync("one");
        var never = await SeedAsync("two");
        await ClaimAsync(awake.Id, "run-1", wake: true, max: null);

        await using var db = Db();
        await Previews(db).ForgetAsync(never.Id, _ct);

        (await Slots(db).AwakeAsync(_ct)).Should().Be(1);
        (await Previews(db).ReadAsync(never.Id, _ct))!.PreviewState.Should().BeNull();
    }

    private async Task<PocPreviewClaim> ClaimAsync(long pocId, string runId, bool wake, int? max)
    {
        await using var db = Db();
        return await Gate(db).ClaimAsync(new PocClaimRequest(pocId, runId, "poc-ann", "poc-preview-wake", [], "waking", StaleAfter), wake, max, _ct);
    }

    private static PocPreviewGateRepository Gate(AgentSmithDbContext db)
    {
        var gate = new PocPreviewGateRepository(db, new InitRunRepository(db, TimeProvider.System),
            new PocRunGateRepository(db, new InitRunRepository(db, TimeProvider.System), TimeProvider.System), Slots(db), Rows(db), TimeProvider.System);
        return gate;
    }

    private async Task<Poc> SeedAsync(string name, string? state = null)
    {
        await using var db = Db();
        var poc = await PocRows.AddAsync(db, PocRows.Poc(name, "poc-ann"));
        if (state is null) return poc;
        db.Add(new PreviewRow { PocId = poc.Id, State = state });
        await db.SaveChangesAsync();
        return poc;
    }

    private static PocPreviewSlotRepository Slots(AgentSmithDbContext db) => new(db);

    private static PreviewPlaceRepository Places(AgentSmithDbContext db) => new(db);

    private static PocPreviewRowRepository Rows(AgentSmithDbContext db) => new(db, NullLogger<PocPreviewRowRepository>.Instance);

    private static PocPreviewRepository Previews(AgentSmithDbContext db) => new(db, Slots(db), Rows(db), TimeProvider.System);

    private AgentSmithDbContext Db(params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<AgentSmithDbContext>().UseSqlite($"Data Source={_path};Default Timeout=30").AddInterceptors(interceptors).Options);

    // Just before the claim's compare-and-swap (its first UPDATE that is not the slot counter's), a rival run takes the
    // preview gate on the claim's own connection and transaction — the only writer SQLite lets in at that moment.
    private sealed class RivalBeforeMove(long pocId) : DbCommandInterceptor
    {
        private bool _fired;

        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (_fired || !command.CommandText.TrimStart().StartsWith("UPDATE", StringComparison.Ordinal)
                || command.CommandText.Contains(nameof(PocPreviewSlot), StringComparison.Ordinal))
                return result;
            _fired = true;
            await using var rival = new AgentSmithDbContext(new DbContextOptionsBuilder<AgentSmithDbContext>().UseSqlite(command.Connection!).Options);
            await rival.Database.UseTransactionAsync(command.Transaction, cancellationToken);
            (await Gate(rival).TakeOverAsync(pocId, "rival-1", StaleAfter, cancellationToken)).Should().BeNull();
            return result;
        }
    }
}
