namespace AgentSmith.Server.Models;

/// <summary>2026-12-06-d153b: what a tool call made from chat came to.</summary>
public enum ChatToolOutcome
{
    Done,
    /// <summary>The conversation is someone else's: the route refused the person as its owner.</summary>
    NotOwner,
    Refused,
    /// <summary>The installation serves no MCP tools (the dashboard API is off).</summary>
    Unavailable,
}

/// <summary>2026-12-06-d153b: a tool call's outcome and, when refused, the route's own words.</summary>
public sealed record ChatToolAnswer(ChatToolOutcome Outcome, string Detail = "")
{
    public static ChatToolAnswer Done { get; } = new(ChatToolOutcome.Done);

    public static ChatToolAnswer Unavailable { get; } = new(ChatToolOutcome.Unavailable);
}
