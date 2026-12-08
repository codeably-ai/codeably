using System.Text.Json.Nodes;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Extensions;

internal static class SlackPayloadExtractor
{
    internal static (string text, string userId, string channelId, string? threadId)
        ExtractEventFields(JsonNode json)
    {
        var eventNode = json["event"];
        var eventType = eventNode?["type"]?.GetValue<string>();

        if (eventType != "message" && eventType != "app_mention")
            return (string.Empty, string.Empty, string.Empty, null);

        if (!string.IsNullOrWhiteSpace(eventNode?["bot_id"]?.GetValue<string>()))
            return (string.Empty, string.Empty, string.Empty, null);

        var rawText = eventNode?["text"]?.GetValue<string>() ?? string.Empty;
        if (IsMentionCopy(json)) return (string.Empty, string.Empty, string.Empty, null);
        var text = StripMention(rawText);
        var userId = eventNode?["user"]?.GetValue<string>() ?? string.Empty;
        var channelId = eventNode?["channel"]?.GetValue<string>() ?? string.Empty;
        // A reply carries thread_ts; a root message's own ts anchors a new thread. 2026-12-06-d153b: a direct message is
        // one thread keyed by its channel, answered at the top level — every message in it is one conversation.
        var threadId = IsDirectMessage(json)
            ? channelId
            : eventNode?["thread_ts"]?.GetValue<string>() ?? eventNode?["ts"]?.GetValue<string>();

        return (text, userId, channelId, threadId);
    }

    /// <summary>2026-12-06-d153d: how the message reached the bot — a direct message, a mention, or a channel message.</summary>
    internal static ChatEventKind KindOf(JsonNode json) =>
        IsDirectMessage(json) ? ChatEventKind.DirectMessage
        : json["event"]?["type"]?.GetValue<string>() == "app_mention" ? ChatEventKind.Mention
        : ChatEventKind.ChannelMessage;

    /// <summary>
    /// 2026-12-06-d153d: Slack sends a mention in a channel twice, as app_mention and as a message; the message copy is
    /// dropped, so a mention is taken once. The bot's own user id is the authorization the event was delivered for;
    /// without one no copy can be told apart.
    /// </summary>
    internal static bool IsMentionCopy(JsonNode json)
    {
        var eventNode = json["event"];
        if (eventNode?["type"]?.GetValue<string>() != "message" || IsDirectMessage(json)) return false;
        var text = eventNode["text"]?.GetValue<string>() ?? string.Empty;
        return json["authorizations"]?.AsArray().Select(a => a?["user_id"]?.GetValue<string>()).OfType<string>()
            .Any(bot => text.Contains($"<@{bot}>", StringComparison.Ordinal)) == true;
    }

    /// <summary>2026-12-06-d153a: whether the event is a direct message to the app — Slack's channel_type im.</summary>
    internal static bool IsDirectMessage(JsonNode json) =>
        string.Equals(json["event"]?["channel_type"]?.GetValue<string>(), "im", StringComparison.Ordinal);

    internal static (string channelId, string? questionId, string answer) ExtractInteractionFields(JsonNode json)
    {
        var channelId = json["channel"]?["id"]?.GetValue<string>() ?? string.Empty;
        var actionId = json["actions"]?[0]?["action_id"]?.GetValue<string>() ?? string.Empty;

        var separatorIndex = actionId.LastIndexOf(':');
        if (separatorIndex < 0) return (channelId, null, string.Empty);

        var questionId = actionId[..separatorIndex];
        // 2026-12-06-d153e: the button's value is its answer; the action id's tail stands in where a button has none.
        var answer = json["actions"]?[0]?["value"] is JsonValue value && value.TryGetValue<string>(out var given)
            ? given
            : actionId[(separatorIndex + 1)..];

        return (channelId, questionId, answer);
    }

    private static string StripMention(string text)
    {
        var trimmed = text.Trim();
        if (!trimmed.StartsWith("<@", StringComparison.Ordinal)) return trimmed;

        var end = trimmed.IndexOf('>', 2);
        return end >= 0 ? trimmed[(end + 1)..].TrimStart() : trimmed;
    }
}
