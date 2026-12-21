using AgentSmith.Application.Services.Pocs.SignIn;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.Pocs.SignIn;

/// <summary>2026-12-20-7534a: the viewer token codeably reads is the one the guard signs (guard.test.js pins the same
/// string); a token for another purpose, key or time reads as nobody.</summary>
public sealed class PocViewerTokensTests
{
    private const string Vector =
        "v1.eyJwb2MiOjcsInN1YiI6InN1Yi0xIiwibmFtZSI6IkFkYSIsImV4cCI6MTgwMDAwMDA2MH0.WVtLcUC7hv-CmA8xxxO6MwGfcusL2dhpuj37s4Gf14I";

    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
    private readonly PocViewerTokens _tokens = new(NullLogger<PocViewerTokens>.Instance);
    private readonly byte[] _viewerKey = new PocGuardKeys().Derive("guard-key-for-tests", PocGuardKeys.ViewerInfo);

    [Fact]
    public void Sign_TheGuardsClaims_IsTheGuardsToken() =>
        _tokens.Sign(_viewerKey, new PocViewerClaims(7, "sub-1", "Ada", 1_800_000_060)).Should().Be(Vector);

    [Fact]
    public void Read_TheGuardsToken_NamesThePocAndThePerson() =>
        _tokens.Read(_viewerKey, Vector, Now).Should().Be(new PocViewerClaims(7, "sub-1", "Ada", 1_800_000_060));

    [Fact]
    public void Read_ExpiredOtherKeyOtherPurposeOrTampered_IsNobody()
    {
        _tokens.Read(_viewerKey, Vector, Now.AddSeconds(61)).Should().BeNull();
        _tokens.Read(new PocGuardKeys().Derive("other", PocGuardKeys.ViewerInfo), Vector, Now).Should().BeNull();
        _tokens.Read(_viewerKey, Vector, Now, PocViewerTokens.MakerPurpose).Should().BeNull();
        _tokens.Read(_viewerKey, Vector.Replace("eyJwb2MiOjcs", "eyJwb2MiOjgs", StringComparison.Ordinal), Now).Should().BeNull();
        _tokens.Read(_viewerKey, null, Now).Should().BeNull();
    }
}
