using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Core.Services.Webhooks;
using AgentSmith.Server.Models.ConfigOverview;
using AgentSmith.Server.Services.Admin.Secrets;
using AgentSmith.Server.Services.Config.Overview;
using AgentSmith.Server.Services.Diagnostics;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.ConfigStudio.Overview;

/// <summary>
/// 2026-12-06-6e96a: the overview's discovery, secret and webhook sections — what is recorded of each connection without
/// discovering it, whether each secret is set without its value, and each platform's webhook signal.
/// </summary>
public sealed class OverviewSectionReaderTests
{
    private static readonly DateTimeOffset T = DateTimeOffset.Parse("2026-12-06T09:00:00Z");

    [Fact]
    public async Task ConnectionDiscoveryOverview_RecordedAndUnrecorded_AnswersTheRecordWithoutDiscovering()
    {
        var store = Mock.Of<IConfigStore>(s => s.GetConnections() == new List<ConnectionEntity>
        {
            new("gh", "github", "acme", null, null, null), new("gl", "gitlab", "acme", null, null, null),
        });
        var snapshots = new Mock<IConnectionRepoSnapshotStore>(MockBehavior.Strict);
        snapshots.Setup(s => s.TryGetDiscoveryAsync("gh", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ConnectionDiscoveryStatus(T, [new DiscoveredRepo { Name = "api" }], T.AddHours(1), "HTTP 401"));
        snapshots.Setup(s => s.TryGetDiscoveryAsync("gl", It.IsAny<CancellationToken>())).ReturnsAsync((ConnectionDiscoveryStatus?)null);

        var views = await new ConnectionDiscoveryOverviewReader(store, snapshots.Object).ReadAsync(CancellationToken.None);

        views.Should().Equal(
            new ConnectionDiscoveryOverview("gh", 1, T, T.AddHours(1), "HTTP 401"),
            new ConnectionDiscoveryOverview("gl", null, null, null, null));
    }

    [Fact]
    public async Task SecretOverview_EnvironmentOrStored_IsSet_NeitherIsNot()
    {
        var store = Mock.Of<IConfigStore>(s => s.GetSecrets() == new List<SecretEntity> { new("env"), new("stored"), new("missing") });
        var vault = new Mock<ISecretVault>();
        vault.Setup(v => v.StatesAsync(It.IsAny<SecretScope>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new StoredSecretState("stored", "ada", T, "env:1", true, true)]);
        var documents = Mock.Of<IConfigDocumentStore>(d => d.LoadAll() == new List<ConfigDocRow>());
        var values = new SecretValuesReader(store, vault.Object, documents, name => name == "env" ? "value" : null);

        var views = await new SecretOverviewReader(values).ReadAsync(CancellationToken.None);

        views.Should().Equal(
            new SecretOverviewView("env", true, null), new SecretOverviewView("stored", true, T), new SecretOverviewView("missing", false, null));
    }

    [Fact]
    public async Task WebhookStatusReader_SecretAndLastDelivery_AreReadPerPlatform()
    {
        var tracker = new Mock<IWebhookDeliveryTracker>();
        tracker.Setup(t => t.GetLastSeenAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<string, DateTimeOffset> { ["github"] = T });
        var reader = new WebhookStatusReader(new AgentSmithConfig(), tracker.Object, new WebhookSecretResolver(_ => null));

        var statuses = await reader.ReadAsync(CancellationToken.None);

        statuses.Should().NotBeEmpty();
        statuses.Select(WebhookOverviewView.Map).Should().ContainSingle(w => w.Platform == "github")
            .Which.Should().Be(new WebhookOverviewView("github", false, T));
    }
}
