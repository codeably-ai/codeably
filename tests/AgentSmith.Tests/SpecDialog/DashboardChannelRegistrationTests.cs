using AgentSmith.Server.Contracts;
using AgentSmith.Server.Extensions;
using AgentSmith.Server.Services;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Server.Security;
using AgentSmith.Tests.Architecture;
using AgentSmith.Tests.TestHelpers;
using FluentAssertions;
using Moq;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.SpecDialog;

/// <summary>
/// 2026-09-15-9033: what a single IPlatformAdapter resolves to, and who no longer asks.
/// <para>
/// Both chat adapters register NON-KEYED, so a single-service resolve yields the LAST
/// registration — and classes that take one adapter were reaching Teams whatever they
/// meant. The Slack interaction handler is Slack by name AND by purpose and says so. Every other
/// reply names its platform through PlatformAdapters, and no class takes a bare one.
/// </para>
/// </summary>
[Trait("TestProcess", "env-3")]
[Collection(TestSupport.EnvVarCollection.Name)]
public sealed class DashboardChannelRegistrationTests
{
    [Fact]
    public void Registration_TheSlackNamedSites_ResolveTheSlackAdapter()
    {
        Type[] slackNamed =
        [
            typeof(SlackInteractionHandler),
        ];

        foreach (var site in slackNamed)
        {
            var parameters = site.GetConstructors().Single().GetParameters()
                .Select(parameter => parameter.ParameterType).ToList();

            parameters.Should().Contain(typeof(SlackAdapter),
                $"{site.Name} is Slack by name and by purpose");
            parameters.Should().NotContain(typeof(IPlatformAdapter),
                $"{site.Name} asking for any adapter is what got it the Teams one");
        }
    }

    /// <summary>
    /// The class is named for Slack and serves every channel: SlackEventEndpointHandler and
    /// TeamsEndpoints both resolve it, and TeamsInteractionHandler takes it directly. A
    /// concrete adapter in its constructor is therefore a reply on the wrong channel — and
    /// nothing went red when one was put there, because no test covered the Teams path.
    /// 2026-12-07-dce3b: it replies through ChatThreadAdapters, which routes by the thread's platform.
    /// </summary>
    [Fact]
    public void Registration_TheSharedDispatcher_TakesNoFixedAdapter()
    {
        var parameters = typeof(SlackMessageDispatcher).GetConstructors().Single()
            .GetParameters().Select(parameter => parameter.ParameterType).ToList();

        parameters.Should().NotContain(typeof(SlackAdapter));
        parameters.Should().NotContain(typeof(TeamsAdapter));
        parameters.Should().NotContain(typeof(IPlatformAdapter));
        parameters.Should().Contain(typeof(ChatThreadAdapters),
            "it is handed the platform on every call and answers on that one");
    }

