using AgentSmith.Application.Services.Pocs.Preview;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Preview;

/// <summary>2026-12-10-0bcea: the dev server's sync status answer.</summary>
public sealed class PocPreviewSyncStatusTests
{
    [Theory]
    [InlineData("""{"state":"building","revision":"r1"}""", "building")]
    [InlineData("""{"state":"ready"}""", "ready")]
    [InlineData("""{"state":3}""", null)]
    [InlineData("""["ready"]""", null)]
    [InlineData("synced", null)]
    public void StateOf_ReadsTheStateField_OrNothing(string said, string? state) =>
        PocPreviewSyncStatus.StateOf(said).Should().Be(state);

    [Fact]
    public void ErrorOf_NamesTheBuildError_OrTheWholeAnswer()
    {
        PocPreviewSyncStatus.ErrorOf("""{"state":"failed","error":"npm ci exited 1"}""").Should().Be("npm ci exited 1");
        PocPreviewSyncStatus.ErrorOf("""{"state":"failed"}""").Should().Be("""{"state":"failed"}""");
    }
}
