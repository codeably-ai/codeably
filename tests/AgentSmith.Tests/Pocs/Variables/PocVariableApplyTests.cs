using AgentSmith.Contracts.Pocs;
using AgentSmith.Server.Services.Pocs.Variables;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Variables;

/// <summary>2026-12-14-666cd: a draft's note says what its preview does with the change — an up one restarts, any other
/// takes it at its next wake.</summary>
public sealed class PocVariableApplyTests
{
    [Theory]
    [InlineData(PocPreviewStates.Awake)]
    [InlineData(PocPreviewStates.Unsynced)]
    public void DraftNote_AnUpPreview_Restarts(string state) =>
        PocVariableApply.DraftNote("field-visits", state).Should().Contain("its preview restarts with the change");

    [Theory]
    [InlineData(PocPreviewStates.Asleep)]
    [InlineData(PocPreviewStates.Waking)]
    [InlineData(null)]
    public void DraftNote_AnyOtherPreview_TakesItAtItsNextWake(string? state) =>
        PocVariableApply.DraftNote("field-visits", state).Should().Contain("at its next wake").And.NotContain("restarts");
}
