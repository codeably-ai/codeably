using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Infrastructure.Core.Services.Configuration.Studio;
using FluentAssertions;

namespace AgentSmith.Tests.DataAccess.Delegated;

/// <summary>2026-12-20-7534d: a mail connection through the studio — its client id, mailbox and folders round-trip, its
/// folders read back as its slice (none: Inbox), and any other type holds none of them.</summary>
public sealed class MailConnectionFieldsTests
{
    [Fact]
    public void Apply_RoundTrips_ClientMailboxAndFolders_AsTheSlice()
    {
        var back = Map(DelegatedRig.MailConnection() with { Folders = ["Inbox", " Support ", "inbox"] });

        (back.ClientId, back.Mailbox).Should().Be(("client-1", "shared@example.test"));
        back.Folders.Should().Equal("Inbox", "Support");
        back.Slice!.Select(t => t.Name).Should().Equal("Inbox", "Support");
        back.Slice![0].Columns.Should().Equal(MailForm.Listed);
    }

    [Fact]
    public void Apply_NoFolders_ReadsInbox()
    {
        Map(DelegatedRig.MailConnection() with { Folders = [] }).Folders.Should().Equal(MailForm.DefaultFolder);
    }

    [Fact]
    public void Apply_OtherType_HoldsNoMailFields()
    {
        var back = Map(DataLayerDoubles.Shop() with { ClientId = "client-1", Mailbox = "x@example.test", Folders = ["Inbox"] });

        (back.ClientId, back.Mailbox, back.Folders).Should().Be(((string?)null, (string?)null, (IReadOnlyList<string>?)null));
    }

    private static McpServerEntity Map(McpServerEntity entity) =>
        McpServerEntityMapping.ToEntity(entity.Id, McpServerEntityMapping.Apply(entity, null,
            new ConfigCatalog() with { Secrets = [new SecretEntity("SHOP_DB"), new SecretEntity(DelegatedRig.ClientSecretName)] }));
}
