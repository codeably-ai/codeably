namespace AgentSmith.Infrastructure.Persistence.Services.PocDatabases;

/// <summary>2026-12-07-77d3b: a PoC login's password is ASCII letters and digits only, so it is safe as a SQL literal and
/// in DB_URL without escaping; anything else is refused before it reaches the database.</summary>
internal static class PocDatabasePasswordRule
{
    internal static void Guard(string password)
    {
        if (string.IsNullOrEmpty(password) || !password.All(char.IsAsciiLetterOrDigit))
            throw new ArgumentException("A PoC database password must be ASCII letters and digits only.", nameof(password));
    }
}
