using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Services.Config;

namespace AgentSmith.Server.Services.Connections;

/// <summary>
/// 2026-12-20-7534b: the studio's rules for the connection catalogue — a connection naming no owner is owned by whoever
/// creates it, and one a PoC holds is not deleted; a project write that adds connections follows
/// <see cref="ConnectionOwnerRule"/>.
/// </summary>
internal static class ConnectionWriteRules
{
    public static EntityWriteRules<McpServerEntity> Connections { get; } = new(
        (ctx, store, entity) => entity.Owner is null && !store.GetMcpServers().Any(c => ConfigNames.AreSame(c.Id, entity.Id))
            ? entity with { Owner = ConnectionGrants.OwnerOf(ctx.User) } : entity,
        (_, _, _) => null,
        (ctx, id) => ctx.RequestServices.GetRequiredService<ConnectionHoldRefusal>().RefusalAsync([id], ctx.RequestAborted));

    public static EntityWriteRules<ProjectEntity> Projects { get; } = new(
        (_, _, entity) => entity,
        (ctx, store, entity) => entity.McpServers is { } after
            ? ProjectRefusal(ctx, store, entity.Id, after) : null,
        (_, _) => Task.FromResult<string?>(null));

    private static string? ProjectRefusal(HttpContext ctx, IConfigStore store, string project, IReadOnlyList<string> after)
    {
        var grant = ctx.RequestServices.GetRequiredService<IConnectionGrants>().Of(ctx.User);
        var before = store.GetProjects().FirstOrDefault(p => ConfigNames.AreSame(p.Id, project))?.McpServers ?? [];
        return ConnectionOwnerRule.Refusal(store.GetMcpServers(), grant.Principal, grant.MayWrite, before, after);
    }
}
