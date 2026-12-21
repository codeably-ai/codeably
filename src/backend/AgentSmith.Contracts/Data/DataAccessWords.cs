namespace AgentSmith.Contracts.Data;

/// <summary>2026-12-20-7534f: the access log's actions (describe | query | call) and outcomes (answered | refused).</summary>
public static class DataAccessWords
{
    public const string Describe = "describe";
    public const string Query = "query";
    public const string Call = "call";

    public const string Answered = "answered";
    public const string Refused = "refused";

    public const string Agent = "agent";
    public const string App = "app";

    public static string KindOf(DataCaller caller) => caller?.IsAgent == true ? Agent : App;
}
