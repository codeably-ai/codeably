using System.Text.RegularExpressions;
using AgentSmith.Application.Services.Secrets;
using FluentAssertions;

namespace AgentSmith.Tests.Secrets;

/// <summary>2026-12-14-666ce: the one shape list proves itself in .NET — every example is caught as its own shape, no near
/// miss is caught at all, and every pattern stays in the dialect JavaScript reads alike (vitest runs the same file).</summary>
public sealed class SecretShapesTests
{
    private static readonly IReadOnlyList<SecretShape> Shapes = new SecretShapeList().Shapes;
    private readonly MessageSecretGuard _guard = new(new SecretShapeList());

    public static TheoryData<string, string> Examples()
    {
        var data = new TheoryData<string, string>();
        foreach (var shape in Shapes)
            foreach (var example in shape.Examples) data.Add(shape.Id, example);
        return data;
    }

    public static TheoryData<string> NearMisses()
    {
        var data = new TheoryData<string>();
        foreach (var nearMiss in Shapes.SelectMany(shape => shape.NearMisses)) data.Add(nearMiss);
        return data;
    }

    [Theory]
    [MemberData(nameof(Examples))]
    public void EveryExample_IsCaughtAsItsOwnShape(string id, string example) =>
        _guard.Find(example)!.Shape.Id.Should().Be(id);

    [Theory]
    [MemberData(nameof(NearMisses))]
    public void NoNearMiss_IsCaught(string nearMiss) => _guard.Find(nearMiss).Should().BeNull();

    [Fact]
    public void EveryShape_HasExamplesNearMissesAndAName()
    {
        Shapes.Should().NotBeEmpty();
        Shapes.Select(s => s.Id).Should().OnlyHaveUniqueItems();
        foreach (var shape in Shapes)
        {
            shape.Examples.Should().NotBeEmpty(shape.Id);
            shape.NearMisses.Should().NotBeEmpty(shape.Id);
            shape.SuggestedName.Should().MatchRegex("^[A-Z][A-Z0-9_]*$", shape.Id);
            new Regex(shape.Pattern).GetGroupNumbers().Should().Contain(shape.ValueGroup, shape.Id);
        }
    }

    [Fact]
    public void EveryPattern_StaysInTheSharedDialect()
    {
        // Lookbehind, inline flags, named groups, possessive quantifiers and .NET-only anchors read differently or not at all in JS.
        var outside = new Regex(@"\(\?<[=!]|\(\?[imnsx-]+[):]|\(\?<[A-Za-z]|\(\?P?'|[*+?}]\+|\\[AzZG]");
        Shapes.Where(s => outside.IsMatch(s.Pattern)).Select(s => s.Id).Should().BeEmpty();
    }
}
