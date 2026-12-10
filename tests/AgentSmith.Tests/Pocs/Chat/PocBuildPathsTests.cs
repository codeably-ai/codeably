using AgentSmith.Application.Services.Pocs.Chat;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Chat;

/// <summary>2026-12-07-77d3f: a path the model names resolves inside /work/poc or not at all.</summary>
public sealed class PocBuildPathsTests
{
    [Theory]
    [InlineData("a.ts", "a.ts")]
    [InlineData("./web/./src/a.ts", "web/src/a.ts")]
    [InlineData("/work/poc/api/x.ts", "api/x.ts")]
    [InlineData("web\\b.ts", "web/b.ts")]
    public void Relative_APathInsideTheFolder_IsNormalised(string path, string expected) =>
        PocBuildPaths.Relative(path).Should().Be(expected);

    [Theory]
    [InlineData("/work/other/a.ts")]
    [InlineData("../a.ts")]
    [InlineData("/work/poc")]
    [InlineData(" ")]
    public void Relative_APathLeavingTheFolder_IsNothing(string path) => PocBuildPaths.Relative(path).Should().BeNull();

    [Fact]
    public void Absolute_PrefixesThePocFolder() => PocBuildPaths.Absolute("a/b.ts").Should().Be("/work/poc/a/b.ts");

    [Theory]
    [InlineData("web/a.ts", "/work/poc/web/a.ts")]
    [InlineData("/work/uploads/set-1/x.csv", "/work/uploads/set-1/x.csv")]
    [InlineData("/work/uploads/set-1/./x.csv", null)]
    [InlineData("/work/uploads/../poc/a.ts", null)]
    [InlineData("/etc/passwd", null)]
    public void Readable_APocFileOrAnUpload_IsTheAbsolutePath_ElseNothing(string path, string? expected) =>
        PocBuildPaths.Readable(path).Should().Be(expected);
}
