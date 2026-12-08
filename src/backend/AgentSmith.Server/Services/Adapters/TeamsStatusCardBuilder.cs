using System.Text.Json.Nodes;

namespace AgentSmith.Server.Services.Adapters;

/// <summary>
/// Builds Adaptive Cards for status messages (info, answered).
/// </summary>
public sealed class TeamsStatusCardBuilder
{
    public JsonObject BuildInfo(string title, string text)
    {
        var body = new JsonArray
        {
            AdaptiveCardPrimitives.TextBlock($"\u2139\ufe0f **{title}**", "medium", "bolder"),
            AdaptiveCardPrimitives.TextBlock(text, "small"),
        };
        return AdaptiveCardPrimitives.WrapCard(body);
    }

    public JsonObject BuildAnswered(string questionText, string answer)
    {
        var emoji = answer.Equals("yes", StringComparison.OrdinalIgnoreCase)
                    || answer.Equals("approve", StringComparison.OrdinalIgnoreCase)
            ? "\u2705" : "\u274c";

        var body = new JsonArray
        {
            AdaptiveCardPrimitives.TextBlock($"\ud83d\udcad **{questionText}**", "medium"),
            AdaptiveCardPrimitives.TextBlock($"{emoji} Answered: **{answer}**", "small"),
        };
        return AdaptiveCardPrimitives.WrapCard(body);
    }
}
