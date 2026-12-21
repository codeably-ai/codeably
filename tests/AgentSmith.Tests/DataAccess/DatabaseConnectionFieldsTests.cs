using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Domain.Exceptions;
using AgentSmith.Infrastructure.Core.Services.Configuration.Studio;
using FluentAssertions;

namespace AgentSmith.Tests.DataAccess;

/// <summary>2026-12-20-7534c: a database connection's fields through the studio — provider and secret required, a masked
/// column must be a slice column, a table listed once; the data_layer block's bounds must be positive.</summary>
public sealed class DatabaseConnectionFieldsTests
{
    [Fact]
    public void DataLayerConfig_Defaults_AreValid_AndAZeroNamesItsKey()
    {
        new DataLayerConfig().Problems().Should().BeEmpty();
        new DataLayerConfig { AgentRowLimit = 200, AppMaxRows = 1000, QueryTimeoutSeconds = 30 }.Should().BeEquivalentTo(new DataLayerConfig());
        new DataLayerConfig { AgentRowLimit = 0 }.Problems().Should().ContainSingle().Which.Should().Contain("data_layer.agent_row_limit");
    }

    [Fact]
    public void Apply_UnknownProvider_IsRefused_NoneIsKept()
    {
        FluentActions.Invoking(() => Map(DataLayerDoubles.Shop() with { Provider = "oracle" })).Should().Throw<ConfigurationException>().WithMessage("*oracle*");
        Map(DataLayerDoubles.Shop() with { Provider = null }).Provider.Should().BeNull("a database stored before 7534c names none and is read by nothing");
    }

    [Fact]
    public void Apply_MaskedColumnOutsideTable_IsRefused()
    {
        var entity = DataLayerDoubles.Shop() with { Slice = [new ConnectionSliceTable("orders", ["id"], ["email"])] };

        FluentActions.Invoking(() => Map(entity)).Should().Throw<ConfigurationException>().WithMessage("*orders.email*");
    }

    [Fact]
    public void Apply_RoundTrips_Slice_Provider_AndLimit()
    {
        var entity = DataLayerDoubles.Shop() with { AgentRowLimit = 25 };

        var back = Map(entity);

        back.Provider.Should().Be("postgres");
        back.AgentRowLimit.Should().Be(25);
        back.Slice.Should().ContainSingle().Which.Masked.Should().Equal("email");
    }

    private static McpServerEntity Map(McpServerEntity entity) =>
        McpServerEntityMapping.ToEntity(entity.Id, McpServerEntityMapping.Apply(entity, null, new ConfigCatalog() with { Secrets = [new SecretEntity("SHOP_DB")] }));
}
