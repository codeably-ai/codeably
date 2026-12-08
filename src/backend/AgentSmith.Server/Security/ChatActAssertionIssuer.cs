using AgentSmith.Contracts.Services;

namespace AgentSmith.Server.Security;

/// <summary>
/// 2026-12-06-d153b: mints the bearer chat's own MCP tool calls carry for a linked person — the token id their link
/// names, valid for <see cref="Lifetime"/> from now. The route builds the principal from that token's stored record,
/// so what the call may do is exactly what the person's token may do at that moment.
/// </summary>
internal sealed class ChatActAssertionIssuer(IChatActSignature signature, TimeProvider clock)
{
    /// <summary>How long an assertion is accepted: one loopback call, nothing longer (ratified 2026-12-07).</summary>
    internal static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(60); // not a limit: the scheme's ratified lifetime

    /// <summary>The Authorization header value for this token id, or null when no master key can sign it.</summary>
    public string? AuthorizationFor(string tokenId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tokenId);
        var expires = clock.GetUtcNow().Add(Lifetime).ToUnixTimeSeconds();
        return signature.Sign(ChatActAssertionText.Payload(tokenId, expires)) is { } signed
            ? $"Bearer {new ChatActAssertionText(tokenId, expires, signed).Reveal()}"
            : null;
    }
}
