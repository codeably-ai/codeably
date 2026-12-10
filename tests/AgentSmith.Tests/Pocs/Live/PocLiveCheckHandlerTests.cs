using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Live;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;
using AgentSmith.Tests.Pocs.GitOps;
using AgentSmith.Tests.Pocs.Rollout;
using AgentSmith.Tests.Pocs.Scan;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Pocs.Live;

/// <summary>2026-12-10-0e50b: the step after the rollout follow — it checks a settled rollout's live address, records the
/// notes as the revision's live stage, and ends green whatever it finds or cannot reach.</summary>
public sealed class PocLiveCheckHandlerTests
{
    private readonly FakeAddressProbe _probe = new() { Status = _ => 200 };
    private readonly FakeScanStore _scans = new();
    private readonly FakeGitOpsStore _pocs = new()
    {
        Poc = new PocGitOpsSubject(7, "todo", "poc-ann", "main", 1, 2, null, null, null, null, "todo") { Branch = "poc/main/todo" },
    };

    [Fact]
    public async Task Execute_SettledHealthy_ChecksTheAddress_AndRecordsTheNotes()
    {
        _scans.Rows[2] = new FakeScanStore.Row { RolloutState = PocRolloutStates.Healthy };
        _probe.Content = url => url.AbsolutePath == "/.env" ? ("text/plain", 87) : ("text/html", 512);

        var result = await Handler().ExecuteAsync(Context(), default);

        result.IsSuccess.Should().BeTrue();
        result.Message.Should().Contain("https://todo.poc.example.internal").And.Contain("/.env");
        _probe.Probed[0].Should().Be(new Uri("https://todo.poc.example.internal/"));
        var recorded = _scans.Live.Should().ContainSingle().Subject;
        recorded.Revision.Should().Be(2);
        PocScanVerdict.FromJson(recorded.VerdictJson)!.Notes.Select(n => n.Id).Should().Equal("live:anonymous", "live:/.env");
    }

    [Fact]
    public async Task Execute_NotFollowed_UsesTheAddressThatAnswered()
    {
        _scans.Rows[2] = new FakeScanStore.Row { RolloutState = PocRolloutStates.Unfollowed, LiveUrl = "http://todo.poc.example.internal" };

        (await Handler().ExecuteAsync(Context(), default)).IsSuccess.Should().BeTrue();

        _probe.Probed[0].Should().Be(new Uri("http://todo.poc.example.internal/"));
    }

    [Fact]
    public async Task Execute_RolloutDidNotSettle_SkipsWithTheReason()
    {
        _scans.Rows[2] = new FakeScanStore.Row { RolloutState = PocRolloutStates.Failed };

        var result = await Handler().ExecuteAsync(Context(), default);

        result.IsSuccess.Should().BeTrue();
        result.Message.Should().Contain("skipped").And.Contain("failed");
        _probe.Probed.Should().BeEmpty();
        _scans.Live.Should().BeEmpty();
    }

    [Fact]
    public async Task Execute_AddressGivesNoAnswer_EndsGreenDegraded_RecordingNothing()
    {
        _scans.Rows[2] = new FakeScanStore.Row { RolloutState = PocRolloutStates.Healthy };
        _probe.Status = _ => null;

        var result = await Handler().ExecuteAsync(Context(), default);

        result.IsSuccess.Should().BeTrue();
        result.Message.Should().Contain("degraded").And.Contain("ConnectionError");
        _scans.Live.Should().BeEmpty();
    }

    [Fact]
    public async Task Execute_ASettledAct_ChecksNothing()
    {
        var context = Context();
        context.Pipeline.Set(ContextKeys.PocActSettled, "the PoC was extended");

        (await Handler().ExecuteAsync(context, default)).Message.Should().Contain("Nothing to check");
        _probe.Probed.Should().BeEmpty();
    }

    [Fact]
    public void Presets_DeployAndPublish_CheckRightAfterTheFollow()
    {
        foreach (var preset in new[] { PipelinePresets.PocDeploy, PipelinePresets.PocPublish })
            preset.SkipWhile(c => c != CommandNames.PocRolloutFollow).Take(2)
                .Should().Equal(CommandNames.PocRolloutFollow, CommandNames.PocLiveCheck);
    }

    private static PocLiveCheckContext Context()
    {
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.PocId, "7");
        return new PocLiveCheckContext(pipeline, new ResolvedProject { Name = "poc-ann" }, PocSeeds.From(pipeline));
    }

    private PocLiveCheckHandler Handler()
    {
        var config = new AgentSmithConfig { Pocs = PocsConfigTests.Sound() };
        var source = new PocsConfigSource(Mock.Of<IConfigurationLoader>(l => l.LoadConfig(It.IsAny<string>()) == config), new ServerContext("c.yml"));
        return new PocLiveCheckHandler(_pocs, _scans, source, new PocLiveCheck(_probe, new PocExposurePaths()), TimeProvider.System,
            NullLogger<PocLiveCheckHandler>.Instance);
    }
}
