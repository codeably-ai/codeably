namespace AgentSmith.Contracts.Services;

/// <summary>
/// 2026-12-06-d153b: signs and checks the chat act assertion — the short-lived bearer chat's own MCP tool calls carry
/// for a linked person. The key is derived from the master key ring under its own label, never the personal token
/// hash key, so neither can stand in for the other.
/// </summary>
public interface IChatActSignature
{
    /// <summary>The payload's signature under the current master key, or null when no master key is configured.</summary>
    byte[]? Sign(byte[] payload);

    /// <summary>Whether the signature was made over this payload under the current or the previous master key.</summary>
    bool Verifies(byte[] payload, byte[] signature);
}
