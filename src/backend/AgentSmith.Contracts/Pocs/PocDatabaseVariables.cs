namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-07-77d3b: the variables EnsurePocDatabase sets — DB_URL and DB_SCHEMA secret, DB_PROVIDER plain. They
/// are reserved: the variables routes refuse them, so the page can never overwrite them.</summary>
public static class PocDatabaseVariables
{
    public const string Url = "DB_URL";
    public const string Schema = "DB_SCHEMA";
    public const string Provider = "DB_PROVIDER";

    public static IReadOnlySet<string> Reserved { get; } = new HashSet<string>([Url, Schema, Provider], StringComparer.Ordinal);
}
