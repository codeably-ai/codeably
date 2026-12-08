using AgentSmith.Application;
using AgentSmith.Application.Services.Claim;
using AgentSmith.Application.Services.Lifecycle;
using AgentSmith.Application.Services.Sandbox;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure;
using AgentSmith.Infrastructure.Services.Bus;
using AgentSmith.Infrastructure.Services.Factories;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// Server-side dispatcher composition: the message bus the spec dialog asks through, then chains the Application +
/// Infrastructure compositions (2026-12-06-d153d: the chat intent parser, its engine and the clarification state are gone).
/// AddServerCompositionOverrides supplies the last-wins bindings that flip
/// ITicketStatusTransitionerFactory to the locking variant for Jira,
/// IPipelineLifecycleCoordinator to the ticket-aware variant with heartbeat support,
/// and registers ITicketClaimService (Server-only since p0109a).
/// </summary>
internal static class DispatcherExtensions
{
    internal static IServiceCollection AddCoreDispatcherServices(this IServiceCollection services)
    {
        services.AddSingleton<IMessageBus, RedisMessageBus>();
        services.AddAgentSmithInfrastructure();
        services.AddAgentSmithCommands();
        return services;
    }

    internal static IServiceCollection AddServerCompositionOverrides(this IServiceCollection services)
    {
        services.AddSingleton<ITicketStatusTransitionerFactory>(sp =>
            new LockingTicketStatusTransitionerFactory(
                sp.GetRequiredService<TicketStatusTransitionerFactory>(),
                sp.GetRequiredService<IRedisClaimLock>(),
                sp.GetRequiredService<ILoggerFactory>()));
        services.AddSingleton<IPipelineLifecycleCoordinator>(sp =>
            new TicketAwarePipelineLifecycleCoordinator(
                sp.GetRequiredService<ITicketStatusTransitionerFactory>(),
                sp.GetRequiredService<ILogger<TicketAwarePipelineLifecycleCoordinator>>()));
        // p0246b: the single-run lease default is the no-op (DB-free) binding so
        // the Redis heartbeat / status transition stay the guard. AddRelational
        // Persistence (opt-in, when persistence is configured) swaps in the
        // DB-backed DbActiveRunLease whose UNIQUE(Project,TicketId) index becomes
        // the authoritative guard. Registered before TicketClaimService so the
        // claim service resolves it.
        services.AddSingleton<IActiveRunLease, NoOpActiveRunLease>();
        // 2026-09-25-b4d9: the record that a ticket was taken up. In-memory is the DB-free
        // default; AddRelationalPersistence swaps in the store that outlives the process.
        services.AddSingleton<ITakenTicketStore,
            AgentSmith.Application.Services.Persistence.InMemoryTakenTicketStore>();
        // p0320c: same shape for the capacity queue — the no-op default keeps a
        // DB-free composition on the stateless defer-and-retry path; AddRelational
        // Persistence swaps in the DbCapacityQueue (persistent FIFO + queued rows).
        services.AddSingleton<ICapacityQueue, AgentSmith.Application.Services.Spawning.NoOpCapacityQueue>();
        // p0336: the run-footprint calculator (remote inventory → full pod footprint)
        // and the capacity budget. The no-op budget is the DB-free default (admits
        // unconditionally); AddRelationalPersistence swaps in the DB-backed ledger.
        services.AddTransient<IRunFootprintCalculator, RunFootprintCalculator>();
        services.AddSingleton<ICapacityBudget, NoOpCapacityBudget>();
        // ITicketClaimService is stateless; its deps (IRedisClaimLock,
        // ITicketStatusTransitionerFactory, IRedisJobQueue) are all singletons. Singleton
        // lifetime keeps the singleton WebhookSpawnDispatcher dependency chain valid.
        services.AddSingleton<ITicketClaimService, TicketClaimService>().AddSingleton<UnmetTicketRequirements>() // 2026-10-14-dbceh
            .AddSingleton<GreenPrerequisites>(); // 2026-11-17-9a39a
        // Server-only: the webhook/poller fan-out at enqueue. Depends on
        // ITicketClaimService above, so it lives here, not in the shared
        // AddPipelineExecution (where it could not be constructed for the CLI).
        // 2026-09-20-9f00: the run-list nudge the spawn use case fires when it defers a run to
        // the capacity queue. The NO-OP is the binding here, in the shared composition, because
        // AddDashboardApi — which adds the hub the real one needs — is conditional and runs
        // AFTER this. Binding the hub-backed one here would leave a server with the UI API
        // switched off unable to resolve the spawn use case at all.
        services.AddSingleton<IRunListNudge,
            AgentSmith.Application.Services.Events.NoOpRunListNudge>();
        services.AddTransient<ISpawnPipelineRunsUseCase,
            AgentSmith.Application.Services.Spawning.SpawnPipelineRunsUseCase>();
        // 2026-11-27-3532a: a trigger of a code ticket enters its series; the master starts it.
        services.AddSingleton<AgentSmith.Contracts.Series.ISeriesTicketEntry, AgentSmith.Server.Services.Series.SeriesTicketEntry>();
        return services;
    }
}
