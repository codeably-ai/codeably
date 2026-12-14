using AgentSmith.Server.Services.Delivery;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-10-25-0099b: the delivery read model — computed over the runs on every request, nothing stored. Its
/// repositories are registered with the relational store they read.
/// <para>2026-12-14-666cf: and the filters, the chip counts, the PoC rows and the time split.</para>
/// </summary>
internal static class DeliveryReadExtensions
{
    internal static IServiceCollection AddDeliveryReads(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        return services.AddTransient<DeliveryWindowFactory>()
            .AddTransient<DeliveryFilterParser>()
            .AddTransient<DeliveryProjectChips>()
            .AddTransient<DeliveryAttemptOutcome>()
            .AddTransient<DeliveryStartedBy>()
            .AddTransient<DeliveryTimeSplitter>()
            .AddTransient<DeliveryTimeSplits>()
            .AddTransient<DeliveryRunClassifier>()
            .AddTransient<DeliveryRunSource>()
            .AddTransient<DeliveryRunFilter>()
            .AddTransient<DeliveryPocLinks>()
            .AddTransient<DeliveryFacetCounter>()
            .AddTransient<DeliveryFacetReader>()
            .AddTransient<DeliveryTicketComposer>()
            .AddTransient<DeliveryFiguresCalculator>()
            .AddTransient<DeliveryProjectRows>()
            .AddTransient<DeliveryEndCauseCounter>()
            .AddTransient<DeliveryTicketViews>()
            .AddTransient<DeliveryReader>();
    }
}
