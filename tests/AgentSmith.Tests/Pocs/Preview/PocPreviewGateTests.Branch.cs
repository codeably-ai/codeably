using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Models;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Previews;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using PreviewRow = AgentSmith.Infrastructure.Persistence.Entities.Preview;

namespace AgentSmith.Tests.Pocs.Preview;

/// <summary>
/// 2026-12-20-7534j: a ticket branch preview claims on its Previews row — pocs.preview.max_awake bounds it beside the PoC
/// previews, pocs.preview.max_awake_per_project bounds its project's branch previews alone, both in the claim's transaction.
/// </summary>
public sealed partial class PocPreviewGateTests
{
    [Fact]
    public async Task BranchAndPocPreviews_ShareMaxAwake()
    {
        var poc = await SeedAsync("todo");
        await ClaimAsync(poc.Id, "run-poc", wake: true, max: 1);
        var branch = await BranchAsync("web", "42");

        var claim = await ClaimBranchAsync(branch, "run-branch", new PreviewBounds(1, 2));

        claim.Should().Be(PocPreviewClaim.NoSlot, "the PoC's preview holds the installation's only slot");
        await using var db = Db();
        (await db.Set<PreviewRow>().SingleAsync(p => p.Id == branch.Value)).State.Should().BeNull();
    }

    [Fact]
    public async Task ProjectAtBound_RefusedNamingKey()
    {
        await ClaimBranchAsync(await BranchAsync("web", "41"), "run-1", new PreviewBounds(null, 1));

        var claim = await ClaimBranchAsync(await BranchAsync("web", "42"), "run-2", new PreviewBounds(null, 1));

        claim.ProjectFull.Should().BeTrue();
        TicketPreviewLauncher.ProjectFull("web", 1).Should().Contain(PocPreviewConfigKey).And.Contain("(1)").And.Contain("'web'");
        (await ClaimBranchAsync(await BranchAsync("api", "42"), "run-3", new PreviewBounds(null, 1))).Should().Be(PocPreviewClaim.Taken,
            "another project's bound is its own");
    }

    [Fact]
    public async Task TwoWakesAtProjectBound_OneTaken()
    {
        var rows = new[] { await BranchAsync("web", "41"), await BranchAsync("web", "42") };

        var claims = await Task.WhenAll(rows.Select((r, i) => ClaimBranchAsync(r, $"run-{i}", new PreviewBounds(null, 1))));

        claims.Count(c => c.Won).Should().Be(1);
        await using var db = Db();
        (await Slots(db).AwakeAsync(_ct, "web")).Should().Be(1);
        (await Slots(db).AwakeAsync(_ct)).Should().Be(1);
    }

    [Fact]
    public async Task TwoFirstBranchWakes_OneRow()
    {
        var ids = await Task.WhenAll(BranchAsync("web", "42"), BranchAsync("web", "42"));
        var claims = await Task.WhenAll(ids.Select((id, i) => ClaimBranchAsync(id, $"run-{i}", new PreviewBounds(null, 2))));

        ids.Distinct().Should().ContainSingle();
        claims.Count(c => c.Won).Should().Be(1);
        await using var db = Db();
        (await db.Set<PreviewRow>().CountAsync(p => p.Kind == PreviewKinds.Branch)).Should().Be(1);
        (await Slots(db).AwakeAsync(_ct, "web")).Should().Be(1);
    }

    // 2026-12-21-5fc2: a removed branch preview's row goes, and the slots it held come back first.
    [Fact]
    public async Task Delete_AnAwakeBranchPreview_GivesItsSlotsBack_AndTheRowGoes()
    {
        var branch = await BranchAsync("web", "42");
        await ClaimBranchAsync(branch, "run-1", new PreviewBounds(null, 2));

        await using (var db = Db()) await Previews(db).DeleteAsync(branch, _ct);

        await using var read = Db();
        (await read.Set<PreviewRow>().AnyAsync(p => p.Id == branch.Value)).Should().BeFalse();
        (await Slots(read).AwakeAsync(_ct), await Slots(read).AwakeAsync(_ct, "web")).Should().Be((0, 0));
    }

    [Fact]
    public async Task Branches_AreTheProjectsBranchPreviews_Only()
    {
        var poc = await SeedAsync("todo");
        await ClaimAsync(poc.Id, "run-poc", wake: false, max: null);
        var web = await BranchAsync("web", "42");
        await BranchAsync("api", "42");

        await using var db = Db();
        var branches = await Places(db).BranchesAsync("web", _ct);

        branches.Should().ContainSingle().Which.Should().Be(new BranchPreview(web, "42", "codeably/42", "web-src", "web-42", "main"));
    }

    private const string PocPreviewConfigKey = AgentSmith.Contracts.Models.Configuration.PocPreviewConfig.MaxAwakePerProjectKey;

    private async Task<PreviewId> BranchAsync(string project, string ticket)
    {
        await using var db = Db();
        return await Rows(db).EnsureBranchAsync(new BranchPreviewPlace(project, ticket, $"codeably/{ticket}", "web-src", "", "main",
            PreviewBranchKeys.For(project, ticket)), _ct);
    }

    private async Task<PocPreviewClaim> ClaimBranchAsync(PreviewId id, string runId, PreviewBounds bounds)
    {
        await using var db = Db();
        return await Gate(db).ClaimAsync(id, new PocClaimRequest(0, runId, "web", "poc-preview-wake", [], "waking", StaleAfter), true, bounds, _ct);
    }
}
