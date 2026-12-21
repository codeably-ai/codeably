using AgentSmith.Application.Services.DeployWatch;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Sandbox.Wire;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.DeployWatch;

/// <summary>2026-12-20-7534i: each first-parent commit between the previous green version and this one gives the specs whose
/// done file it adds the other files it changes; a done file alone leaves its spec unattributed; a version that is no ref
/// turns attribution off.</summary>
public sealed class DeployWatchChangesTests
{
    private const string Log =
        "@@aaa111\n\nM\tsrc/Checkout.cs\nA\tsrc/CheckoutTests.cs\nA\t.codeably/specs/done/2026-12-20-7534a-checkout-retry.yaml\n"
        + "M\t.codeably/contexts/default/done.md\n"
        + "@@bbb222\n\nA\t.codeably/specs/done/2026-12-20-7534b-cart-badge.yaml\n"
        + "@@ccc333\n\nM\tREADME.md\n";

    [Fact]
    public void DeployWatchChanges_SquashMerge_MapsSpecToFiles()
    {
        var changes = DeployWatchChanges.Parse(Log);

        changes.Specs.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new KeyValuePair<string, IReadOnlyList<string>>("2026-12-20-7534a", ["src/Checkout.cs", "src/CheckoutTests.cs"]),
            "the squash commit carries the spec's code beside its done file; the records under .codeably are not its code");
        changes.Render().Should().Contain("- 2026-12-20-7534a: src/Checkout.cs, src/CheckoutTests.cs");
    }

    [Fact]
    public void DeployWatchChanges_DoneFileAlone_LeavesSpecUnattributed()
    {
        var changes = DeployWatchChanges.Parse(Log);

        changes.Unattributed.Should().Equal("2026-12-20-7534b");
        changes.Specs.Should().NotContainKey("2026-12-20-7534b");
        changes.Render().Should().Contain("Unattributed (the done file came in a commit of its own): 2026-12-20-7534b.");
    }

    [Fact]
    public async Task DeployWatchChanges_VersionNotARef_TurnsAttributionOff()
    {
        var sandbox = new Mock<ISandbox>();
        sandbox.Setup(s => s.RunStepAsync(It.IsAny<Step>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Step step, IProgress<StepEvent>? _, CancellationToken _) =>
                new StepResult(StepResult.CurrentSchemaVersion, step.StepId, step.Args!.Any(a => a.StartsWith("build-42", StringComparison.Ordinal)) ? 1 : 0,
                    false, 0, null, string.Empty));
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.Sandbox, sandbox.Object);
        pipeline.Set(ContextKeys.DeployWatchVersion, "build-42");
        pipeline.Set(ContextKeys.DeployWatchPreviousVersion, "v1");

        var changes = await DeployWatchChangesHandler.ChangesAsync(pipeline, default);

        changes.Off.Should().Be("version 'build-42' is no git ref of the context's repository.");
        changes.Render().Should().StartWith("Attribution is off:");
    }

    [Fact]
    public async Task DeployWatchChanges_NoPreviousGreen_TurnsAttributionOff()
    {
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.DeployWatchVersion, "v2");

        (await DeployWatchChangesHandler.ChangesAsync(pipeline, default)).Off.Should().Contain("no earlier green deploy");
    }
}
