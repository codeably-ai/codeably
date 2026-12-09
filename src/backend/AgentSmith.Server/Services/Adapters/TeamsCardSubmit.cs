using System.Text.Json.Nodes;

namespace AgentSmith.Server.Services.Adapters;

/// <summary>
/// 2026-12-08-9ac8: a click on a codeably card's Action.Submit button. In a conversation Teams delivers it as a
/// <c>message</c> activity whose <c>value</c> holds the button's data ({questionId, answer}) merged with the card's
/// inputs, and usually no text — the same object an invoke carries, so both go to <see cref="TeamsInteractionHandler"/>.
/// </summary>
internal static class TeamsCardSubmit
{
    /// <summary>The activity's value when it carries a questionId, as every codeably card's data does; else null.</summary>
    public static JsonObject? Of(JsonNode activity) =>
        activity["value"] is JsonObject value && value["questionId"] is JsonValue ? value : null;
}
