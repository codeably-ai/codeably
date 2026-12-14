using System.Globalization;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.Delivery;

/// <summary>
/// 2026-12-14-666cf: GET /api/delivery's filter parameters read into a <see cref="DeliveryFilter"/> — q, kind, outcome,
/// project, startedBy, and from/to as UTC dates (yyyy-MM-dd), both or neither. A value it does not know is an error
/// that names the parameter.
/// </summary>
public sealed class DeliveryFilterParser
{
    private const string DateFormat = "yyyy-MM-dd";

    public (DeliveryFilter? Filter, string? Error) Parse(
        string? q, string[]? kind, string[]? outcome, string[]? project, string[]? startedBy, string? from, string? to)
    {
        var kinds = Values(kind);
        var outcomes = Values(outcome);
        if (kinds.FirstOrDefault(k => !DeliveryKinds.All.Contains(k)) is { } badKind)
            return (null, $"kind '{badKind}' is none of {string.Join(", ", DeliveryKinds.All)}.");
        if (outcomes.FirstOrDefault(o => !DeliveryOutcomes.All.Contains(o)) is { } badOutcome)
            return (null, $"outcome '{badOutcome}' is none of {string.Join(", ", DeliveryOutcomes.All)}.");
        var (start, startError) = Date("from", from, to);
        var (end, endError) = Date("to", to, from);
        if ((startError ?? endError) is { } error) return (null, error);
        if (start > end) return (null, "to is before from.");
        var search = string.IsNullOrWhiteSpace(q) ? null : q.Trim();
        return (new DeliveryFilter(search, kinds, outcomes, Values(project), Values(startedBy), start, end), null);
    }

    private static (DateOnly? Date, string? Error) Date(string name, string? value, string? other)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.IsNullOrWhiteSpace(other) ? (null, null) : (null, $"{name} is missing: give from and to together.");
        return DateOnly.TryParseExact(value.Trim(), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? (date, null)
            : (null, $"{name} '{value}' is no date ({DateFormat}).");
    }

    private static IReadOnlyList<string> Values(string[]? values) =>
        [.. (values ?? []).Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v.Trim()).Distinct(StringComparer.Ordinal)];
}
