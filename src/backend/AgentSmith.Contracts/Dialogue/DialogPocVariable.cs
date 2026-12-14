using System.Text.Json.Serialization;

namespace AgentSmith.Contracts.Dialogue;

/// <summary>2026-12-14-666cd: the PoC variable a question asks for — its name and whether it is a secret. Its only answer is
/// the fixed text PocVariableAnswer gives once the PoC holds it.</summary>
public sealed record DialogPocVariable(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("secret")] bool Secret);
