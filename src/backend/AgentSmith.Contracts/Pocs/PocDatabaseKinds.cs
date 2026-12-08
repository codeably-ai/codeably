namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-07-77d3b: whether a PoC keeps data in its target's database — set only when it is created by the chat
/// builder (77d3f); an imported ZIP PoC stays none. A null column reads none.</summary>
public static class PocDatabaseKinds
{
    public const string None = "none";
    public const string Database = "database";

    public static bool AsksForDatabase(string? kind) => kind == Database;
}
