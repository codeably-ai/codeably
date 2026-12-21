namespace AgentSmith.Server.Services.Connections.Requests;

/// <summary>2026-12-21-09b1b: an admin's PowerShell steps, or the sentence why none could be written.</summary>
internal sealed record RequestSteps(string? Text, string? Refusal)
{
    public static RequestSteps Refused(string why) => new(null, why);
}
