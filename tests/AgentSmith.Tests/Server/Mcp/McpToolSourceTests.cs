using AgentSmith.Server.Mcp;
using FluentAssertions;

namespace AgentSmith.Tests.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2g: a tool's text is a constant of its catalog. A definition takes nothing it could read a text from —
/// no configuration, store, skill or prompt resource — so nothing at runtime changes what a client is offered and the
/// pin file holds what every installation serves.
/// </summary>
public sealed class McpToolSourceTests
{
    private static readonly Type[] Definitions =
    [
        .. typeof(IMcpToolDefinition).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IMcpToolDefinition).IsAssignableFrom(t)),
    ];

    [Fact]
    public void McpToolDescriptions_AreCatalogConstants()
    {
        Definitions.Should().HaveCount(Composed().Count(),
            "every tool definition is registered in one catalog");
        Definitions.Where(t => t.GetConstructors().Any(c => c.GetParameters().Length > 0))
            .Select(t => t.Name)
            .Should().BeEmpty("a definition that takes a service could read its text from configuration, a store or a skill");
        Definitions.SelectMany(t => t.GetFields(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance
                | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
            .Where(f => !f.IsLiteral && !f.IsInitOnly).Select(f => $"{f.DeclaringType!.Name}.{f.Name}")
            .Should().BeEmpty("a writable field could be set at runtime and change what a client is offered");

        var composed = Composed().ToDictionary(t => t.Name);
        foreach (var tool in Definitions.Select(t => ((IMcpToolDefinition)Activator.CreateInstance(t)!).Tool))
            composed[tool.Name].Should().BeEquivalentTo(tool, $"{tool.Name} is the same text wherever it is built");
    }

    [Fact]
    public void McpToolSchema_OffersTheCatalogDescriptionUnchanged()
    {
        var schema = new McpToolSchema();

        foreach (var tool in Composed())
            schema.Describe(tool).Description.Should().Be(tool.Description);
    }

    // 2026-12-06-9801c: the work-it-out catalog's talk is a constant too; its caller is a handler, not a definition.
    private static IEnumerable<McpTool> Composed() =>
        OperatorCatalog.Composed().Tools.Concat(AdminCatalog.Composed().Tools).Concat(WorkItOutCatalog.Composed().Tools);
}
