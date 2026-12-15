using AgentSmith.Application.Services.Browser;
using AgentSmith.Server.A2a;
using AgentSmith.Server.Extensions;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Tests.Server.A2a;

/// <summary>2026-12-15-4d80c: the client push POSTs go out on, as AddA2aHost registers it — it dials through the address
/// guard, through no proxy and following no redirect, so a POST to a loopback address is refused, the guard saying why.</summary>
public sealed class A2aPushClientWiringTests
{
    [Fact]
    public void ThePushClient_DialsThroughTheGuard_WithoutProxyOrRedirect()
    {
        var handler = Primary(Services().GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(A2aPushPoster.ClientName));

        handler.ConnectCallback.Should().NotBeNull();
        handler.UseProxy.Should().BeFalse();
        handler.AllowAutoRedirect.Should().BeFalse();
    }

    [Fact]
    public async Task APostToALoopbackAddress_IsRefusedBeforeItConnects()
    {
        using var client = Services().GetRequiredService<IHttpClientFactory>().CreateClient(A2aPushPoster.ClientName);

        var post = () => client.PostAsync("https://127.0.0.1/hook", new StringContent("{}"));

        var refused = await post.Should().ThrowAsync<HttpRequestException>();
        Refusal(refused.Which).Should().StartWith("refused:").And.Contain("'127.0.0.1' is not a public address");
    }

    private static ServiceProvider Services() => new ServiceCollection().AddLogging()
        .AddSingleton<IHostAddressResolver, DnsHostAddressResolver>().AddSingleton<PublicAddressRule>()
        .AddA2aHost().BuildServiceProvider();

    // The guard's own message, however deep the handler wraps it.
    private static string Refusal(Exception failed)
    {
        for (Exception? at = failed; at is not null; at = at.InnerException)
            if (at.Message.StartsWith("refused:", StringComparison.Ordinal)) return at.Message;
        return failed.Message;
    }

    private static SocketsHttpHandler Primary(HttpMessageHandler handler)
    {
        while (handler is DelegatingHandler delegating) handler = delegating.InnerHandler!;
        return handler.Should().BeOfType<SocketsHttpHandler>().Subject;
    }
}
