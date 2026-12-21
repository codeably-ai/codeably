using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;

namespace AgentSmith.Tests.Dialogue;

/// <summary>2026-12-21-4b12: dialogue.dashboard_url when set, else the one public origin CODEABLY_DASHBOARD_ORIGIN names.</summary>
public sealed class DashboardAddressTests
{
    private const string One = "https://codeably.example.test";

    [Fact]
    public void DashboardAddress_SettingSet_Wins() =>
        Of("https://set.example.test/", One).Should().Be(new DashboardAddressResolution("https://set.example.test", DashboardAddressSources.Setting, null));

    [Fact]
    public void DashboardAddress_EmptyOneOrigin_UsesIt() =>
        Of("  ", One).Should().Be(new DashboardAddressResolution(One, DashboardAddressSources.Environment, null));

    [Fact]
    public void DashboardAddress_EmptySeveralOrigins_NoneWithReason()
    {
        var resolved = Of(null, $"{One},https://second.example.test");

        resolved.Address.Should().BeNull();
        resolved.Missing.Should().Contain("several origins").And.Contain("https://second.example.test").And.Contain("dialogue.dashboard_url");
    }

    [Theory]
    [InlineData("http://localhost:3000")]
    [InlineData("http://127.0.0.1:3000,http://0.0.0.0:3000")]
    [InlineData("http://[::1]:3000")]
    [InlineData("http://[::]:3000")]
    [InlineData("http://localhost.:3000")]
    [InlineData("https://user:pw@codeably.example.com")]
    public void DashboardAddress_OnlyLoopback_None(string origins) =>
        Of(null, origins).Should().Match<DashboardAddressResolution>(r => r.Address == null && r.Source == DashboardAddressSources.None && r.Missing != null);

    [Fact]
    public void DashboardAddress_LocalhostPlusOne_UsesOne() => Of(null, $"http://localhost:3000,{One}").Address.Should().Be(One);

    [Fact]
    public void DashboardAddress_TrailingSlash_Trimmed() => Of(null, One + "/").Address.Should().Be(One);

    [Fact]
    public void DashboardAddress_EntryWithPath_TakesOrigin() => Of(null, One + "/dashboard/").Address.Should().Be(One);

    [Fact]
    public void DashboardAddress_WhitespaceOrEmptyEntries_Skipped() => Of(null, $" , ,{One} ,").Address.Should().Be(One);

    [Fact]
    public void DashboardAddress_UnsetEnv_DefaultLocalhost_None() => Of(null, null).Address.Should().BeNull();

    [Fact]
    public void DashboardAddress_SameOriginTwice_IsOne() => Of(null, $"{One},{One.ToUpperInvariant()}/").Address.Should().Be(One);

    private static DashboardAddressResolution Of(string? setting, string? origins) =>
        DashboardAddressRig.With(origins).Of(new DialogueGlobalConfig { DashboardUrl = setting });
}
