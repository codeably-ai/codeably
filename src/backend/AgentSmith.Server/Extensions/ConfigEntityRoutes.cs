using AgentSmith.Application.Services.Admin;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Core.Services.Configuration;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Config;
using AgentSmith.Server.Services.Connections;
using Microsoft.AspNetCore.Mvc;
using static AgentSmith.Server.Services.Config.ConfigStudioWriteGuard;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// p0345: the config studio's per-catalog-entity CRUD — list, create, update by route
/// id, delete — generated once per entity type from one generic registration. Every
/// write runs through <see cref="ConfigStudioWriteGuard"/>, so referential integrity
/// failures raised by the store surface as 400 and a successful write bumps the epoch.
/// </summary>
internal static class ConfigEntityRoutes
{
    internal static WebApplication MapConfigEntityRoutes(this WebApplication app)
    {
        MapEntity<AgentEntity>(app, "agents", Permissions.ConfigRead, Permissions.ConfigWrite,
            s => s.GetAgents(), (s, e, by) => s.UpsertAgent(e, by), (s, id, by) => s.DeleteAgent(id, by),
            (e, id) => e with { Id = id }, e => e.Id);
        MapEntity<TrackerEntity>(app, "trackers", Permissions.ConfigRead, Permissions.ConfigWrite,
            s => s.GetTrackers(), (s, e, by) => s.UpsertTracker(e, by), (s, id, by) => s.DeleteTracker(id, by),
            (e, id) => e with { Id = id }, e => e.Id);
        MapEntity<RepoEntity>(app, "repos", Permissions.ConfigRead, Permissions.ConfigWrite,
            s => s.GetRepos(), (s, e, by) => s.UpsertRepo(e, by), (s, id, by) => s.DeleteRepo(id, by),
            (e, id) => e with { Id = id }, e => e.Id);
        MapEntity<ProjectEntity>(app, "projects", Permissions.ConfigRead, Permissions.ConfigWrite,
            s => s.GetProjects(), (s, e, by) => s.UpsertProject(e, by), (s, id, by) => s.DeleteProject(id, by),
            (e, id) => e with { Id = id }, e => e.Id, ConnectionWriteRules.Projects); // 2026-12-20-7534b: the owner rule
        // 2026-12-20-7534b: the connection catalogue — read with the configuration, written under connections.write.
        MapEntity<McpServerEntity>(app, "mcp-servers", Permissions.ConfigRead, Permissions.ConnectionsWrite,
            s => s.GetMcpServers(), (s, e, by) => s.UpsertMcpServer(e, by), (s, id, by) => s.DeleteMcpServer(id, by),
            (e, id) => e with { Id = id }, e => e.Id, ConnectionWriteRules.Connections);
        MapEntity<SecretEntity>(app, "secrets", Permissions.SecretsRead, Permissions.SecretsWrite,
            s => s.GetSecrets(), (s, e, by) => s.UpsertSecret(e, by), (s, id, by) => s.DeleteSecret(id, by),
            (e, id) => e with { Id = id }, e => e.Id);
        // p0345b: git-host connections (the p0281a discovery catalog) — the
        // entity connection-scoped project repo refs validate against.
        MapEntity<ConnectionEntity>(app, "connections", Permissions.ConfigRead, Permissions.ConfigWrite,
            s => s.GetConnections(), (s, e, by) => s.UpsertConnection(e, by), (s, id, by) => s.DeleteConnection(id, by),
            (e, id) => e with { Id = id }, e => e.Id);
        // 2026-10-01-7f7aa: design tools a project reads designs from.
        MapEntity<DesignSourceEntity>(app, "design-sources", Permissions.ConfigRead, Permissions.ConfigWrite,
            s => s.GetDesignSources(), (s, e, by) => s.UpsertDesignSource(e, by), (s, id, by) => s.DeleteDesignSource(id, by),
            (e, id) => e with { Id = id }, e => e.Id);

        return app;
    }

    private static void MapEntity<TEntity>(
        WebApplication app,
        string route,
        string read,
        string write,
        Func<IConfigStore, IReadOnlyList<TEntity>> getAll,
        Action<IConfigStore, TEntity, ChangeAttribution> upsert,
        Action<IConfigStore, string, ChangeAttribution> delete,
        Func<TEntity, string, TEntity> withId,
        Func<TEntity, string> idOf,
        EntityWriteRules<TEntity>? rules = null)
    {
        var basePath = $"/api/config/{route}";
        var decide = rules ?? EntityWriteRules<TEntity>.None;

        app.MapGet(basePath, (IConfigStore store) => Results.Ok(getAll(store))).Needs(read);

        app.MapPost(basePath, ([FromBody] TEntity entity, IConfigStore store,
                [FromServices] ConfigChangedSignal signal, HttpContext ctx) =>
            Upsert(ctx, store, signal, decide, decide.Prepare(ctx, store, entity), upsert)).Needs(write);

        app.MapPut(basePath + "/{id}", (string id, [FromBody] TEntity entity, IConfigStore store,
                [FromServices] ConfigChangedSignal signal, HttpContext ctx) =>
            Upsert(ctx, store, signal, decide, decide.Prepare(ctx, store, withId(entity, ConfigRouteId.Decode(id))), upsert)).Needs(write);

        app.MapDelete(basePath + "/{id}", async (string id, IConfigStore store,
                [FromServices] ConfigChangedSignal signal, HttpContext ctx) =>
        {
            // 2026-12-07-cadc: a delete that names no entity answers 404 before the guard runs, so no change
            // signal is raised for a delete that removed nothing; compared ordinal like the store's own lookup.
            var entityId = ConfigRouteId.Decode(id);
            if (!getAll(store).Any(e => string.Equals(idOf(e), entityId, StringComparison.Ordinal)))
                return (IResult)Results.NotFound(new { error = $"No {route} entry has the id '{entityId}'." });
            if (await decide.DeleteRefusal(ctx, entityId) is { } held) return Results.Conflict(new { error = held }); // 7534b
            return await GuardSignalingAsync(ctx, signal,
                () => { delete(store, entityId, Attribution(ctx)); return Results.NoContent(); });
        }).Needs(write);
    }

    private static Task<IResult> Upsert<TEntity>(HttpContext ctx, IConfigStore store, ConfigChangedSignal signal,
        EntityWriteRules<TEntity> decide, TEntity entity, Action<IConfigStore, TEntity, ChangeAttribution> upsert) =>
        decide.Refuse(ctx, store, entity) is { } refused
            ? Task.FromResult<IResult>(Results.Json(new { error = refused }, statusCode: StatusCodes.Status403Forbidden))
            : GuardSignalingAsync(ctx, signal, () => { upsert(store, entity, Attribution(ctx)); return Results.Ok(entity); });
}
