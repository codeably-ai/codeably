using AgentSmith.Contracts.Pocs;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Database;

/// <summary>2026-12-07-77d3b: a PoC's schema and login come from its id, never its name (a PoC named 'foo-preview' would
/// take foo's preview schema); anything outside [a-z0-9_] never reaches SQL.</summary>
public sealed class PocDatabaseNamesTests
{
    [Fact]
    public void For_AnId_NamesSchemaAndLoginPocUnderscoreTheIdPaddedToSixDigits()
    {
        var names = PocDatabaseNames.For(42);

        (names.Schema, names.Login).Should().Be(("poc_000042", "poc_000042"));
    }

    [Fact]
    public void PreviewFor_AnId_NamesItsOwnSchemaAndLogin() =>
        PocDatabaseNames.PreviewFor(42).Should().Be(new PocDatabaseNames("poc_000042_preview", "poc_000042_preview"));

    [Fact]
    public void NoPocsNames_MeetAnotherPocsPreviewNames()
    {
        var names = Enumerable.Range(1, 2000).SelectMany(id => new[] { PocDatabaseNames.For(id).Schema, PocDatabaseNames.PreviewFor(id).Schema });

        names.Should().OnlyHaveUniqueItems();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void For_AnIdThatIsNoPocs_IsRefused(long id) =>
        FluentActions.Invoking(() => PocDatabaseNames.For(id)).Should().Throw<ArgumentException>();

    [Theory]
    [InlineData("poc_a\"b")]
    [InlineData("POC_A")]
    [InlineData("poc-a")]
    [InlineData("1poc")]
    public void Constructor_ANameOutsideTheAlphabet_IsRefused(string name) =>
        FluentActions.Invoking(() => new PocDatabaseNames(name, "poc_a")).Should().Throw<ArgumentException>();
}
