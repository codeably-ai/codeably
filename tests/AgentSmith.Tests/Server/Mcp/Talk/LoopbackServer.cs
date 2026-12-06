using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;

namespace AgentSmith.Tests.Server.Mcp.Talk;

/// <summary>2026-12-06-9801c: a server that listens on loopback and serves nothing — where a tool's route invoker calls.</summary>
internal sealed class LoopbackServer : IServer
{
    public IFeatureCollection Features { get; } = Listening();

    public Task StartAsync<TContext>(IHttpApplication<TContext> application, CancellationToken cancellationToken)
        where TContext : notnull => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public void Dispose()
    {
    }

    private static FeatureCollection Listening()
    {
        var feature = new ServerAddressesFeature();
        feature.Addresses.Add("http://127.0.0.1:5000");
        var features = new FeatureCollection();
        features.Set<IServerAddressesFeature>(feature);
        return features;
    }
}