    /// <summary>
    /// 2026-12-07-dce3b: once a source guard, now behavioural — the dispatcher's collaborators are mockable, so the
    /// catch-all error reply is driven on Teams and must reach Teams, never Slack.
    /// </summary>
    [Fact]
    public async Task Dispatcher_ErrorReply_AnswersOnThePlatformItWasHanded()
    {
        var slack = new TestSupport.RecordingThreadAdapter(DispatcherDefaults.PlatformSlack);
        var teams = new TestSupport.RecordingThreadAdapter(DispatcherDefaults.PlatformTeams);
        var desk = new Mock<IChatFrontDesk>();
        desk.Setup(d => d.TakeAsync(It.IsAny<AgentSmith.Server.Models.ChatThreadMessage>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("it broke"));
        var dispatcher = new SlackMessageDispatcher(desk.Object,
            new ChatThreadAdapters([slack, teams], NullLogger<ChatThreadAdapters>.Instance),
            NullLogger<SlackMessageDispatcher>.Instance, Mock.Of<IChatLinkOffer>());

        await dispatcher.DispatchAsync("hi", "29:a", "19:conv", default, "19:conv", DispatcherDefaults.PlatformTeams,
            AgentSmith.Server.Models.ChatEventKind.Mention);

        teams.Private.Should().ContainSingle().Which.Text.Should().Be(":x: it broke");
        slack.Posts.Should().BeEmpty("an error on Teams is not an error Slack should hear about");
        slack.Private.Should().BeEmpty();
    }

    [Fact]
    public async Task Reply_OnTheTeamsPlatform_ReachesTeamsAndNotSlack()
    {
        var slack = new RecordingPlatformAdapter(DispatcherDefaults.PlatformSlack);
        var teams = new RecordingPlatformAdapter(DispatcherDefaults.PlatformTeams);
        var adapters = new PlatformAdapters([slack, teams], NullLogger<PlatformAdapters>.Instance);

        await adapters.SendMessageAsync(
            DispatcherDefaults.PlatformTeams, "conversation", "it broke", default);

        teams.Sent.Should().Equal("it broke");
        slack.Sent.Should().BeEmpty("an error on Teams is not an error Slack should hear about");
    }

    [Fact]
    public async Task Reply_OnAPlatformWithNoAdapter_IsNotDeliveredAndSaysSo()
    {
        var slack = new RecordingPlatformAdapter(DispatcherDefaults.PlatformSlack);
        var adapters = new PlatformAdapters([slack], NullLogger<PlatformAdapters>.Instance);

        await adapters.SendMessageAsync("nowhere", "conversation", "it broke", default);

        slack.Sent.Should().BeEmpty("a channel with no adapter must not fall back to another");
    }

    [Fact]
    public void Registration_NoServerClass_TakesABareAdapter()
    {
        var bare = typeof(PlatformAdapters).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false })
            .Where(type => type.GetConstructors().Any(ctor => ctor.GetParameters()
                .Any(parameter => parameter.ParameterType == typeof(IPlatformAdapter))))
            .Select(type => type.Name);

        bare.Should().BeEmpty(
            "a single IPlatformAdapter resolves to the last registered adapter, so a class "
            + "taking one replies on that platform whatever the message came from");
    }

    [Fact]
    public void Registration_EveryAdapter_ComposesWithoutTheDashboardApi()
    {
        using var provider = Composed().BuildServiceProvider();

        // What SpecDialogMessenger does when it is built — and it is built whether or not
        // the env-gated dashboard API registered a hub context.
        var adapters = provider.GetServices<IPlatformAdapter>().ToList();

        adapters.Select(adapter => adapter.Platform).Should().BeEquivalentTo(
            [DispatcherDefaults.PlatformDashboard, DispatcherDefaults.PlatformSlack,
             DispatcherDefaults.PlatformTeams]);
    }

    /// <summary>
    /// The refusal itself is the shared route-permission machinery (p0503a/p0517), proven
    /// by its own tests. What this spec has to state is the DECLARATION, and which roles
    /// a dialog that files tickets is bundled into.
    /// </summary>
    [Fact]
    public void Ingest_WithoutThePermission_IsRefused()
    {
        var route = ServerRouteTable.Facts(app => app.MapDashboardApi())
            .Single(fact => fact.Pattern == "/api/spec-dialog/messages");

        route.Permissions.Should().Equal(Permissions.DialogWrite);
        BuiltInRoles.All[BuiltInRoles.Reader].Should().NotContain(Permissions.DialogWrite,
            "a reader sees what the agent did; filing tickets is not that");
        BuiltInRoles.All[BuiltInRoles.Operator].Should().Contain(Permissions.DialogWrite);
        HubMethodPermissions.For(nameof(AgentSmith.Server.Hubs.JobsHub.SubscribeSpecDialog))!
            .Names.Should().Equal(Permissions.DialogWrite);
    }

    private static IServiceCollection Composed()
    {
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.AddProvider(NullLoggerProvider.Instance));
        ServerCompositionBuilder.ConfigureServices(services, "agentsmith.yml");
        return services;
    }
}
