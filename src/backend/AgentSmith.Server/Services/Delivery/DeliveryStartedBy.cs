using AgentSmith.Infrastructure.Persistence.Repositories;

namespace AgentSmith.Server.Services.Delivery;

/// <summary>
/// 2026-12-14-666cf: who started a run, as the Started-by chips name it — the person when one is known (the attempt
/// row's actor, or the PoC record's), else the trigger: the attempt row's channel, else the run's trigger word.
/// </summary>
public sealed class DeliveryStartedBy
{
    /// <summary>A run nothing names a starter for.</summary>
    public const string Unknown = "unknown";

    public string Of(DeliveryAttemptRow row, string? person) =>
        OfColumns(Blank(person) ?? Blank(row.CauseActor) ?? Blank(row.CauseChannel) ?? Blank(row.Trigger), null);

    /// <summary>The chip counts' form: the PoC record's person, else the columns' starter.</summary>
    public string OfColumns(string? person, string? starter) => Blank(person) ?? Blank(starter) ?? Unknown;

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
