using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Services;
using FluentAssertions;

namespace AgentSmith.Tests.ConnectionCatalog;

/// <summary>2026-12-20-7534b: only a connection's owner, or a holder of connections.write, adds it to a PoC or a project.</summary>
public sealed class ConnectionOwnerRuleTests
{
    private static readonly IReadOnlyList<McpServerEntity> Catalog =
    [
        new("mine", "", null, null, Owner: new ConnectionOwner("ann-sub", "Ann")),
        new("theirs", "", null, null, Owner: new ConnectionOwner("bob-sub", "Bob")),
        new("nobodys", "", null, null),
    ];

    [Fact]
    public void Refusal_AddingAnotherOwnersOrAnOwnerlessConnection_NamesThem()
    {
        var refusal = ConnectionOwnerRule.Refusal(Catalog, "ann-sub", false, [], ["Mine", "theirs", "nobodys"]);

        refusal.Should().Contain("'theirs'").And.Contain("'nobodys'").And.NotContain("'Mine'").And.Contain("connections.write");
    }

    [Fact]
    public void Refusal_KeepingOrRemovingAnotherOwnersConnection_NeedsNoOwner() =>
        ConnectionOwnerRule.Refusal(Catalog, "ann-sub", false, ["theirs", "nobodys"], ["THEIRS"]).Should().BeNull();

    [Fact]
    public void Refusal_ConnectionsWrite_AddsAny() =>
        ConnectionOwnerRule.Refusal(Catalog, "ann-sub", true, [], ["theirs", "nobodys"]).Should().BeNull();
}
