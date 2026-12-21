using System.Globalization;
using System.Text;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Infrastructure.Persistence.Contracts;

namespace AgentSmith.Infrastructure.Persistence.Services.Data;

/// <summary>
/// 2026-12-20-7534c: a checked query as one SELECT. Every identifier is taken from the slice entry — a name the entry does
/// not hold throws before any text is written, so it never reaches the source — and quoted by the dialect; every value is
/// a parameter. The limit asked for is one more than the caller's, so the answer knows whether more rows exist.
/// </summary>
public sealed class DataSqlCompiler(DataSqlValues values)
{
    public DataSqlStatement Compile(IDataSqlDialect dialect, CheckedDataQuery query)
    {
        ArgumentNullException.ThrowIfNull(dialect);
        ArgumentNullException.ThrowIfNull(query);
        var parameters = new List<System.Data.Common.DbParameter>();
        var sql = new StringBuilder("SELECT ");
        sql.Append(string.Join(", ", query.Columns.Select(c => dialect.Quote(Column(query.Table, c), false))));
        sql.Append(" FROM ").Append(dialect.Quote(query.Table.Name, true));
        var conditions = query.Filters.Select(f => Condition(dialect, query.Table, f, parameters)).ToList();
        if (conditions.Count > 0) sql.Append(" WHERE ").Append(string.Join(" AND ", conditions));
        var order = string.Join(", ", query.OrderBy.Select(o => dialect.Quote(Column(query.Table, o.Column), false) + (o.Descending ? " DESC" : " ASC")));
        parameters.Add(dialect.Parameter("@limit", query.Limit + 1));
        parameters.Add(dialect.Parameter("@offset", query.Offset));
        sql.Append(dialect.Page(order, "@limit", "@offset"));
        return new DataSqlStatement(sql.ToString(), parameters);
    }

    private string Condition(IDataSqlDialect dialect, ConnectionSliceTable table, DataFilter filter, List<System.Data.Common.DbParameter> parameters)
    {
        var column = dialect.Quote(Column(table, filter.Column), false);
        var op = filter.Op.Trim().ToLowerInvariant();
        if (op == DataFilterOps.IsNull) return column + (values.IsFalse(filter.Value) ? " IS NOT NULL" : " IS NULL");
        if (op == DataFilterOps.In)
        {
            var names = values.Many(filter.Value).Select(v => Bind(dialect, v, parameters)).ToList();
            return names.Count == 0 ? "1 = 0" : $"{column} IN ({string.Join(", ", names)})";
        }
        if (op != DataFilterOps.Like && !DataFilterOps.Comparisons.Contains(op, StringComparer.Ordinal))
            throw new InvalidOperationException($"The operator '{filter.Op}' is not one of {string.Join(", ", DataFilterOps.All)}.");
        return $"{column} {(op == DataFilterOps.Like ? "LIKE" : op)} {Bind(dialect, values.One(filter.Value), parameters)}";
    }

    private static string Bind(IDataSqlDialect dialect, object? value, List<System.Data.Common.DbParameter> parameters)
    {
        var name = "@p" + parameters.Count.ToString(CultureInfo.InvariantCulture);
        parameters.Add(dialect.Parameter(name, value));
        return name;
    }

    private static string Column(ConnectionSliceTable table, string column) =>
        table.Column(column) ?? throw new InvalidOperationException($"Column '{column}' is not in the slice of table '{table.Name}'.");
}
