namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-07-77d3f: the words shape_poc takes for data, sign-in and look, and what they mean.</summary>
public static class PocShapeChoices
{
    public const string Database = "database";
    public const string Browser = "browser";
    public const string CompanySignIn = "company";
    public const string NoSignIn = "none";
    public const string InstallationLook = "installation";
    public const string PlainLook = "plain";

    /// <summary>The PoC variable that tells the template a sign-in proxy names the user (api/src/auth/current-user.ts).</summary>
    public const string SignInVariable = "POC_SIGN_IN";

    /// <summary>Its value when the proxy signs people in.</summary>
    public const string SignInProxy = "proxy";

    /// <summary>The PocDatabaseKinds value for a data answer, or null for a word that is none.</summary>
    public static string? DatabaseKindOf(string? data) => data?.Trim().ToLowerInvariant() switch
    {
        Database => PocDatabaseKinds.Database,
        Browser => PocDatabaseKinds.None,
        _ => null,
    };
}
