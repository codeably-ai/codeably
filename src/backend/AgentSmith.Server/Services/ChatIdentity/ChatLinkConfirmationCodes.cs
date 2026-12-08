using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Server.Services.ChatIdentity;

/// <summary>
/// 2026-12-07-8c7f: the six-digit code a link's confirmation shows and its chat account types. Six digits are a million
/// candidates, which a plain hash in a copied table would give away; the code is kept as an HMAC under the master-key
/// derived chat key instead, over a payload labelled apart from a chat act assertion's and bound to its link code.
/// </summary>
internal sealed partial class ChatLinkConfirmationCodes(IChatActSignature signature)
{
    private const string Label = "codeably-chat-link-confirmation/v1";
    private const int Candidates = 1_000_000; // not a limit: six decimal digits

    public string Mint() => RandomNumberGenerator.GetInt32(Candidates).ToString("D6", CultureInfo.InvariantCulture);

    /// <summary>Lower-case hex of the code's HMAC for this link code; null when no master key can sign.</summary>
    public string? HashOf(string codeHash, string digits) =>
        signature.Sign(Payload(codeHash, digits)) is { } mac ? Convert.ToHexStringLower(mac) : null;

    /// <summary>Whether the digits are the code the stored hash was made of, compared in constant time.</summary>
    public bool Matches(string codeHash, string digits, string storedHash) =>
        signature.Verifies(Payload(codeHash, digits), Convert.FromHexString(storedHash));

    /// <summary>The six digits a chat message is, or null: one space or dash may split them, and Slack's phone
    /// number wrapper (<c>&lt;tel:…|…&gt;</c>) is read through.</summary>
    public string? Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var trimmed = text.Trim();
        if (TelWrapper().Match(trimmed) is { Success: true } tel) trimmed = tel.Groups[1].Value.Trim();
        return Code().Match(trimmed) is { Success: true } code ? code.Groups[1].Value + code.Groups[2].Value : null;
    }

    private static byte[] Payload(string codeHash, string digits) => Encoding.UTF8.GetBytes($"{Label}\n{codeHash}\n{digits}");

    [GeneratedRegex(@"^<tel:[^|>]*\|([^>]*)>$")]
    private static partial Regex TelWrapper();

    [GeneratedRegex(@"^(\d{3})[ \-]?(\d{3})$")]
    private static partial Regex Code();
}
