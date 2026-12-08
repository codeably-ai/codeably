using AgentSmith.Cli.Commands;
using FluentAssertions;

namespace AgentSmith.Tests.Cli.Commands;

public sealed class CliRootCommandTests
{
    [Fact]
    public void CliRoot_HasNoAutonomousVerb()
    {
        var verbs = CliRootCommand.Create().Subcommands.Select(c => c.Name).ToList();

        verbs.Should().NotContain("autonomous",
            "the autonomous preset was removed, and a verb that can only fail misleads in --help");
        verbs.Should().Contain("code");
    }

    // 2026-12-06-d153f: the CLI keeps explicit commands; a terminal conversation is an MCP client.
    [Fact]
    public void CliRootCommand_HasNoRunCommand()
    {
        var verbs = CliRootCommand.Create().Subcommands.Select(c => c.Name).ToList();

        verbs.Should().NotContain("run", "free text from a terminal goes through an MCP client, not a hidden CLI verb");
        verbs.Should().Contain("code");
    }
}
