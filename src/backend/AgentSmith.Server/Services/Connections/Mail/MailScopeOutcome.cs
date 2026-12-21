using AgentSmith.Contracts.Data;

namespace AgentSmith.Server.Services.Connections.Mail;

/// <summary>2026-12-21-09b1a: a scope Test as stored, and the sentence saying why when it is not scoped.</summary>
internal sealed record MailScopeOutcome(ConnectionScopeTestRecord Test, string? Reason);
