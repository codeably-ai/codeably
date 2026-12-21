using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Application.Services.Pocs.Audience;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Domain.Models;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Audience;

/// <summary>
/// 2026-12-20-7534e: PocAudienceGate runs in poc-deploy (a ZIP, which never meets Publish's row rule) and poc-publish before
/// GitOpsCommit, and refuses a PoC whose privacy confirmation no longer covers what it discloses or whose audience is outside
/// its connections' frames, naming what changed. With no technical connection it passes.
/// </summary>
public sealed class PocAudienceGateTests
{
    private static readonly PocConnectionFrame Sales = new("sales-db", 5, null, "orders: region=EU");

    [Fact]
    public async Task PocAudienceGate_ZipStaleConfirmation_Refused()
    {
        var confirmed = PocPrivacyFingerprint.Confirm(PocAudienceRuleTests.Audience(PocSignInModes.Named, "ann"), [Sales], "ann", 1);
        var now = PocAudienceRuleTests.Audience(PocSignInModes.Named, "ann", "bob") with { Confirmed = confirmed };

        var result = await RunAsync(now, [Sales]);

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain("'bob' joined its audience");
    }

    [Fact]
    public async Task PocAudienceGate_Confirmed_Passes()
    {
        var audience = PocAudienceRuleTests.Audience(PocSignInModes.Named, "ann");
        var current = audience with { Confirmed = PocPrivacyFingerprint.Confirm(audience, [Sales], "ann", 1) };

        (await RunAsync(current, [Sales])).IsSuccess.Should().BeTrue();
        (await RunAsync(PocAudienceRuleTests.Audience(PocSignInModes.Tenant, "ann"), [])).IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData(PipelinePresets.PocDeployName)]
    [InlineData(PipelinePresets.PocPublishName)]
    public void PocAudienceGate_RunsBeforeGitOpsCommit(string preset)
    {
        var steps = preset == PipelinePresets.PocDeployName ? PipelinePresets.PocDeploy : PipelinePresets.PocPublish;

        steps.Should().Contain(CommandNames.PocAudienceGate);
        steps.ToList().IndexOf(CommandNames.PocAudienceGate).Should().BeLessThan(steps.ToList().IndexOf(CommandNames.GitOpsCommit));
    }

    private static Task<CommandResult> RunAsync(PocAudience audience, IReadOnlyList<PocConnectionFrame> frames)
    {
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.PocId, "7");
        return new PocAudienceGateHandler(new Store(audience), new Frames(frames))
            .ExecuteAsync(new PocAudienceGateContext(pipeline, new ResolvedProject { Name = "poc-ann" }, PocSeeds.From(pipeline)), default);
    }

    private sealed class Store(PocAudience audience) : IPocAudienceStore
    {
        public Task<PocAudience?> ReadAsync(long pocId, CancellationToken ct) => Task.FromResult<PocAudience?>(audience);
    }

    internal sealed class Frames(IReadOnlyList<PocConnectionFrame> frames) : IPocConnectionFrames
    {
        public IReadOnlyList<PocConnectionFrame> Current { get; set; } = frames;

        public Task<IReadOnlyList<PocConnectionFrame>> TechnicalAsync(long pocId, CancellationToken ct) => Task.FromResult(Current);
    }
}
