namespace AgentSmith.Contracts.Commands;

/// <summary>2026-12-06-d153d: the keys of a chat front-desk turn — seeded by the server, never checkpointed.</summary>
public static partial class ContextKeys
{
    /// <summary>The <see cref="Models.FrontDeskReplySlot"/> the front desk's reply is collected into.</summary>
    public const string FrontDeskReplySlot = "FrontDeskReplySlot";

    /// <summary>The thread's front-desk exchange so far and the message this turn answers (<see cref="Models.FrontDeskExchange"/>).</summary>
    public const string FrontDeskExchange = "FrontDeskExchange";

    /// <summary>The server's record of who wrote the message and where — the person the read tools run as.</summary>
    public const string FrontDeskCaller = "FrontDeskCaller";
}
