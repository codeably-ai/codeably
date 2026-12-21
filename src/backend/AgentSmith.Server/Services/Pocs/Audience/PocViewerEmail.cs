using System.Net.Mail;
using AgentSmith.Infrastructure.Persistence.Models;

namespace AgentSmith.Server.Services.Pocs.Audience;

/// <summary>2026-12-20-7534e: a typed viewer email — trimmed and lower-cased when it is one address that fits the column, else
/// null.</summary>
internal static class PocViewerEmail
{
    public static string? Normalized(string? typed)
    {
        var email = typed?.Trim();
        if (string.IsNullOrEmpty(email) || email.Length > PersistenceLimits.IndexedString || email.Any(char.IsWhiteSpace)) return null;
        return MailAddress.TryCreate(email, out var address) && address.Address == email && address.Host.Contains('.', StringComparison.Ordinal)
            ? email.ToLowerInvariant() : null;
    }
}
