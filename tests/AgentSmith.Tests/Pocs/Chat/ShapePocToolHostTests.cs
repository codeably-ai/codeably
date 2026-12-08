using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Chat;
using AgentSmith.Application.Services.Pocs.TemplateApp;
using AgentSmith.Application.Services.Tools;
using AgentSmith.Contracts.Pocs;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.Pocs.Chat;

/// <summary>2026-12-07-77d3f: shape_poc — its words checked before the server is asked, a refusal said as an error, a
/// created PoC bound to the turn and seeded, a later shape answered as the server words it.</summary>
public sealed class ShapePocToolHostTests
{
    private readonly Mock<IPocShaper> _shaper = new();
    private readonly PocBuildTurn _turn = new("conv-1", "ann-person", null);
    private PocShapeOrder? _order;

    public ShapePocToolHostTests() =>
        _shaper.Setup(s => s.ShapeAsync(It.IsAny<PocShapeOrder>(), It.IsAny<CancellationToken>()))
            .Callback<PocShapeOrder, CancellationToken>((order, _) => _order = order)
            .ReturnsAsync(new PocShapeAnswer(42, true, "'Shop' is created as a draft."));

    [Theory]
    [InlineData("cloud", "none", "plain", "data takes")]
    [InlineData("database", "sso", "plain", "sign_in takes")]
    [InlineData("database", "none", "dark", "look takes")]
    public async Task ShapePoc_AWordOutsideItsChoices_IsRefused_AndAsksNobody(string data, string signIn, string look, string said)
    {
        (await Host().ShapePoc("Shop", "shop", data, signIn, look)).Should().StartWith("Error:").And.Contain(said);
        _shaper.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ShapePoc_TheAnswers_ReachTheServerAsItsOrder()
    {
        await Host().ShapePoc("Shop", "shop", "browser", "company", "installation");

        _order.Should().Be(new PocShapeOrder("conv-1", "Shop", "shop", PocDatabaseKinds.None, true, PocShapeChoices.InstallationLook, null));
    }

    [Fact]
    public async Task ShapePoc_Created_BindsThePocToTheTurn_AndSeedsIt()
    {
        var said = await Host().ShapePoc("Shop", "shop", "database", "none", "plain");

        _turn.PocId.Should().Be(42);
        said.Should().Contain("created as a draft").And.Contain("cannot be read back", "the seed reads the PoC first");
    }

    [Fact]
    public async Task ShapePoc_ARefusal_IsAnError_AndBindsNothing()
    {
        _shaper.Setup(s => s.ShapeAsync(It.IsAny<PocShapeOrder>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(PocShapeAnswer.Refused("the address 'shop' is taken on main"));

        (await Host().ShapePoc("Shop", "shop", "database", "none", "plain")).Should().Be("Error: the address 'shop' is taken on main");
        _turn.PocId.Should().BeNull();
    }

    [Fact]
    public async Task ShapePoc_ALaterShape_IsAnsweredAsTheServerWordsIt_WithoutASeed()
    {
        _shaper.Setup(s => s.ShapeAsync(It.IsAny<PocShapeOrder>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PocShapeAnswer(42, false, "'Shop' keeps its data in none."));

        (await Host().ShapePoc("Shop", "shop", "browser", "none", "plain")).Should().Be("'Shop' keeps its data in none.");
    }

    private ShapePocToolHost Host()
    {
        var previews = Mock.Of<IPocPreviewStore>();
        var seed = new PocBuildSeed(new PocTemplateAppFiles(), new PocsConfigSource(), null!, null!, previews, Mock.Of<IPocPreviewWakes>());
        return new ShapePocToolHost(_turn, _shaper.Object, seed);
    }
}
