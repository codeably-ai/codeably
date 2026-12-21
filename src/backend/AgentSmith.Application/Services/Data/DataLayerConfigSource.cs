using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Application.Services.Data;

/// <summary>2026-12-20-7534c: the data_layer block as it stands at the read, so a settings edit applies to the next read;
/// the defaults where there is no configuration to read.</summary>
public sealed class DataLayerConfigSource(IConfigurationLoader? loader = null, ServerContext? server = null)
{
    public DataLayerConfig Current() =>
        loader is not null && server is not null ? loader.LoadConfig(server.ConfigPath).DataLayer : new DataLayerConfig();
}
