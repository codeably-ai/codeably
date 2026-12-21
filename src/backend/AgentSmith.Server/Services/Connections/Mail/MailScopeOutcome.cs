using AgentSmith.Contracts.Data;

namespace AgentSmith.Server.Services.Connections.Mail;

/// <summary>2026-12-21-09b1a: a scope Test as stored, and the sentence saying why when it is not scoped. Review fix
/// 2026-12-21: <see cref="Clashed"/> when a concurrent Test of the connection was stored instead of this one.</summary>
internal sealed record MailScopeOutcome(ConnectionScopeTestRecord Test, string? Reason, bool Clashed = false);
