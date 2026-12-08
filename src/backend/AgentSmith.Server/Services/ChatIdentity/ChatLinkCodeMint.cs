using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.ChatIdentity;

/// <summary>
/// 2026-12-06-d153a: mints link codes and hashes them. A code is 32 random bytes, base64url — unguessable, so a plain
/// SHA-256 is enough to keep a copied table from naming a usable code; the code itself is stored nowhere.
/// </summary>
internal sealed class ChatLinkCodeMint
{
    private const int CodeBytes = 32; // not a limit: a 256-bit code

    public ChatLinkCodeText Mint()
    {
        var code = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(CodeBytes));
        return new ChatLinkCodeText(code, HashOf(code));
    }

    public string HashOf(string code) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(code)));
}
