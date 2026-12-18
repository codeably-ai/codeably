using AgentSmith.Contracts.Models.Configuration;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Keeper;

/// <summary>2026-12-17-3524a: pocs.git_sandbox.keep_seconds is 0 or 300 to 7776000; the default keeps two hours, cold.</summary>
public sealed class PocGitSandboxConfigTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(300)]
    [InlineData(7200)]
    [InlineData(7_776_000)]
    public void Problems_KeepSecondsInRange_None(int seconds) =>
        new PocGitSandboxConfig { KeepSeconds = seconds }.Problems().Should().BeEmpty();

    [Theory]
    [InlineData(-1)]
    [InlineData(299)]
    [InlineData(7_776_001)]
    public void Problems_KeepSecondsOutOfRange_NamesTheKey(int seconds) =>
        new PocsConfig { GitSandbox = new PocGitSandboxConfig { KeepSeconds = seconds } }.Problems()
            .Should().ContainSingle().Which.Should().StartWith($"{PocGitSandboxConfig.KeepSecondsKey} is {seconds};");

    [Fact]
    public void Defaults_KeepTwoHours_NoWarmStart()
    {
        var config = new PocsConfig().GitSandbox;
        config.KeepSeconds.Should().Be(7200);
        config.WarmOnStart.Should().BeFalse();
    }
}
