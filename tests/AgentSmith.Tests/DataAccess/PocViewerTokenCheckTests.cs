using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Application.Services.Pocs.SignIn;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Pocs;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Moq;

namespace AgentSmith.Tests.DataAccess;

/// <summary>2026-12-20-7534c: an app's data call counts only under a viewer token one of the claimed PoC's own keys signed
/// — its POC_GUARD_KEY, or its preview's POC_VIEW_KEY — that names that PoC and has not expired.</summary>
public sealed class PocViewerTokenCheckTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);
    private readonly PocGuardKeys _keys = new();
    private readonly PocViewerTokens _tokens = new(NullLogger<PocViewerTokens>.Instance);
    private readonly Mock<IPocVariableValues> _values = new();

    private PocViewerTokenCheck Check() => new(_values.Object, _keys, _tokens, new FakeTimeProvider(Now));

    private void Holds(long poc, string? guard, string? view)
    {
        _values.Setup(v => v.ReadGuardAsync(poc, It.IsAny<CancellationToken>())).ReturnsAsync(Values(PocGuardNames.GuardKey, guard));
        _values.Setup(v => v.ReadPreviewAsync(poc, It.IsAny<CancellationToken>())).ReturnsAsync(Values(PocPreviewSecretNames.ViewKey, view));
    }

    private string Token(string secret, long poc, long expires) =>
        _tokens.Sign(_keys.Derive(secret, PocGuardKeys.ViewerInfo), new PocViewerClaims(poc, "ann-person", "Ann", expires));

    private static PocVariableValues Values(string name, string? value) => value is null ? PocVariableValues.None
        : new(new Dictionary<string, SecretInput> { [name] = new(value) }, new Dictionary<string, string>());

    [Fact]
    public async Task Verify_GuardSignedToken_NamesThePerson()
    {
        Holds(7, "guard-7", null);

        var claims = await Check().VerifyAsync(Token("guard-7", 7, Now.ToUnixTimeSeconds() + 60), default);

        claims.Should().Be(new PocViewerClaims(7, "ann-person", "Ann", Now.ToUnixTimeSeconds() + 60));
    }

    [Fact]
    public async Task Verify_PreviewSignedToken_NamesTheMaker()
    {
        Holds(7, "guard-7", "view-7");

        (await Check().VerifyAsync(Token("view-7", 7, Now.ToUnixTimeSeconds() + 60), default))!.Principal.Should().Be("ann-person");
    }

    [Fact]
    public async Task Verify_AnotherPocsKey_ClaimingThisPoc_ProvesNothing()
    {
        Holds(7, "guard-7", "view-7");
        Holds(8, "guard-8", "view-8");

        (await Check().VerifyAsync(Token("guard-8", 7, Now.ToUnixTimeSeconds() + 60), default)).Should().BeNull();
        (await Check().VerifyAsync(Token("view-8", 7, Now.ToUnixTimeSeconds() + 60), default)).Should().BeNull();
    }

    [Fact]
    public async Task Verify_ExpiredOrAlteredOrMissing_ProvesNothing()
    {
        Holds(7, "guard-7", null);
        var valid = Token("guard-7", 7, Now.ToUnixTimeSeconds() + 60);
        var altered = valid[..^2] + (valid[^2] == 'A' ? "BB" : "AA");

        (await Check().VerifyAsync(Token("guard-7", 7, Now.ToUnixTimeSeconds() - 1), default)).Should().BeNull();
        (await Check().VerifyAsync(altered, default)).Should().BeNull();
        (await Check().VerifyAsync(null, default)).Should().BeNull();
        (await Check().VerifyAsync("v1.e30.x", default)).Should().BeNull();
    }

    [Fact]
    public async Task Verify_PocWithoutKeys_ProvesNothing()
    {
        Holds(7, null, null);

        (await Check().VerifyAsync(Token("guard-7", 7, Now.ToUnixTimeSeconds() + 60), default)).Should().BeNull();
    }
}
