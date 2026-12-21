using System.Net;
using System.Text.Json;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Services.Pocs.Preview;
using AgentSmith.Tests.Pocs.Variables;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PreviewRow = AgentSmith.Infrastructure.Persistence.Entities.Preview;
using static AgentSmith.Tests.Pocs.PocsAuthorityFixture;

namespace AgentSmith.Tests.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3e, over HTTP on an enforcing server: a wake queues poc-preview-wake through the preview gate (202) and a
/// second wake answers the same run; an awake preview is only marked active (200); another person gets the empty 404. The
/// iframe url needs an up preview with a stored view key; touch marks it active. The sleeper queues poc-preview-sleep for
/// an idle and a failed preview and leaves an active one. A new address ending in -preview is refused, and an address
/// change re-renders an awake preview.
/// </summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class PocPreviewEndpointTests(PocVariablesFixture fixture) : IClassFixture<PocVariablesFixture>
{
    private readonly PocImportClient _client = new(fixture);

    [Fact]
    public async Task Wake_QueuesTheWakeRun_ASecondWakeAnswersIt_AndAnotherPersonGets404()
    {
        var poc = await SeedAsync("pv-wake");

        var first = await WakeAsync(Ann, poc.Id);
        var second = await WakeAsync(Ann, poc.Id);

        first.StatusCode.Should().Be(HttpStatusCode.Accepted, await first.Content.ReadAsStringAsync());
        var runId = Json(await first.Content.ReadAsStringAsync()).GetProperty("runId").GetString();
        Queued(poc.Id).Should().ContainSingle().Which.Should().Match<AgentSmith.Contracts.Models.PipelineRequest>(q =>
            q.RunId == runId && q.PipelineName == PipelinePresets.PocPreviewWakeName);
        Json(await second.Content.ReadAsStringAsync()).GetProperty("runId").GetString().Should().Be(runId);
        (await WakeAsync(Bob, poc.Id)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var row = await RowAsync(poc.Id);
        (row.State, row.RunId).Should().Be((PocPreviewStates.Waking, runId));
    }

    // 2026-12-10-1df7: a chat's PoC never woken has no branch until its seed writes one, and the seed wakes it then; the
    // workspace's wake before that queues nothing, answers no state, and still remembers the dashboard origin.
    [Fact]
    public async Task Wake_ADraftingPocNeverWoken_QueuesNothing_AndRemembersTheOrigin()
    {
        var poc = await SeedAsync("pv-first");
        await _client.ReadAsync(db => db.Set<Poc>().Where(p => p.Id == poc.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.State, PocStates.Drafting)));

        var answer = await _client.CallFromAsync(Ann, HttpMethod.Post, $"/api/pocs/{poc.Id}/preview/wake", "https://dashboard.example.internal");

        answer.StatusCode.Should().Be(HttpStatusCode.OK, await answer.Content.ReadAsStringAsync());
        Json(await answer.Content.ReadAsStringAsync()).GetProperty("state").ValueKind.Should().Be(JsonValueKind.Null);
        Queued(poc.Id).Should().BeEmpty();
        var row = await RowAsync(poc.Id);
        (row.State, row.Origin).Should().Be(((string?)null, "https://dashboard.example.internal"));
    }

    [Fact]
    public void AwaitsFirstVersion_OnlyADraftingPocWithNoPreviewState()
    {
        Poc Row(string state, string? preview) => new() { State = state, Preview = preview is null ? null : new PreviewRow { State = preview } };

        PocPreviewWakeLauncher.AwaitsFirstVersion(Row(PocStates.Drafting, null)).Should().BeTrue();
        PocPreviewWakeLauncher.AwaitsFirstVersion(Row(PocStates.Drafting, PocPreviewStates.Failed)).Should().BeFalse();
        PocPreviewWakeLauncher.AwaitsFirstVersion(Row(PocStates.Ready, null)).Should().BeFalse();
    }

    [Fact]
    public async Task Wake_AnAwakePreview_IsOnlyMarkedActive()
    {
        var poc = await SeedAsync("pv-awake", PocPreviewStates.Awake, activeAt: 1);

        var answer = await WakeAsync(Ann, poc.Id);

        answer.StatusCode.Should().Be(HttpStatusCode.OK);
        Queued(poc.Id).Should().BeEmpty();
        (await RowAsync(poc.Id)).ActiveAtTicks.Should().BeGreaterThan(1);
    }

    [Fact]
    public async Task Url_APreviewNotUp_OrWithoutAViewKey_Is409_TouchMarksItActive()
    {
        var asleep = await SeedAsync("pv-url", PocPreviewStates.Asleep);
        var awake = await SeedAsync("pv-url-up", PocPreviewStates.Awake, activeAt: 1);

        var notUp = await _client.CallAsync(Ann, HttpMethod.Get, $"/api/pocs/{asleep.Id}/preview/url");
        var noKey = await _client.CallAsync(Ann, HttpMethod.Get, $"/api/pocs/{awake.Id}/preview/url");
        var touch = await _client.CallAsync(Ann, HttpMethod.Post, $"/api/pocs/{awake.Id}/preview/touch");

        (notUp.StatusCode, noKey.StatusCode, touch.StatusCode).Should().Be((HttpStatusCode.Conflict, HttpStatusCode.Conflict, HttpStatusCode.NoContent));
        (await notUp.Content.ReadAsStringAsync()).Should().Contain("wake it first");
        (await noKey.Content.ReadAsStringAsync()).Should().Contain("no stored view key");
        (await RowAsync(awake.Id)).ActiveAtTicks.Should().BeGreaterThan(1);
    }

    [Fact]
    public async Task Url_AnAwakePreviewWithItsViewKey_IsTheSignedIframeSrc()
    {
        var poc = await SeedAsync("pv-key", PocPreviewStates.Awake, activeAt: 1);
        await using (var scope = fixture.Server.Services.CreateAsyncScope())
            (await scope.ServiceProvider.GetRequiredService<AgentSmith.Application.Services.Admin.SecretWrite>().RunAsync(
                new AgentSmith.Contracts.Models.SecretWriteRequest(AgentSmith.Application.Services.Pocs.Preview.PocPreviewSecretNames.ViewKey,
                    AgentSmith.Contracts.Models.SecretWriteRequest.Set, new AgentSmith.Contracts.Models.SecretInput(new string('k', 64)), "test",
                    AgentSmith.Contracts.Models.SecretScope.PocPreview(poc.Id)), "run-key", default)).Written.Should().BeTrue();

        var answer = await _client.CallAsync(Ann, HttpMethod.Get, $"/api/pocs/{poc.Id}/preview/url");

        answer.StatusCode.Should().Be(HttpStatusCode.OK, await answer.Content.ReadAsStringAsync());
        Json(await answer.Content.ReadAsStringAsync()).GetProperty("url").GetString()
            .Should().StartWith("https://pv-key-preview.poc.example.internal/?codeably_view=");
    }

    [Fact]
    public async Task Sleeper_PutsIdleAndFailedPreviewsToSleep_AndLeavesAnActiveOne()
    {
        var idle = await SeedAsync("pv-idle", PocPreviewStates.Awake, activeAt: DateTimeOffset.UtcNow.AddHours(-1).UtcTicks);
        var failed = await SeedAsync("pv-failed", PocPreviewStates.Failed, activeAt: DateTimeOffset.UtcNow.UtcTicks);
        var active = await SeedAsync("pv-active", PocPreviewStates.Awake, activeAt: DateTimeOffset.UtcNow.UtcTicks);

        await using (var scope = fixture.Server.Services.CreateAsyncScope())
            (await scope.ServiceProvider.GetRequiredService<PocPreviewSleeper>().RunAsync(fixture.Pocs.Preview, default)).Should().BeGreaterThanOrEqualTo(2);

        Queued(idle.Id).Should().ContainSingle().Which.PipelineName.Should().Be(PipelinePresets.PocPreviewSleepName);
        Queued(failed.Id).Should().ContainSingle().Which.PipelineName.Should().Be(PipelinePresets.PocPreviewSleepName);
        Queued(active.Id).Should().BeEmpty();
    }

    // After the code review of PR #1132: the workspace's request names the dashboard origin; an up preview rendered for
    // another one (or none) is rendered again, so the dashboard's iframe is not refused.
    [Fact]
    public async Task Touch_FromAnOriginTheRenderDidNotFrame_RemembersIt_AndRendersThePreviewAgain()
    {
        var poc = await SeedAsync("pv-origin", PocPreviewStates.Awake, activeAt: DateTimeOffset.UtcNow.UtcTicks);
        var touch = await _client.CallFromAsync(Ann, HttpMethod.Post, $"/api/pocs/{poc.Id}/preview/touch", "https://dashboard.example.internal");

        touch.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await RowAsync(poc.Id)).Origin.Should().Be("https://dashboard.example.internal");
        Queued(poc.Id).Should().ContainSingle().Which.PipelineName.Should().Be(PipelinePresets.PocPreviewWakeName);
    }

    [Fact]
    public async Task Sleeper_AnUpPreviewWhoseRenderIsStale_IsRenderedAgain()
    {
        var moved = await SeedAsync("pv-moved", PocPreviewStates.Awake, activeAt: DateTimeOffset.UtcNow.UtcTicks, rendered: false);

        await using (var scope = fixture.Server.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<PocPreviewSleeper>().RunAsync(fixture.Pocs.Preview, default);

        Queued(moved.Id).Should().ContainSingle().Which.PipelineName.Should().Be(PipelinePresets.PocPreviewWakeName);
    }

    // A wake that never reached its run's end stops counting after wake_deadline_seconds and is put to sleep.
    [Fact]
    public async Task Sleeper_AStaleWakingPreview_WithoutALiveRun_IsPutToSleep()
    {
        var stale = await SeedAsync("pv-stale", PocPreviewStates.Waking, activeAt: DateTimeOffset.UtcNow.AddHours(-1).UtcTicks);

        await using (var scope = fixture.Server.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<PocPreviewSleeper>().RunAsync(fixture.Pocs.Preview, default);

        Queued(stale.Id).Should().ContainSingle().Which.PipelineName.Should().Be(PipelinePresets.PocPreviewSleepName);
    }

    // 2026-12-10-0bcea: so does a wake that died while it synced.
    [Fact]
    public async Task Sleeper_AStaleSyncingPreview_WithoutALiveRun_IsPutToSleep()
    {
        var stale = await SeedAsync("pv-stale-sync", PocPreviewStates.Syncing, activeAt: DateTimeOffset.UtcNow.AddHours(-1).UtcTicks);

        await using (var scope = fixture.Server.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<PocPreviewSleeper>().RunAsync(fixture.Pocs.Preview, default);

        Queued(stale.Id).Should().ContainSingle().Which.PipelineName.Should().Be(PipelinePresets.PocPreviewSleepName);
    }

    // 2026-12-10-0bcea: a wake asked again while its run syncs answers that run, as while it was waking.
    [Fact]
    public async Task Wake_WhileTheWakeSyncs_AnswersItsRun()
    {
        var poc = await SeedAsync("pv-wake-sync");
        var runId = Json(await (await WakeAsync(Ann, poc.Id)).Content.ReadAsStringAsync()).GetProperty("runId").GetString();
        await _client.ReadAsync(db => db.Set<PreviewRow>().Where(p => p.PocId == poc.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.State, PocPreviewStates.Syncing)));

        var again = await WakeAsync(Ann, poc.Id);

        Json(await again.Content.ReadAsStringAsync()).GetProperty("runId").GetString().Should().Be(runId);
        Queued(poc.Id).Should().ContainSingle();
    }

    [Fact]
    public async Task Address_ANewOneEndingInPreview_IsRefused_AChangeReRendersAnAwakePreview()
    {
        var poc = await SeedAsync("pv-addr", PocPreviewStates.Awake, activeAt: 1);

        var refused = await _client.CallAsync(Ann, HttpMethod.Put, $"/api/pocs/{poc.Id}/address", new { address = "pv-addr2-preview" });
        var moved = await _client.CallAsync(Ann, HttpMethod.Put, $"/api/pocs/{poc.Id}/address", new { address = "pv-addr2" });

        refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await refused.Content.ReadAsStringAsync()).Should().Contain("ends in '-preview'");
        moved.StatusCode.Should().Be(HttpStatusCode.OK, await moved.Content.ReadAsStringAsync());
        Queued(poc.Id).Select(q => q.PipelineName).Should().Contain(PipelinePresets.PocPreviewWakeName);
    }

    // 2026-12-14-666cd: a variable written renders an up preview again, so it restarts with the change; an asleep one takes
    // it at its next wake and queues nothing now.
    [Fact]
    public async Task VariablesWrite_OnAnUpPreview_QueuesTheReRender_AnAsleepOneNothing()
    {
        var up = await SeedAsync("pv-vars-up", PocPreviewStates.Awake, activeAt: DateTimeOffset.UtcNow.UtcTicks);
        var asleep = await SeedAsync("pv-vars-asleep", PocPreviewStates.Asleep);

        foreach (var poc in new[] { up, asleep })
            (await _client.CallAsync(Ann, HttpMethod.Put, $"/api/pocs/{poc.Id}/variables",
                new { set = new[] { new { name = "LOG_LEVEL", secret = false, value = "debug" } } })).StatusCode.Should().Be(HttpStatusCode.OK);

        Queued(up.Id).Select(q => q.PipelineName).Should().Contain(PipelinePresets.PocPreviewWakeName);
        Queued(asleep.Id).Should().NotContain(q => q.PipelineName == PipelinePresets.PocPreviewWakeName);
    }

    [Fact]
    public async Task Sleeper_AnUpPreviewWhoseVariablesChanged_IsRenderedAgain_AnUnchangedOneIsNot()
    {
        var changed = await SeedAsync("pv-vars-changed", PocPreviewStates.Awake, activeAt: DateTimeOffset.UtcNow.UtcTicks);
        var same = await SeedAsync("pv-vars-same", PocPreviewStates.Awake, activeAt: DateTimeOffset.UtcNow.UtcTicks);
        var plain = PocPlainVariables.ToJson([new PocPlainVariable("LOG_LEVEL", "debug", "ann-person", DateTimeOffset.UtcNow)]);
        await _client.ReadAsync(db => db.Set<Poc>().Where(p => p.Id == changed.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.PlainVariablesJson, plain)));

        await using (var scope = fixture.Server.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<PocPreviewSleeper>().RunAsync(fixture.Pocs.Preview, default);

        Queued(changed.Id).Should().ContainSingle().Which.PipelineName.Should().Be(PipelinePresets.PocPreviewWakeName);
        Queued(same.Id).Should().BeEmpty();
    }

    // 2026-12-21-20d2, characterised before the move through the store and the sleeper only: an idle, a failed and a
    // stale waking preview are put to sleep; an active one rendered as a render gives it now is left alone.
    [Fact]
    public async Task Sleeper_ThroughTheStore_IdleFailedAndStaleWakingSleep_AnActiveRenderedOneIsLeft()
    {
        var (idle, failed, waking, active) = (await SeedAsync("pv-c-idle", rendered: false), await SeedAsync("pv-c-failed", rendered: false),
            await SeedAsync("pv-c-waking", rendered: false), await SeedAsync("pv-c-active", rendered: false));
        await using (var scope = fixture.Server.Services.CreateAsyncScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IPocPreviewStore>();
            await store.RecordAsync(idle.Id, PocPreviewStates.Awake, "1.0.0", default);
            await store.RecordAsync(failed.Id, PocPreviewStates.Failed, null, default);
            await store.RecordAsync(waking.Id, PocPreviewStates.Waking, null, default);
            await store.RecordAsync(active.Id, PocPreviewStates.Awake, "1.0.0", default);
            await store.TouchAsync(active.Id, default);
            var now = await scope.ServiceProvider.GetRequiredService<PocPreviewWakeLauncher>().RenderNowAsync(active, default);
            await store.RecordRenderedAsync(active.Id, now!, default);

            await scope.ServiceProvider.GetRequiredService<PocPreviewSleeper>().RunAsync(fixture.Pocs.Preview, default);
        }

        foreach (var asleep in new[] { idle, failed, waking })
            Queued(asleep.Id).Should().ContainSingle().Which.PipelineName.Should().Be(PipelinePresets.PocPreviewSleepName);
        Queued(active.Id).Should().BeEmpty();
    }

    [Fact]
    public async Task HostedPass_WithPocsOff_PutsNothingToSleep()
    {
        var idle = await SeedAsync("pv-off", PocPreviewStates.Awake, activeAt: 1);
        var service = new PocPreviewHostedService(fixture.Server.Services, new AgentSmith.Contracts.Models.Configuration.ServerContext("c.yml"),
            Moq.Mock.Of<AgentSmith.Contracts.Services.IConfigurationLoader>(), Microsoft.Extensions.Logging.Abstractions.NullLogger<PocPreviewHostedService>.Instance);

        await service.PassAsync(new AgentSmith.Contracts.Models.Configuration.AgentSmithConfig
        {
            Pocs = new AgentSmith.Contracts.Models.Configuration.PocsConfig { Enabled = false, Targets = fixture.Pocs.Targets },
        }, default);

        Queued(idle.Id).Should().BeEmpty();
        PocPreviewHostedService.Subsystem.Should().Be("poc-preview");
    }

    // 2026-12-20-7534j: a ticket branch preview idle past idle_seconds sleeps through its row; an active one is left.
    [Fact]
    public async Task SleeperPass_IdleBranch_Slept()
    {
        var idle = await BranchAsync("sleep-idle", DateTimeOffset.UtcNow.AddHours(-1).UtcTicks);
        var active = await BranchAsync("sleep-active", DateTimeOffset.UtcNow.UtcTicks);

        await using (var scope = fixture.Server.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<PocPreviewSleeper>().RunAsync(fixture.Pocs.Preview, default);

        QueuedBranch(idle).Should().ContainSingle().Which.Should().Match<AgentSmith.Contracts.Models.PipelineRequest>(q =>
            q.PipelineName == PipelinePresets.PocPreviewSleepName && q.ProjectName == "web");
        QueuedBranch(active).Should().NotContain(q => q.PipelineName == PipelinePresets.PocPreviewSleepName, "it is active");
    }

    private Task<long> BranchAsync(string ticket, long activeAt) => _client.ReadAsync(async db =>
    {
        var row = new PreviewRow
        {
            Kind = AgentSmith.Infrastructure.Persistence.Models.PreviewKinds.Branch, Project = "web", Ticket = ticket, Branch = $"codeably/{ticket}",
            Repo = "web-src", Folder = "", Target = "main", Key = $"web-{ticket}", State = PocPreviewStates.Awake, ActiveAtTicks = activeAt,
        };
        db.Add(row);
        await db.SaveChangesAsync();
        return row.Id;
    });

    private List<AgentSmith.Contracts.Models.PipelineRequest> QueuedBranch(long previewId)
    {
        lock (fixture.Queued)
            return [.. fixture.Queued.Where(q => q.Context is { } c && c.TryGetValue(ContextKeys.PreviewId, out var id) && id.ToString() == previewId.ToString())];
    }

    [Fact]
    public void Full_NamesTheValueTheReasonAndTheKey() =>
        PocPreviewWakeLauncher.Full(3).Should().Contain("3 previews are awake").And.Contain("room for that many dev pods")
            .And.Contain(AgentSmith.Contracts.Models.Configuration.PocPreviewConfig.MaxAwakeKey);

    private Task<HttpResponseMessage> WakeAsync(string group, long pocId) =>
        _client.CallAsync(group, HttpMethod.Post, $"/api/pocs/{pocId}/preview/wake");

    private List<AgentSmith.Contracts.Models.PipelineRequest> Queued(long pocId)
    {
        lock (fixture.Queued)
            return [.. fixture.Queued.Where(q => q.Context is { } c && c.TryGetValue(ContextKeys.PocId, out var id) && id.ToString() == pocId.ToString())];
    }

    private Task<PreviewRow> RowAsync(long pocId) => _client.ReadAsync(db => db.Set<PreviewRow>().AsNoTracking().SingleAsync(p => p.PocId == pocId));

    // A seeded preview was rendered as a render would give it now, unless the test says otherwise.
    private async Task<Poc> SeedAsync(string name, string? state = null, long? activeAt = null, bool rendered = true)
    {
        var poc = await _client.ReadAsync(async db =>
        {
            var row = PocRows.Poc(name, "poc-ann");
            row.Owner = "ann-person";
            var added = await PocRows.AddAsync(db, row);
            if (state is null && activeAt is null && !rendered) return added;
            db.Add(new PreviewRow { PocId = added.Id, State = state, ActiveAtTicks = activeAt });
            await db.SaveChangesAsync();
            return added;
        });
        if (!rendered) return poc;
        await using var scope = fixture.Server.Services.CreateAsyncScope();
        var now = await scope.ServiceProvider.GetRequiredService<PocPreviewWakeLauncher>().RenderNowAsync(poc, default);
        return await _client.ReadAsync(async db =>
        {
            await db.Set<PreviewRow>().Where(p => p.PocId == poc.Id).ExecuteUpdateAsync(set => set.SetProperty(p => p.Rendered, now));
            return await db.Set<Poc>().AsNoTracking().Include(p => p.Preview).SingleAsync(p => p.Id == poc.Id);
        });
    }

    private static JsonElement Json(string text) => JsonDocument.Parse(text).RootElement;
}
