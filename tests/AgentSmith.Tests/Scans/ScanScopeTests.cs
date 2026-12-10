using AgentSmith.Contracts.Models;
using FluentAssertions;

namespace AgentSmith.Tests.Scans;

/// <summary>2026-12-10-0e50a: the scope is the origin and path of the target the operator named.</summary>
public sealed class ScanScopeTests
{
    [Fact]
    public void Of_TargetWithPortAndPath_KeepsOriginAndBasePath()
    {
        var scope = ScanScope.Of("https://a.example:8443/v1");

        scope.Origin.Should().Be("https://a.example:8443");
        scope.BasePath.Should().Be("/v1");
        scope.Authority.Should().Be("a.example:8443");
        scope.Scheme.Should().Be("https");
    }

    [Fact]
    public void Contains_OnlyUrlsOnTheTargetsOrigin()
    {
        var scope = ScanScope.Of("https://a.example:8443/v1");

        scope.Contains("https://a.example:8443/y").Should().BeTrue();
        scope.Contains("https://b.example/x").Should().BeFalse();
        scope.Contains("http://a.example:8443/y").Should().BeFalse("another scheme is another origin");
        scope.Contains("/relative").Should().BeFalse();
    }

    [Theory]
    [InlineData("https://h", "", "https://h")]
    [InlineData("https://h", "/api", "https://h/api")]
    [InlineData("https://h/v1/", "api", "https://h/v1/api")]
    [InlineData("https://h/v1", "/", "https://h/v1")]
    public void Join_PutsOneSlashBetweenBaseAndPath(string target, string path, string expected) =>
        ScanScope.Of(target).Join(path).Should().Be(expected);

    [Fact]
    public void Of_NotAnHttpUrl_IsRefused()
    {
        var act = () => ScanScope.Of("ftp://h");
        act.Should().Throw<ArgumentException>().WithMessage("*absolute http(s) URL*");
    }
}
