using AgentSmith.Server.Services.Config;
using FluentAssertions;

namespace AgentSmith.Tests.ConfigStudio;

/// <summary>2026-12-07-cadc: only the slash routing leaves encoded is turned back.</summary>
public sealed class ConfigRouteIdTests
{
    [Theory]
    [InlineData("https:%2F%2Fgithub.com%2Fowner%2Fname", "https://github.com/owner/name")]
    [InlineData("a%2fb", "a/b")]
    [InlineData("plain-id", "plain-id")]
    public void ConfigRouteId_Decode_EncodedSlash_BecomesSlash(string routeValue, string expected) =>
        ConfigRouteId.Decode(routeValue).Should().Be(expected);

    [Fact]
    public void ConfigRouteId_Decode_OtherEscapes_AreLeftAlone() =>
        ConfigRouteId.Decode("id%41%20x").Should().Be("id%41%20x");
}
