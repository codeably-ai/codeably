using System.Net.Sockets;
using AgentSmith.Contracts.Pocs;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Infrastructure.Services.Pocs;

/// <summary>2026-12-21-0b32: a plain TCP connect, nothing sent — the network policy probe of Check template.</summary>
public sealed class TcpPocServiceConnect(ILogger<TcpPocServiceConnect> logger) : IPocServiceConnect
{
    public async Task<PocServiceConnectAnswer> ConnectAsync(string host, int port, TimeSpan timeout, CancellationToken ct)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(timeout);
        using var client = new TcpClient();
        try
        {
            await client.ConnectAsync(host, port, limit.Token);
            return PocServiceConnectAnswer.Answered;
        }
        catch (SocketException ex) when (ex.SocketErrorCode is SocketError.HostNotFound or SocketError.NoData or SocketError.TryAgain)
        {
            logger.LogDebug(ex, "{Host} does not resolve from codeably's pod", host);
            return PocServiceConnectAnswer.NoDns;
        }
        catch (Exception ex) when (ex is SocketException or OperationCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogDebug(ex, "{Host}:{Port} took no connection from codeably's pod", host, port);
            return PocServiceConnectAnswer.Blocked;
        }
    }
}
