namespace AgentSmith.Infrastructure.Persistence.Entities;

/// <summary>
/// 2026-12-15-4d80c: a webhook an A2A client registered on a task (a Work it out conversation): where the server POSTs the
/// task's updates and the scheme of its Authorization header. The credentials and the token are not here: they sit in the
/// secret vault under 'a2a-push:{Id}', so the master key re-wrap covers them. <see cref="ConfigId"/> is the id the client
/// names it by, unique within its conversation and registrant. The row belongs to one conversation (<see cref="SessionId"/>)
/// and goes with it: a dialog id reopened as a new conversation starts with none.
/// <see cref="Registrant"/> is the principal who registered it (the 'sub' the ownership code keys on): only they see it,
/// and only a watch holding their credential posts to it.
/// </summary>
public sealed class A2aPushConfig : EntityBase
{
    public long Id { get; set; }

    public string ConfigId { get; set; } = string.Empty;

    public string SessionId { get; set; } = string.Empty;

    public string DialogId { get; set; } = string.Empty;

    public string Url { get; set; } = string.Empty;

    public string? AuthScheme { get; set; }

    public string Registrant { get; set; } = string.Empty;
}
