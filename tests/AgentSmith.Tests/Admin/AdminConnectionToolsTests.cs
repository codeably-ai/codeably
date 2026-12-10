using System.Collections.Concurrent;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Services;
using AgentSmith.Server.Services.Admin.Read;
using AgentSmith.Server.Services.Config;
using AgentSmith.Tests.TestHelpers;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.Admin;

/// <summary>
/// 2026-12-09-44e4a: the admin assistant reads every configured connection's discovered repos by name — none, one or
/// several connections, a failed discovery beside a good one, a dropped connection, and the read limit.
/// </summary>
public sealed class AdminConnectionToolsTests
{
    private static readonly DateTimeOffset T = new(2026, 12, 9, 8, 0, 0, TimeSpan.Zero);
    private readonly ConcurrentDictionary<string, ConnectionDiscoveryStatus> _recorded = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<ConnectionEntity> _connections = [];
    private readonly Dictionary<string, ResolvedConnection> _loaded = new(StringComparer.OrdinalIgnoreCase);
    private Func<ResolvedConnection, CancellationToken, Task> _refresh = (_, _) => Task.CompletedTask;

    [Fact]
    public async Task ReadConnectionRepos_NoConnection_SaysNoneIsConfigured()
    {
        var answer = await Tools().ReadConnectionRepos("bill");

        answer.Should().Be("No connection is configured, so there are no discovered repositories.");
    }

    [Fact]
    public async Task ReadConnectionRepos_TwoConnections_ListsTheMatchesOfEachCaseInsensitively()
    {
        Connection("ado", Discovered("Acme.Billing.Server", "Acme.Shop.Api", "billing-web"));
        Connection("gl", Discovered("shared/BILLING-docs", "shared/templates"));

        var answer = await Tools().ReadConnectionRepos("bill");

        answer.Should().Contain("\"connection\":\"ado\"").And.Contain("\"connection\":\"gl\"")
            .And.Contain("Acme.Billing.Server").And.Contain("billing-web")
            .And.Contain("shared/BILLING-docs")
            .And.NotContain("Shop").And.NotContain("shared/templates");
        answer.Should().Contain("\"repoCount\":3").And.Contain("\"matching\":2");
    }

    [Fact]
    public async Task ReadConnectionRepos_OneFailedOneGood_CarriesTheErrorAndTheRepos()
    {
        Connection("gl", new ConnectionDiscoveryStatus(null, [], T, "An error occurred while sending the request."));
        Connection("ado", Discovered("Acme.Billing.Server"));

        var answer = await Tools().ReadConnectionRepos();

        answer.Should().Contain("An error occurred while sending the request.").And.Contain("Acme.Billing.Server");
    }

    [Fact]
    public async Task ReadConnectionRepos_MoreMatchesThanTheLimit_CutsByCountAndSaysSo()
    {
        Connection("ado", Discovered("a1", "a2", "a3", "a4"));

        var answer = await Tools(limit: 2).ReadConnectionRepos("a");

        answer.Should().Contain("\"a1\"").And.Contain("\"a2\"").And.NotContain("\"a3\"")
            .And.Contain("\"matching\":4").And.Contain("showing 2 of 4");
    }

    [Fact]
    public async Task ReadConnectionRepos_AConnectionTheLoaderDropped_SaysSoEvenWithRecordedRepos()
    {
        Connection("ado", Discovered("Acme.Billing.Server"));
        _loaded.Remove("ado");
        _connections.Add(new ConnectionEntity("never", "gitlab", "acme", null, "gitlab_token", null));

        var answer = await Tools().ReadConnectionRepos();

        answer.Should().Contain("\"connection\":\"ado\"").And.Contain("\"connection\":\"never\"")
            .And.Contain("not in the loaded configuration").And.NotContain("Billing");
    }

    [Fact]
    public async Task ReadConnectionRepos_NeverDiscovered_LeavesTheCountUnknownNotZero()
    {
        Connection("gl", new ConnectionDiscoveryStatus(null, [], T, "unreachable"));

        var answer = await Tools().ReadConnectionRepos();

        answer.Should().Contain("unreachable").And.NotContain("repoCount").And.NotContain("matching");
    }

    [Fact]
    public async Task ReadConnectionRepos_TwoUndiscoveredConnections_AreDiscoveredSideBySide()
    {
        foreach (var id in new[] { "one", "two" })
        {
            _connections.Add(new ConnectionEntity(id, "gitlab", "acme", null, "gitlab_token", null));
            _loaded[id] = new ResolvedConnection { Name = id, Type = RepoType.GitLab, Group = "acme" };
        }
        var started = 0;
        var bothStarted = new TaskCompletionSource();
        var release = new TaskCompletionSource();
        _refresh = async (connection, _) =>
        {
            if (Interlocked.Increment(ref started) == 2) bothStarted.SetResult();
            await release.Task;
            _recorded[connection.Name] = Discovered(connection.Name + "-repo");
        };

        var read = Tools().ReadConnectionRepos();
        await bothStarted.Task.OrHang("both connections discovering at once");
        release.SetResult();

        (await read).Should().Contain("one-repo").And.Contain("two-repo");
    }

    private void Connection(string id, ConnectionDiscoveryStatus status)
    {
        _connections.Add(new ConnectionEntity(id, "gitlab", "acme", null, "gitlab_token", null));
        _loaded[id] = new ResolvedConnection { Name = id, Type = RepoType.GitLab, Group = "acme" };
        _recorded[id] = status;
    }

    private static ConnectionDiscoveryStatus Discovered(params string[] names) =>
        new(T, [.. names.Select(n => new DiscoveredRepo { Name = n, DefaultBranch = "main" })], T, null);

    private AdminConnectionTools Tools(int limit = 50)
    {
        var store = new Mock<IConnectionRepoSnapshotStore>();
        store.Setup(s => s.TryGetDiscoveryAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string id, CancellationToken _) => _recorded.GetValueOrDefault(id));
        var configStore = new Mock<IConfigStore>();
        configStore.Setup(s => s.GetConnections()).Returns(() => _connections);
        var config = new AgentSmithConfig
        {
            Connections = new(_loaded, StringComparer.OrdinalIgnoreCase),
            Dialogue = new DialogueGlobalConfig { AdminReadLimit = limit, AdminResultMaxChars = 40000 },
        };
        var loader = Mock.Of<IConfigurationLoader>(l => l.LoadConfig(It.IsAny<string>()) == config);
        var refresher = new Mock<IRepoDiscoveryRefresher>();
        refresher.Setup(r => r.RefreshAsync(It.IsAny<ResolvedConnection>(), It.IsAny<CancellationToken>()))
            .Returns((ResolvedConnection c, CancellationToken ct) => _refresh(c, ct));
        var reader = new ConnectionDiscoveryReader(configStore.Object, loader, store.Object, refresher.Object, TestWaits.Hang);
        var context = new ServerContext("x");
        return new AdminConnectionTools(configStore.Object, loader, context, reader, new AdminReadSettings(loader, context));
    }
}
