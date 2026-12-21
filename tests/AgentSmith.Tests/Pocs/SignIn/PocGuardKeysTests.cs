using System.Buffers.Text;
using AgentSmith.Application.Services.Pocs.SignIn;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.SignIn;

/// <summary>2026-12-20-7534a: one POC_GUARD_KEY, two derived keys that cannot stand in for each other, and the exchange
/// password the guard (devserver/src/guard-keys.js) derives from the same text.</summary>
public sealed class PocGuardKeysTests
{
    private const string Key = "guard-key-for-tests";
    private readonly PocGuardKeys _keys = new();

    [Fact]
    public void PocGuardKeys_ExchangeAndViewer_Differ() =>
        _keys.Derive(Key, PocGuardKeys.ExchangeInfo).Should().NotEqual(_keys.Derive(Key, PocGuardKeys.ViewerInfo));

    [Fact]
    public void ExchangePassword_IsTheGuardsOwn() =>
        _keys.ExchangePassword(Key).Should().Be("BKzYPPmxpr-DrwC2s0ZA3L6R0XeBA4L88Y1UwOlIrbA");

    [Fact]
    public void IsExchangePassword_TheViewerKeyOrAnotherKey_IsNot()
    {
        _keys.IsExchangePassword(Key, _keys.ExchangePassword(Key)).Should().BeTrue();
        _keys.IsExchangePassword(Key, Base64Url.EncodeToString(_keys.Derive(Key, PocGuardKeys.ViewerInfo))).Should().BeFalse();
        _keys.IsExchangePassword(Key, _keys.ExchangePassword("another-key")).Should().BeFalse();
        _keys.IsExchangePassword(Key, null).Should().BeFalse();
    }

    [Fact]
    public void Mint_Is32RandomBytes()
    {
        var minted = _keys.Mint();
        Base64Url.DecodeFromChars(minted).Should().HaveCount(32);
        _keys.Mint().Should().NotBe(minted);
    }
}
