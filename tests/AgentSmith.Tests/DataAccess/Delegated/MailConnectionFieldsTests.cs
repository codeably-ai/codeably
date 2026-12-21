using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Infrastructure.Core.Services.Configuration.Studio;
using AgentSmith.Domain.Exceptions;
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

    [Fact]
    public void MailConnectionFields_TechnicalWithoutMailbox_Refused() =>
        FluentActions.Invoking(() => Map(Technical() with { Mailbox = " " }))
            .Should().Throw<ConfigurationException>().WithMessage("*mcp_servers.mailbox.mailbox*");

    [Fact]
    public void MailConnectionFields_TechnicalWithoutProbe_Refused() =>
        FluentActions.Invoking(() => Map(Technical() with { ProbeMailbox = null }))
            .Should().Throw<ConfigurationException>().WithMessage("*mcp_servers.mailbox.probe_mailbox*");

    [Fact]
    public void MailConnectionFields_TechnicalProbeIsTheMailbox_Refused() =>
        FluentActions.Invoking(() => Map(Technical() with { ProbeMailbox = "SHARED@example.test" }))
            .Should().Throw<ConfigurationException>().WithMessage("*probe_mailbox*");

    [Fact]
    public void MailConnectionFields_Technical_RoundTripsTheProbe_AndDelegatedKeepsNone()
    {
        Map(Technical()).ProbeMailbox.Should().Be("ceo@example.test");
        Map(DelegatedRig.MailConnection() with { ProbeMailbox = "ceo@example.test" }).ProbeMailbox.Should().BeNull();
    }

    private static McpServerEntity Technical() =>
        DelegatedRig.MailConnection() with { Mode = ConnectionModes.Technical, ClientId = "mail-reader", ProbeMailbox = " ceo@example.test " };

    private static McpServerEntity Map(McpServerEntity entity) =>
        McpServerEntityMapping.ToEntity(entity.Id, McpServerEntityMapping.Apply(entity, null,
            new ConfigCatalog() with { Secrets = [new SecretEntity("SHOP_DB"), new SecretEntity(DelegatedRig.ClientSecretName)] }));
}
