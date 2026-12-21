using System.Text;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Server.Services.Pocs.SignIn;

/// <summary>
/// 2026-12-20-7534a: a PoC sign-in code as stored — an HMAC under the master-key derived signing key, over a payload
/// labelled apart from every other use of that key, so a copied table names no usable code and no other signed thing.
/// </summary>
internal sealed class PocSignInCodeHashes(IChatActSignature signature)
{
    private const string Label = "codeably-poc-sign-in-code/v1";

    /// <summary>Lower-case hex of the code's HMAC; null when no master key can sign.</summary>
    public string? HashOf(string code)
    {
        ArgumentNullException.ThrowIfNull(code);
        return signature.Sign(Encoding.UTF8.GetBytes($"{Label}\n{code}")) is { } mac ? Convert.ToHexStringLower(mac) : null;
    }
}
