namespace AgentSmith.Server.Models;

/// <summary>2026-12-07-8c7f: the link code the page read from its address fragment, sent in a body.</summary>
public sealed record ChatLinkCodeRequest(string? Code);
