namespace AgentSmith.Infrastructure.Persistence.Entities;

/// <summary>
/// 2026-12-14-666cb: a link that serves one sketch version without sign-in. The token is stored as it is: it grants the
/// read of one page this database already holds, and keeping it lets the link be copied again. The version is its mock
/// set (<see cref="SetId"/>), so the link keeps showing that version whatever is written after it. A revoked share, or
/// one whose version is gone, resolves to nothing. <see cref="EntityBase.CreatedAt"/> is when it was shared.
/// </summary>
public sealed class SketchShare : EntityBase
{
    public long Id { get; set; }

    public string Token { get; set; } = string.Empty;

    public string SessionId { get; set; } = string.Empty;

    public string SetId { get; set; } = string.Empty;

    public string CreatedBy { get; set; } = string.Empty;

    public DateTimeOffset? RevokedAt { get; set; }

    public string? RevokedBy { get; set; }
}
