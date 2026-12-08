using System.Text.RegularExpressions;

namespace AgentSmith.Contracts.Pocs;

/// <summary>
/// 2026-12-07-77d3b: the schema and the login of one PoC in its target's database — poc_&lt;id&gt; for the PoC (the id
/// at least six digits, zero-padded: DB_SCHEMA is a secret value, and a value under six characters is never masked),
/// poc_&lt;id&gt;_preview for its preview, each with a login of the same name owning only it. Made from the PoC's id, never
/// its name (after the code review of PR #1132): a PoC named 'foo-preview' would otherwise take the preview schema of
/// 'foo', and a digit-only suffix never meets '_preview'. The constructor still refuses anything outside [a-z0-9_], so a
/// name is always safe to put into SQL.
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
    public static PocDatabaseNames For(long pocId) => Same(Prefix + Id(pocId));

    /// <summary>The preview's schema and login, apart from the PoC's.</summary>
    public static PocDatabaseNames PreviewFor(long pocId) => Same(Prefix + Id(pocId) + PreviewSuffix);

    private static PocDatabaseNames Same(string name) => new(name, name);

    private static string Id(long pocId) => pocId > 0
        ? pocId.ToString("D6", System.Globalization.CultureInfo.InvariantCulture)
        : throw new ArgumentOutOfRangeException(nameof(pocId), pocId, "A PoC id is positive.");

    [GeneratedRegex("^[a-z][a-z0-9_]{0,62}$")]
    private static partial Regex Identifier();
}
