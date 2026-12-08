using System.Security.Cryptography;
using System.Text;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Infrastructure.Persistence.Services.Secrets;

/// <summary>
/// 2026-12-06-d153b: HMAC-SHA256 under a key HKDF-derived from a master key with the label 'as-chat-act/v1' — apart
/// from the personal token hash key ('as-pat/v1'), so a stored token hash can never sign an assertion. A signature is
/// compared in constant time against the current key and, during a rotation, the previous one.
/// </summary>
public sealed class ChatActSignature(MasterKeyRing keys) : IChatActSignature
{
    private const string Info = "as-chat-act/v1";
    private const int KeyBytes = 32; // not a limit: HMAC-SHA256 key size

    public byte[]? Sign(byte[] payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        return keys.Current is { } master ? Mac(master.Key, payload) : null;
    }

    public bool Verifies(byte[] payload, byte[] signature)
    {
        ArgumentNullException.ThrowIfNull(payload);
        ArgumentNullException.ThrowIfNull(signature);
        return Matches(keys.Current, payload, signature) | Matches(keys.Previous, payload, signature);
    }

    private static bool Matches(MasterKey? master, byte[] payload, byte[] signature)
    {
        if (master is null) return false;
        var computed = Mac(master.Key, payload);
        try
        {
            return CryptographicOperations.FixedTimeEquals(computed, signature);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(computed);
        }
    }

    private static byte[] Mac(byte[] masterKey, byte[] payload)
    {
        var key = HKDF.DeriveKey(HashAlgorithmName.SHA256, masterKey, KeyBytes, info: Encoding.UTF8.GetBytes(Info));
        try
        {
            return HMACSHA256.HashData(key, payload);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }
}
