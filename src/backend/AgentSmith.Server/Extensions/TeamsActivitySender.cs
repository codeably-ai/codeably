using System.Text.Json.Nodes;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-06-d153a: what a Teams activity says about who sent it and where — a one-to-one chat with the bot
/// (conversationType personal, the only place the chat link is offered) and the sender's display name (from.name).
/// </summary>
internal static class TeamsActivitySender
{
    internal static bool IsPersonal(JsonNode activity) =>
        string.Equals(activity["conversation"]?["conversationType"]?.GetValue<string>(), "personal", StringComparison.Ordinal);

    /// <summary>2026-12-06-d153d: a personal chat is a direct message; a bot hears a channel or group chat only when mentioned.</summary>
    internal static AgentSmith.Server.Models.ChatEventKind KindOf(JsonNode activity) =>
        IsPersonal(activity) ? AgentSmith.Server.Models.ChatEventKind.DirectMessage : AgentSmith.Server.Models.ChatEventKind.Mention;

    internal static string? Name(JsonNode activity) => activity["from"]?["name"]?.GetValue<string>();

    /// <summary>2026-12-07-dce3b: the tenant the activity came from (channelData.tenant.id), which the bot's one-to-one
    /// chat with the sender is created in.</summary>
    internal static string? Tenant(JsonNode activity) => activity["channelData"]?["tenant"]?["id"]?.GetValue<string>();
}
