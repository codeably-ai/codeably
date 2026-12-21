using AgentSmith.Server.Services.Pocs.Import;

namespace AgentSmith.Server.Services.Connections.Delegated;

/// <summary>2026-12-21-09b1b: what Allow ended with — a refusal, or the consent recorded and whether the first read found the
/// mailbox refused to the person (403 ErrorAccessDenied), which offers Request access.</summary>
internal sealed record DelegatedConsentOutcome(PocRefusal? Refusal, bool MailboxRefused = false);
