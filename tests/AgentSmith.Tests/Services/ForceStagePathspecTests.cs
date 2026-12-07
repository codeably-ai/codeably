using AgentSmith.Application.Services;
using FluentAssertions;

namespace AgentSmith.Tests.Services;

/// <summary>2026-12-07-ccdf: the reference exclude goes only where a staged path contains the directory.</summary>
public sealed class ForceStagePathspecTests
{
    private const string Exclude = ":(exclude).codeably/reference";

    [Fact]
    public void ForceStagePathspec_FilesOutsideReference_CarryNoExclude() =>
        ForceStagePathspec.For([".codeably/specs/planned/a.yaml", ".codeably/specs/planned/a.md"])
            .Should().Equal(".codeably/specs/planned/a.yaml", ".codeably/specs/planned/a.md");

    [Theory]
    [InlineData(".codeably")]
    [InlineData(".codeably/")]
    [InlineData("./.codeably")]
    [InlineData(".")]
    public void ForceStagePathspec_AncestorOfReference_KeepsExclude(string path) =>
        ForceStagePathspec.For([path]).Should().Equal(path, Exclude);

    [Fact]
    public void ForceStagePathspec_PathInsideReference_IsDropped() =>
        ForceStagePathspec.For([".codeably/reference/site/index.html", "src/a.cs"]).Should().Equal("src/a.cs");

    [Fact]
    public void ForceStagePathspec_OnlyReferencePaths_StagesNothing() =>
        ForceStagePathspec.For([".codeably/reference"]).Should().BeEmpty();

    [Fact]
    public void ForceStagePathspec_SiblingWithSharedPrefix_IsNotTreatedAsReference() =>
        ForceStagePathspec.For([".codeably/references.md"]).Should().Equal(".codeably/references.md");
}
