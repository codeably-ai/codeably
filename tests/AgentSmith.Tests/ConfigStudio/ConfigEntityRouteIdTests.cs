using System.Net;
using System.Net.Http.Json;
using AgentSmith.Application.Services.Admin;
using AgentSmith.Application.Services.Events;
using AgentSmith.Application.Services.RedisDisabled;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Extensions;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace AgentSmith.Tests.ConfigStudio;

/// <summary>
/// 2026-12-07-cadc: the studio's entity routes over real routing on a loopback port. An id holding slashes travels
/// encoded, as the dashboard sends it, and reaches the store decoded; a delete that names nothing answers 404.
/// </summary>
public sealed class ConfigEntityRouteIdTests
{
    private const string UrlId = "https://github.com/owner/name";
    private static readonly string EncodedPath = $"/api/config/repos/{Uri.EscapeDataString(UrlId)}";

    [Fact]
    public async Task ConfigStudioApi_IdHoldingSlashes_IsUpdatedThroughTheEncodedRoute()
    {
        var store = StoreHolding(new RepoEntity(UrlId, "name", "main"));
        await using var app = await StartAsync(store.Object);
        using var http = Client(app);

        var put = await http.PutAsJsonAsync(EncodedPath, new RepoEntity("ignored", "renamed", "main"));

        put.StatusCode.Should().Be(HttpStatusCode.OK);
        store.Verify(s => s.UpsertRepo(It.Is<RepoEntity>(r => r.Id == UrlId && r.Name == "renamed"),
            It.IsAny<ChangeAttribution>()), Times.Once);
    }

    [Fact]
    public async Task ConfigStudioApi_IdHoldingSlashes_IsDeletedThroughTheEncodedRoute()
    {
        var store = StoreHolding(new RepoEntity(UrlId, "name", "main"));
        await using var app = await StartAsync(store.Object);
        using var http = Client(app);

        var delete = await http.DeleteAsync(EncodedPath);

        delete.StatusCode.Should().Be(HttpStatusCode.NoContent);
        store.Verify(s => s.DeleteRepo(UrlId, It.IsAny<ChangeAttribution>()), Times.Once);
    }

    [Fact]
    public async Task ConfigStudioApi_DeleteUnknownId_AnswersNotFound()
    {
        var store = StoreHolding(new RepoEntity("other", "other", "main"));
        await using var app = await StartAsync(store.Object);
        using var http = Client(app);

        var delete = await http.DeleteAsync(EncodedPath);

        delete.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await delete.Content.ReadAsStringAsync()).Should().Contain("https://github.com/owner/name");
        store.Verify(s => s.DeleteRepo(It.IsAny<string>(), It.IsAny<ChangeAttribution>()), Times.Never);
    }

    private static Mock<IConfigStore> StoreHolding(params RepoEntity[] repos)
    {
        var store = new Mock<IConfigStore>();
        store.Setup(s => s.GetRepos()).Returns(repos);
        return store;
    }

    private static async Task<WebApplication> StartAsync(IConfigStore store)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ContentRootPath = AppContext.BaseDirectory,
            Args = [],
        });
        builder.Services.AddSingleton(store);
        builder.Services.AddSingleton<IConfigReloadSignal, NullConfigReloadSignal>();
        builder.Services.AddSingleton<ISystemEventPublisher, NoOpSystemEventPublisher>();
        builder.Services.AddSingleton<ConfigChangedSignal>();
        var app = builder.Build();
        app.Urls.Add("http://127.0.0.1:0");
        app.MapConfigEntityRoutes();
        await app.StartAsync();
        return app;
    }

    private static HttpClient Client(WebApplication app) => new()
    {
        BaseAddress = new Uri(app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!.Addresses.First()),
    };
}
