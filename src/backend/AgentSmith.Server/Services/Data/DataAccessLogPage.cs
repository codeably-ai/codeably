using System.Globalization;
using System.Security.Claims;
using AgentSmith.Infrastructure.Persistence.Models;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.Data;

/// <summary>
/// 2026-12-20-7534f: one page of the access log for a caller. Route metadata requires all it names, so the either-or is
/// decided here: connections.write (or an unenforced installation) reads every entry; anyone else only the entries of
/// the PoCs they may act on (<see cref="PocActAccess.MayAct"/>) — none of a project's runs.
/// </summary>
internal sealed class DataAccessLogPage(ProjectAccess access, PocActAccess acts, PocRepository pocs, DataAccessLogReader reader)
{
    public const int PageSize = 100; // not a limit: one page; the cursor reaches every entry

    private static readonly string[] Write = [Permissions.ConnectionsWrite];

    public async Task<IResult> ReadAsync(ClaimsPrincipal user, DataAccessLogQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (!TryTicks(query.From, out var from) || !TryTicks(query.To, out var to))
            return Results.Text("from and to are dates (ISO 8601).", "text/plain", statusCode: StatusCodes.Status400BadRequest);
        var filter = new DataAccessLogFilter(Blank(query.Connection), Blank(query.Person), query.Poc, Blank(query.Project),
            Blank(query.Run), Blank(query.Outcome), from, to, query.Cursor, await PocsOfAsync(user, ct));
        var rows = await reader.PageAsync(filter, PageSize + 1, ct);
        var page = rows.Take(PageSize).Select(DataAccessLogView.Of).ToList();
        return Results.Ok(new { entries = page, next = rows.Count > PageSize ? page[^1].Id : (long?)null });
    }

    private async Task<IReadOnlyList<long>?> PocsOfAsync(ClaimsPrincipal user, CancellationToken ct)
    {
        if (!access.Enforcing || access.HoldsEverywhere(user, Write)) return null;
        var mine = await pocs.ListOfMakerAsync(SpecDialogOwnership.PrincipalOf(user), ct);
        return [.. mine.Where(p => acts.MayAct(user, p)).Select(p => p.Id)];
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static bool TryTicks(string? value, out long? ticks)
    {
        ticks = null;
        if (string.IsNullOrWhiteSpace(value)) return true;
        if (!DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at)) return false;
        ticks = at.UtcTicks;
        return true;
    }
}
