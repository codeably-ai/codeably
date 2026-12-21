using System.Data.Common;

namespace AgentSmith.Infrastructure.Persistence.Services.Data;

/// <summary>2026-12-20-7534c: a compiled SELECT and the parameters every value is bound through.</summary>
public sealed record DataSqlStatement(string Text, IReadOnlyList<DbParameter> Parameters);
