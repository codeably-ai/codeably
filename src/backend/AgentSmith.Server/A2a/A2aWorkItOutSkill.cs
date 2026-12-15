namespace AgentSmith.Server.A2a;

/// <summary>2026-12-15-4d80a: the card's one skill — a Work it out conversation, how a draft is decided and where it opens.</summary>
internal static class A2aWorkItOutSkill
{
    public static A2aAgentSkill Skill { get; } = new("work-it-out", "Work it out",
        "A conversation that works a change, a bug or an idea out into a draft — a spec, an epic, tickets or a bug report — "
        + "and files it once approved. A task is the conversation: it rests in input-required whenever codeably waits for "
        + "an answer. Decide an offered draft with a data part {\"decide\": {\"proposalId\", \"decision\": \"approve\" or "
        + "\"reject\"}}; open on a project with metadata.project.",
        ["requirements", "specification", "tickets", "planning", "software"],
        ["Add a dark mode to the settings page.", "The export button fails for files over 10 MB; write it up as a bug."]);
}
