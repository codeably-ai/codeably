namespace AgentSmith.Contracts.Data;

/// <summary>
/// 2026-12-20-7534c: the one enforcement point between a caller and a connection's data — assignment, mode, model
/// approval, slice, operators, masked columns, row limits and masking, in that order. Read-only by construction.
/// </summary>
public interface IDataLayer
{
    /// <summary>The slice of <paramref name="connection"/> the caller may read, masked columns marked.</summary>
    Task<DataAnswer<IReadOnlyList<DataTable>>> DescribeAsync(string connection, DataCaller caller, CancellationToken ct);

    /// <summary>The rows <paramref name="query"/> asks for, masked for an agent.</summary>
    Task<DataAnswer<DataRows>> QueryAsync(string connection, DataQuery query, DataCaller caller, CancellationToken ct);
}
