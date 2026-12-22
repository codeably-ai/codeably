using AgentSmith.Contracts.Models;

namespace AgentSmith.Server.Services.Connections.Mail;

/// <summary>2026-12-21-09b1a: an app-only Graph token, in a redacting holder, with the roles it carries, or why there is none.</summary>
internal sealed record MailAppToken(SecretInput? Token, IReadOnlyList<string> Roles, string? Refusal)
{
    public static MailAppToken Refused(string why) => new(null, [], why);
}
