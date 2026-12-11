namespace AgentSmith.Server.Mcp.Talk;

/// <summary>2026-12-06-9801c: what the work-it-out endpoint's server tells a client at initialize.</summary>
internal static class TalkInstructions
{
    internal const string Text =
        "codeably turns a request in plain language into software work for the projects it is set up with. talk holds a "
        + "Work it out conversation with it: describe a change, a bug or an idea, and codeably reads the project's code and "
        + "tickets, asks what it needs to know, and drafts a spec, an epic, tickets or a bug report. When it offers a draft, "
        + "talk answers with a proposal id; decide approve files the work in the project's tracker, where codeably can "
        + "build it. Start with a project and a message, then go on with the conversation id talk returns. A turn can take "
        + "a few minutes: when talk says it is still running, call it again with the conversation id alone. When no turn "
        + "runs for a message, because one is already running, the conversation is closed, a person took it over in the "
        + "dashboard or the turn failed, talk says "
        + "so and why.";
}
