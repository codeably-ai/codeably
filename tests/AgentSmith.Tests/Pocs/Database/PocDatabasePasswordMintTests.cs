using AgentSmith.Application.Services.Pocs.Database;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Database;

/// <summary>2026-12-07-77d3b: a minted password is 32 letters and digits holding each class, and never the same twice.</summary>
public sealed class PocDatabasePasswordMintTests
{
    [Fact]
    public void Mint_EveryTime_Is32LettersAndDigitsOfEachClass_AndNew()
    {
        var mint = new PocDatabasePasswordMint();

        var passwords = Enumerable.Range(0, 50).Select(_ => mint.Mint()).ToList();

        passwords.Should().OnlyContain(p => p.Length == 32 && p.All(char.IsAsciiLetterOrDigit)
            && p.Any(char.IsAsciiLetterLower) && p.Any(char.IsAsciiLetterUpper) && p.Any(char.IsAsciiDigit));
        passwords.Distinct().Should().HaveCount(50);
    }
}
