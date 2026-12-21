using AgentSmith.Contracts.Services;

namespace AgentSmith.Server.Services.Config;

/// <summary>
/// 2026-12-20-7534b: what one studio kind decides about a write beyond its store's validators, where only the caller is
/// known — fill in a default from the caller (<see cref="Prepare"/>), refuse an upsert (403, <see cref="Refuse"/>) or a
/// delete (409, <see cref="DeleteRefusal"/>) with the sentence naming why. Most kinds have none.
/// </summary>
internal sealed record EntityWriteRules<TEntity>(
    Func<HttpContext, IConfigStore, TEntity, TEntity> Prepare,
    Func<HttpContext, IConfigStore, TEntity, string?> Refuse,
    Func<HttpContext, string, Task<string?>> DeleteRefusal)
{
    public static EntityWriteRules<TEntity> None { get; } =
        new((_, _, entity) => entity, (_, _, _) => null, (_, _) => Task.FromResult<string?>(null));
}
