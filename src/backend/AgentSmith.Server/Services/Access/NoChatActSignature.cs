using AgentSmith.Contracts.Services;

namespace AgentSmith.Server.Services.Access;

/// <summary>
/// 2026-12-06-d153b: the chat act signature of a graph with no secret store — the CLI composition and the route-table
/// guard. It signs nothing and accepts nothing, so no chat act assertion exists there.
/// </summary>
internal sealed class NoChatActSignature : IChatActSignature
{
    public byte[]? Sign(byte[] payload) => null;

    public bool Verifies(byte[] payload, byte[] signature) => false;
}
