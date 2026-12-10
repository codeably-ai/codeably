namespace AgentSmith.Contracts.Models;

/// <summary>
/// 2026-12-10-0e50d: what a found JSON Web Token says about its own lifetime, read from its payload without checking
/// the signature. A long-lived or never-expiring token is the credential nobody rotates.
/// </summary>
public sealed record TokenLifetime(bool Readable, DateTimeOffset? IssuedAt, DateTimeOffset? ExpiresAt)
{
    public static TokenLifetime Unreadable { get; } = new(false, null, null);

    public string Describe()
    {
        if (!Readable) return "JWT payload not readable";
        var issued = IssuedAt is { } i ? $"issued {i:yyyy-MM-dd}" : "issue date not stated";
        if (ExpiresAt is not { } e) return $"JWT {issued}, expires never";
        var lifetime = IssuedAt is { } start ? $" (lifetime {(int)(e - start).TotalDays} days)" : string.Empty;
        return $"JWT {issued}, expires {e:yyyy-MM-dd}{lifetime}";
    }
}
