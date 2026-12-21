namespace AgentSmith.Infrastructure.Persistence.Models;

/// <summary>2026-12-20-7534f: the access log's filters, each optional; <see cref="Pocs"/> narrows to the PoCs a maker may act on,
/// <see cref="BeforeId"/> is the page cursor.</summary>
public sealed record DataAccessLogFilter(
    string? Connection = null,
    string? Person = null,
    long? PocId = null,
    string? Project = null,
    string? RunId = null,
    string? Outcome = null,
    long? FromTicks = null,
    long? ToTicks = null,
    long? BeforeId = null,
    IReadOnlyList<long>? Pocs = null);
