using AgentSmith.Application.Services.Browser;
using AgentSmith.Server.A2a;
using AgentSmith.Server.Mcp.Talk;
using AgentSmith.Server.Services.A2a;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Tests.TestHelpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.Server.A2a;

/// <summary>
/// 2026-12-15-4d80c: push as the rig composes it — the webhooks in memory, the receiving end, a step clock of its own
/// (a watch polls beside the call), the watches' registry kept across calls so a second Create can join, and the work a
/// watch is, recorded so a case waits for it to end.
/// </summary>
internal sealed class A2aPushParts
{
    private A2aPushWatches? _watches;

    public A2aFakePushTargets Targets { get; } = new();

    public A2aFakeWebhooks Webhooks { get; } = new();

    public RecordingDispatchedWork Dispatched { get; } = new();

    public A2aStepClock Clock { get; } = new();

    public CapturingLogger<A2aPushPoster> PosterLog { get; } = new();

    public CapturingLogger<A2aPushWatch> WatchLog { get; } = new();

    public CapturingLogger<A2aPushOnSend> SendLog { get; } = new();

    public A2aPushPolicy Policy() => new(Targets, new RenderUrlGuard(new DnsHostAddressResolver(), new PublicAddressRule()));

    public A2aPushPoster Poster() => new(new OneClient(Webhooks), PosterLog);

    public A2aPushWatch Watch(TalkRoutes routes) => new(routes, new A2aConversationTasks(routes, new A2aTaskComposer()),
        new TurnMilestoneReader(), new A2aTaskComposer(), Clock, Targets, Poster(), WatchLog);

    public A2aPushWatches Watches(Func<TalkRoutes> routes) => _watches ??= new(
        new ServiceCollection().AddTransient(_ => Watch(routes())).BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
        NullLogger<A2aPushWatches>.Instance, Dispatched);

    public A2aPushOnSend OnSend(Func<TalkRoutes> routes) =>
        new(new A2aConversationTasks(routes(), new A2aTaskComposer()), Policy(), Targets, Watches(routes), SendLog);

    public IA2aMethod[] Methods(A2aConversationTasks tasks, Func<TalkRoutes> routes)
    {
        var access = new A2aPushAccess(tasks, Policy());
        return
        [
            new A2aCreatePushConfig(tasks, Policy(), Targets, Watches(routes)), new A2aGetPushConfig(access, Targets),
            new A2aListPushConfigs(access, Targets), new A2aDeletePushConfig(access, Targets),
        ];
    }

    private sealed class OneClient(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }
}
