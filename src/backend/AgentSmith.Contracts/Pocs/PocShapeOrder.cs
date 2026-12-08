namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-07-77d3f: what shape_poc asked for — the conversation, the PoC's title and address, where it keeps its
/// data (PocDatabaseKinds), whether people sign in (<see cref="PocShapeChoices"/>), its look, and the target when several
/// are configured.</summary>
public sealed record PocShapeOrder(
    string ConversationId, string Title, string Address, string DatabaseKind, bool SignIn, string Look, string? Target);
