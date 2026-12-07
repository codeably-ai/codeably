namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-07-77d3b: the databases a PoC target's schemas are created in — the two codeably itself runs on.
/// <see cref="AppName"/> is what the app reads in DB_PROVIDER (the template's TypeORM type).</summary>
public static class PocDatabaseProviders
{
    public const string SqlServer = "sqlserver";
    public const string Postgres = "postgres";

    public static IReadOnlyList<string> All { get; } = [SqlServer, Postgres];

    /// <summary>The DB_PROVIDER value for a provider: mssql or postgres.</summary>
    public static string AppName(string provider) => provider == SqlServer ? "mssql" : Postgres;
}
