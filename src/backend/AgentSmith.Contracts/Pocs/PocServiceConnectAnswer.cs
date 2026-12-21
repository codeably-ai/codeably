namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-21-0b32: what one TCP connect saw — Answered (the connection was taken), Blocked (refused or no answer
/// in time) or NoDns (the name did not resolve: codeably runs where the cluster's names do not).</summary>
public enum PocServiceConnectAnswer
{
    Answered,
    Blocked,
    NoDns,
}
