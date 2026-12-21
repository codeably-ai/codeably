namespace AgentSmith.Contracts.Data;

/// <summary>
/// 2026-12-20-7534c: who asks the data layer. An agent names its run, its PoC (a poc-build turn) or its project, and the
/// catalog id and provider of the agent running it, which the connection's approved_agents is checked against. An app
/// names the PoC and the person the guard-signed viewer token names — and nothing it says itself.
/// </summary>
public sealed record DataCaller(
    DataCallerKind Kind,
    string? RunId,
    long? PocId,
    string? Project,
    string? Principal,
    string? AgentId,
    string? AgentProvider = null,
    string? PersonName = null)
{
    public bool IsAgent => Kind == DataCallerKind.Agent;

    public static DataCaller Agent(string? runId, long? pocId, string? project, string? agentId, string? agentProvider) =>
        new(DataCallerKind.Agent, runId, pocId, project, null, agentId, agentProvider);

    public static DataCaller App(long pocId, string principal, string personName) =>
        new(DataCallerKind.App, null, pocId, null, principal, null, null, personName);
}
