using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Services;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Client;

namespace AgentSmith.Infrastructure.Services.Connections;

/// <summary>
/// 2026-12-20-7534g: an MCP connection over HTTP through ModelContextProtocol.Core — its url, its transport (auto,
/// sse, streamable_http) and, when it names an auth secret, a bearer resolved at the moment of use. A server that cannot
/// be reached, or refuses, throws <see cref="DataSourceException"/> naming the connection and the error's kind, never the
/// secret or its address's query.
/// 2026-12-21-428a: a connection naming an auth_header sends the secret raw under that name instead; a name
/// <see cref="ConnectionAuthHeader"/> refuses is refused here too, because an entry from YAML never met the studio.
/// </summary>
public sealed class McpConnectionClient(ISecretValues secrets, ILoggerFactory loggers) : IMcpConnections
{
    public async Task<IMcpConnectionSession> OpenAsync(McpServerEntity connection, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(connection);
        if (!Uri.TryCreate(connection.Url, UriKind.Absolute, out var endpoint))
            throw new DataSourceException($"Connection '{connection.Id}' names no address (mcp_servers.{connection.Id}.url).");
        if (ConnectionAuthHeader.Refusal(connection.Id, connection.AuthHeader) is { } refusal)
            throw new DataSourceException(refusal);
        try
        {
            var transport = new HttpClientTransport(Options(connection, endpoint), loggers);
            return new McpConnectionSession(connection.Id, await McpClient.CreateAsync(transport, null, loggers, ct));
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            throw new DataSourceException($"Connection '{connection.Id}' did not answer ({ex.GetType().Name}).", ex);
        }
    }

    private HttpClientTransportOptions Options(McpServerEntity connection, Uri endpoint)
    {
        var options = new HttpClientTransportOptions { Endpoint = endpoint, Name = connection.Id, TransportMode = Mode(connection.Transport) };
        if (!string.IsNullOrWhiteSpace(connection.AuthSecret) && secrets.Resolve(connection.AuthSecret) is { } token)
            options.AdditionalHeaders = ConnectionAuthHeader.Read(connection.AuthHeader) is { } header
                ? new Dictionary<string, string> { [header] = token }
                : new Dictionary<string, string> { [ConnectionAuthHeader.Default] = $"Bearer {token}" };
        return options;
    }

    private static HttpTransportMode Mode(string? transport) => ConnectionTransports.Read(transport) switch
    {
        ConnectionTransports.Sse => HttpTransportMode.Sse,
        ConnectionTransports.StreamableHttp => HttpTransportMode.StreamableHttp,
        _ => HttpTransportMode.AutoDetect,
    };
}
