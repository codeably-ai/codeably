using AgentSmith.Contracts.Pocs;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Database;

/// <summary>2026-12-07-77d3b: a PoC's schema and login come from its key only, '-' mapped to '_'; anything outside
/// [a-z0-9_] never reaches SQL.</summary>
public sealed class PocDatabaseNamesTests
{
    [Fact]
    public void For_AKey_NamesSchemaAndLoginPocUnderscoreKey()
    {
        var names = PocDatabaseNames.For("42-todo-app");

        (names.Schema, names.Login).Should().Be(("poc_42_todo_app", "poc_42_todo_app"));
    }

    [Fact]
    public void PreviewFor_AKey_NamesItsOwnSchemaAndLogin() =>
        PocDatabaseNames.PreviewFor("42-todo-app").Should().Be(new PocDatabaseNames("poc_42_todo_app_preview", "poc_42_todo_app_preview"));

    [Theory]
    [InlineData("Todo")]
    [InlineData("todo_app")]
    [InlineData("todo;drop")]
    [InlineData("tödo")]
    [InlineData("")]
    public void For_AKeyOutsideTheAlphabet_IsRefused(string key) =>
        FluentActions.Invoking(() => PocDatabaseNames.For(key)).Should().Throw<ArgumentException>();

    [Theory]
    [InlineData("poc_a\"b")]
    [InlineData("POC_A")]
    [InlineData("poc-a")]
    [InlineData("1poc")]
    public void Constructor_ANameOutsideTheAlphabet_IsRefused(string name) =>
        FluentActions.Invoking(() => new PocDatabaseNames(name, "poc_a")).Should().Throw<ArgumentException>();
}
