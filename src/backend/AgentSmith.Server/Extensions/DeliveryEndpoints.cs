using System.Security.Claims;
using AgentSmith.Server.Models;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Delivery;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-10-25-0099b: the Delivery page's read — a day, week or month of ticket work in the caller's projects. The
/// scope is the caller's runs.read projects, narrowed by the project chips asked for; the chips offered are the
/// projects the caller may read, never one beyond them.
/// <para>2026-11-12-aeddb: ?offset= names how many whole periods back the window ends; absent is the current one.</para>
/// <para>2026-12-14-666cf: ?q=, kind=, outcome=, startedBy= and from/to filter it; a value it does not know answers 400
/// naming the parameter. The chips leave the PoC projects out; the PoC rows follow who may see a PoC.</para>
/// </summary>
internal static class DeliveryEndpoints
{
    internal static WebApplication MapDeliveryEndpoints(this WebApplication app)
    {
        app.MapGet("/api/delivery", GetAsync).Needs(Permissions.RunsRead).InProject(ProjectFrom.AcrossProjects);
        return app;
    }

    // Internal so the endpoint tests drive it without a host.
    internal static async Task<IResult> GetAsync(
        [AsParameters] DeliveryQueryParameters p, ClaimsPrincipal user, CallerProjectScope scopes, TicketProjects projects,
        DeliveryFilterParser parser, DeliveryWindowFactory windows, DeliveryProjectChips chips, DeliveryReader reader,
        CancellationToken cancellationToken)
    {
        var (filter, error) = parser.Parse(p.Q, p.Kind, p.Outcome, p.Project, p.StartedBy, p.From, p.To);
        if (filter is null) return Results.BadRequest(error);
        if (filter.From is { } from && filter.To is { } to)
        {
            var range = windows.Create(from, to);
            if (range is null)
                return Results.BadRequest(
                    $"from/to lie between {windows.EarliestFrom():yyyy-MM-dd} and today ({windows.Today():yyyy-MM-dd}, UTC): " +
                    $"a range reaches as far back as the period switch, a month at offset {DeliveryWindowFactory.MaxOffset}.");
            return await Read(range);
        }
        var window = windows.Create(p.Period, p.Offset ?? 0);
        if (window is null)
            return Results.BadRequest($"The period is day, week or month, and the offset 0 to {DeliveryWindowFactory.MaxOffset}.");
        return await Read(window);

        async Task<IResult> Read(DeliveryWindow span)
        {
            var configured = projects.All().Keys.ToList();
            var scope = scopes.For(user, Permissions.RunsRead, configured);
            var offered = await chips.OfAsync(scope.Only ?? configured, cancellationToken);
            var query = new DeliveryQuery(span, scope, scope.NarrowedTo(filter.Projects.ToList()), offered, filter, user);
            return Results.Ok(await reader.ReadAsync(query, cancellationToken));
        }
    }
}
