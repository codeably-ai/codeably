namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-07-77d3b: what an app is handed for one ensured schema — DB_URL (login and password in it), DB_SCHEMA
/// and DB_PROVIDER. <see cref="Url"/> is a secret; the record's ToString names no value.</summary>
public sealed record PocDatabaseConnection(string Url, string Schema, string Provider)
{
    public override string ToString() => $"PocDatabaseConnection {{ Schema = {Schema}, Provider = {Provider} }}";
}
