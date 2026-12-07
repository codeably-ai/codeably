namespace AgentSmith.Server.Services.FrontDesk;

/// <summary>2026-12-06-d153d: what the front desk says itself, in English, when no turn answers.</summary>
internal sealed class FrontDeskReplies
{
    public string NoAgent() =>
        "The chat front desk runs on the agent dialogue.admin_agent names, and this installation names none it knows. "
        + "An administrator picks one in Settings > Workflow > Dialogue.";

    public string Failed(string detail) => $"The front desk could not answer this time: {detail}";
}
