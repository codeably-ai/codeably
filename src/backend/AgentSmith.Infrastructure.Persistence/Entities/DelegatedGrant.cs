namespace AgentSmith.Infrastructure.Persistence.Entities;

/// <summary>
/// 2026-12-20-7534d: one person's grant over one delegated connection — what they connected, with which scopes, when, when
/// it was last used and whether it still works (<see cref="DelegatedGrantStates"/>). Its refresh token is a stored secret
/// under SecretScope.Delegated(Id), never a column here.
/// </summary>
public sealed class DelegatedGrant : EntityBase
{
    public long Id { get; set; }

    /// <summary>The person's sub.</summary>
    public string Principal { get; set; } = string.Empty;

    /// <summary>The connection's catalog name.</summary>
    public string Connection { get; set; } = string.Empty;

    /// <summary>The scopes the authority granted, space separated.</summary>
    public string Scopes { get; set; } = string.Empty;

    public long GrantedAtTicks { get; set; }

    public long? LastUsedAtTicks { get; set; }

    /// <summary>live | expired.</summary>
    public string State { get; set; } = DelegatedGrantStates.Live;
}
