namespace AgentSmith.Server.Services.FrontDesk;

/// <summary>2026-12-06-d153d: what the front desk says itself, in English, when no turn answers.</summary>
internal sealed class FrontDeskReplies
{
    public string NoAgent() =>
        "The chat front desk has no agent to run on yet. An administrator picks one in "
        + "Settings > Workflow > Dialogue > Admin assistant and chat front desk agent.";

    public string Failed(string detail) => $"The front desk could not answer this time: {detail}";
}
