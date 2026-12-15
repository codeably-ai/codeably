using AgentSmith.Application.Services.Secrets;
using FluentAssertions;

namespace AgentSmith.Tests.Secrets;

/// <summary>2026-12-14-666ce: the guard catches a listed shape, lets a reference by name pass, and its sentence names the
/// shape and the suggested name, never the value.</summary>
public sealed class MessageSecretGuardTests
{
    private readonly MessageSecretGuard _guard = new(new SecretShapeList());

    [Theory]
    [InlineData("use ${GITHUB_TOKEN} for the repo")]
    [InlineData("Server=db;Password=${DB_PASS};")]
    [InlineData("")]
    [InlineData(null)]
    public void Find_AReferenceByNameOrNothing_Passes(string? text) => _guard.Find(text).Should().BeNull();

    [Fact]
    public void Refusal_NamesTheShapeAndTheName_NeverTheValue()
    {
        const string value = "Hunter2Hunter2";

        var sentence = _guard.Refusal($"Server=db;Password={value};");

        sentence.Should().Contain("a password").And.Contain("${DB_PASSWORD}").And.NotContain(value);
    }

    // Every quantifier is bounded, so a long paste of near starts is scanned through rather than backtracked into.
    [Fact]
    public void Find_ALongPasteOfNearStarts_IsNoMatch()
    {
        var text = new string('a', 200_000) + string.Concat(Enumerable.Repeat("eyJ", 50_000))
            + string.Concat(Enumerable.Repeat("sk-", 50_000)) + string.Concat(Enumerable.Repeat("x://", 30_000));
        _guard.Find(text).Should().BeNull();
    }

    [Fact]
    public void Find_SpansOnlyTheValue_WhereTheShapeNamesAGroup()
    {
        const string text = "Server=db;Password=Hunter2Hunter2;";

        var match = _guard.Find(text)!;

        text.Substring(match.Index, match.Length).Should().Be("Hunter2Hunter2");
    }
}
