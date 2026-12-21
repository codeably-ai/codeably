namespace AgentSmith.Infrastructure.Persistence.Migrations.Support;

/// <summary>
/// 2026-12-21-20d2: the data copy of AddPreviews, spelled once for every provider's migration set — each set passes its own
/// quoting. Up copies every PoC that carries any of the six Pocs.Preview* values into one Previews row of kind 'poc'; a PoC
/// with none gets no row (never woken). The columns are NOT dropped: replicas of the release before still read and write
/// them while the new one rolls out, and a later release drops them. Down puts each row's values back on its PoC.
/// </summary>
public sealed class PreviewTableCopySql(string open, string close)
{
    private static readonly (string Row, string Poc)[] Columns =
    [
        ("State", "PreviewState"), ("ActiveAtTicks", "PreviewActiveAtTicks"), ("TemplateVersion", "PreviewTemplateVersion"),
        ("RunId", "PreviewRunId"), ("Origin", "PreviewOrigin"), ("Rendered", "PreviewRendered"),
    ];

    /// <summary>SQLite and PostgreSQL: double quotes.</summary>
    public static PreviewTableCopySql Ansi { get; } = new("\"", "\"");

    /// <summary>SQL Server: brackets.</summary>
    public static PreviewTableCopySql SqlServer { get; } = new("[", "]");

    /// <summary>MySQL: backticks.</summary>
    public static PreviewTableCopySql MySql { get; } = new("`", "`");

    /// <summary>The SQLite set's dialect: MySQL's when it runs there, the ANSI one otherwise.</summary>
    public static PreviewTableCopySql ForSharedSet(string? activeProvider) =>
        activeProvider == "Pomelo.EntityFrameworkCore.MySql" ? MySql : Ansi;

    private string Q(string name) => $"{open}{name}{close}";

    /// <summary>The statement that copies the PoCs' preview values into rows; run after the table is created.</summary>
    public string Up()
    {
        var targets = string.Join(", ", Columns.Select(c => Q(c.Row)));
        var sources = string.Join(", ", Columns.Select(c => $"p.{Q(c.Poc)}"));
        var any = string.Join(" OR ", Columns.Select(c => $"p.{Q(c.Poc)} IS NOT NULL"));
        return $"INSERT INTO {Q("Previews")} ({Q("Kind")}, {Q("PocId")}, {targets}) "
            + $"SELECT '{Models.PreviewKinds.Poc}', p.{Q("Id")}, {sources} FROM {Q("Pocs")} p WHERE {any};";
    }

    /// <summary>The statement that puts every poc row's values back on its PoC; run before the table is dropped.</summary>
    public string Down()
    {
        string Of(string column) => $"(SELECT v.{Q(column)} FROM {Q("Previews")} v WHERE v.{Q("PocId")} = {Q("Pocs")}.{Q("Id")})";
        var sets = string.Join(", ", Columns.Select(c => $"{Q(c.Poc)} = {Of(c.Row)}"));
        return $"UPDATE {Q("Pocs")} SET {sets} "
            + $"WHERE EXISTS (SELECT 1 FROM {Q("Previews")} v WHERE v.{Q("PocId")} = {Q("Pocs")}.{Q("Id")});";
    }
}
