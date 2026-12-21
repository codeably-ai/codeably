using System.Globalization;
using System.Text.Json;
using AgentSmith.Contracts.Data;

namespace AgentSmith.Infrastructure.Services.Delegated;

/// <summary>
/// 2026-12-20-7534d: a checked mail query as Graph's <c>$filter</c> and <c>$search</c> — <c>from =</c> an address, and
/// <c>received</c> compared to a date; a value is never written raw: an OData string has its single quotes doubled, a search
/// text is quoted with its double quotes and backslashes escaped. Anything else is refused naming what a mail query offers.
/// </summary>
public sealed class GraphMailFilter
{
    private static readonly Dictionary<string, string> Comparisons = new(StringComparer.Ordinal)
    {
        ["="] = "eq", [">"] = "gt", [">="] = "ge", ["<"] = "lt", ["<="] = "le",
    };

    public (string? Filter, string? Search) Of(CheckedDataQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.OrderBy.Count > 0) throw Refused("a mail list comes newest first; order_by is not offered");
        var clauses = query.Filters.Where(f => !Is(f, MailForm.Id)).Select(Clause).ToList();
        var search = string.IsNullOrWhiteSpace(query.Search) ? null : Quoted(query.Search);
        return (clauses.Count == 0 ? null : string.Join(" and ", clauses), search);
    }

    /// <summary>An OData string literal: single quotes doubled, then quoted.</summary>
    public static string Literal(string value) => $"'{value.Replace("'", "''", StringComparison.Ordinal)}'";

    private static string Quoted(string search) =>
        $"\"{search.Trim().Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal)}\"";

    private static string Clause(DataFilter filter)
    {
        if (Is(filter, MailForm.From) && filter.Op == "=") return $"from/emailAddress/address eq {Literal(Text(filter))}";
        if (Is(filter, MailForm.Received) && Comparisons.TryGetValue(filter.Op, out var op) && op != "eq")
            return $"receivedDateTime {op} {Date(filter).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)}";
        throw Refused($"'{filter.Column} {filter.Op}' is not a mail filter");
    }

    private static string Text(DataFilter filter) =>
        filter.Value is { ValueKind: JsonValueKind.String } v && v.GetString() is { Length: > 0 } s ? s : throw Refused($"'{filter.Column}' compares to a text");

    private static DateTimeOffset Date(DataFilter filter) =>
        DateTimeOffset.TryParse(Text(filter), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at)
            ? at.ToUniversalTime() : throw Refused($"'{filter.Column}' compares to a date (ISO 8601)");

    private static bool Is(DataFilter filter, string column) => string.Equals(filter.Column, column, StringComparison.OrdinalIgnoreCase);

    private static DataRefusedException Refused(string why) => new(DataRefusalKind.Invalid,
        $"A mail query offers the filters from =, received > >= < <= and id = (one message), and a search text: {why}.");
}
