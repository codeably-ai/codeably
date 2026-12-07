using System.Buffers.Text;
using System.Globalization;
using System.Text;

namespace AgentSmith.Server.Security;

/// <summary>
/// 2026-12-06-d153b: the chat act assertion as presented — <c>codeably_act_{tokenId}_{expires}_{signature}</c>: the
/// linked personal token's id, the expiry in Unix seconds and an HMAC over both, base64url. It carries no secret of the
/// token; whoever holds the signing key can mint one, which is this server alone. The prefix is what the policy scheme
/// forwards by, beside the personal token's own.
/// </summary>
internal sealed record ChatActAssertionText(string TokenId, long Expires, byte[] Signature)
{
    internal const string Prefix = "codeably_act_";
    internal const string Scheme = "ChatActAssertion";
    private const string Label = "codeably-chat-act/v1";

    /// <summary>Whether a presented credential claims to be a chat act assertion at all.</summary>
    internal static bool Claims(string token) => token.StartsWith(Prefix, StringComparison.Ordinal);

    /// <summary>The bytes the signature covers.</summary>
    internal static byte[] Payload(string tokenId, long expires) =>
        Encoding.UTF8.GetBytes($"{Label}\n{tokenId}\n{expires.ToString(CultureInfo.InvariantCulture)}");

    /// <summary>The fields of a well-formed assertion, or null.</summary>
    internal static ChatActAssertionText? Parse(string token)
    {
        if (!Claims(token)) return null;
        var parts = token[Prefix.Length..].Split('_', 3); // the signature is base64url, which may hold '_'
        if (parts.Length != 3 || parts[0].Length == 0 || !Base64Url.IsValid(parts[2])) return null;
        return long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var expires)
            ? new ChatActAssertionText(parts[0], expires, Base64Url.DecodeFromChars(parts[2]))
            : null;
    }

    /// <summary>The bearer value.</summary>
    internal string Reveal() =>
        $"{Prefix}{TokenId}_{Expires.ToString(CultureInfo.InvariantCulture)}_{Base64Url.EncodeToString(Signature)}";

    public override string ToString() => $"{Prefix}{TokenId}_{Expires}_…";
}
