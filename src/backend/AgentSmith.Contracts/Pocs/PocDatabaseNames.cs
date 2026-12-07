using System.Text.RegularExpressions;

namespace AgentSmith.Contracts.Pocs;

/// <summary>
/// 2026-12-07-77d3b: the schema and the login of one PoC in its target's database — poc_&lt;key&gt; for the PoC,
/// poc_&lt;key&gt;_preview for its preview, each with a login of the same name owning only it. Made only from a key of
/// [a-z0-9-], '-' mapped to '_'; anything else is refused, so a name is always safe to put into SQL.
/// </summary>
public sealed partial record PocDatabaseNames
{
    public const string Prefix = "poc_";
    public const string PreviewSuffix = "_preview";

    public PocDatabaseNames(string schema, string login)
    {
        if (!Identifier().IsMatch(schema)) throw new ArgumentException($"'{schema}' is no PoC schema name: [a-z0-9_] only.", nameof(schema));
        if (!Identifier().IsMatch(login)) throw new ArgumentException($"'{login}' is no PoC login name: [a-z0-9_] only.", nameof(login));
        (Schema, Login) = (schema, login);
    }

    public string Schema { get; }

    public string Login { get; }

    /// <summary>The PoC's own schema and login.</summary>
    public static PocDatabaseNames For(string key) => Same(Prefix + Mapped(key));

    /// <summary>The preview's schema and login, apart from the PoC's.</summary>
    public static PocDatabaseNames PreviewFor(string key) => Same(Prefix + Mapped(key) + PreviewSuffix);

    private static PocDatabaseNames Same(string name) => new(name, name);

    private static string Mapped(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (!Key().IsMatch(key)) throw new ArgumentException($"'{key}' is no PoC key: [a-z0-9-] only.", nameof(key));
        return key.Replace('-', '_');
    }

    [GeneratedRegex("^[a-z0-9-]{1,40}$")]
    private static partial Regex Key();

    [GeneratedRegex("^[a-z][a-z0-9_]{0,62}$")]
    private static partial Regex Identifier();
}
