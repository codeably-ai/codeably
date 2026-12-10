using AgentSmith.Cli.Commands;
using FluentAssertions;

namespace AgentSmith.Tests.Scans.Probes;

/// <summary>2026-12-10-0e50c: --persona-token name=env:VAR or name=token adds a persona by its token.</summary>
public sealed class PersonaTokenOptionTests
{
    [Fact]
    public void Parse_TheEnvAndTheLiteralForm_BothNameAPersona()
    {
        var (tokens, problem) = PersonaTokenOption.Parse(["admin=env:ADMIN_TOKEN", "user1=abc"],
            name => name == "ADMIN_TOKEN" ? "from-env" : null);

        problem.Should().BeNull();
        tokens.Should().BeEquivalentTo(new Dictionary<string, string> { ["admin"] = "from-env", ["user1"] = "abc" });
    }

    [Fact]
    public void Parse_AnUnsetVariableOrAValueWithoutName_IsAProblemThatShowsNoToken()
    {
        PersonaTokenOption.Parse(["admin=env:MISSING"], _ => null).Problem.Should().Contain("MISSING is not set");
        var (_, problem) = PersonaTokenOption.Parse(["=secret-token"], _ => null);
        problem.Should().Contain("name=env:VARIABLE").And.NotContain("secret-token");
    }
}
