using System.Security.Cryptography;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;

namespace AgentSmith.Infrastructure.Persistence.Services.Secrets;

/// <summary>
/// 2026-12-15-4d80c: one scoped stored secret opened under the key that wrapped it, or why it does not open — the PoC
/// variables' rule (2026-11-23-933dg), shared with the A2A webhooks' values. <paramref name="failure"/> carries the
/// cryptographic error a caller may log; a row is never opened under another key.
/// </summary>
public static class StoredSecretOpener
{
    public static string? Open(
        MasterKeyRing keys, SecretEnvelope envelope, StoredSecret row, out string? reason, out CryptographicException? failure)
    {
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentNullException.ThrowIfNull(envelope);
        ArgumentNullException.ThrowIfNull(row);
        (reason, failure) = (null, null);
        if (keys.Find(row.KeyId) is not { } key)
        {
            reason = keys.Current is null ? "no master key is configured" : $"the master key {row.KeyId} that wrapped it is neither the current nor the previous one";
            return null;
        }
        try
        {
            return envelope.Open(StoredSecretNames.Envelope(row), StoredSecretRepository.Sealed(row), key);
        }
        catch (CryptographicException ex)
        {
            (reason, failure) = ("it did not open under its key (tampered or wrapped by another key)", ex);
            return null;
        }
    }
}
