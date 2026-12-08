using System.Security.Cryptography;

namespace AgentSmith.Application.Services.Pocs.Database;

/// <summary>2026-12-07-77d3b: a new PoC login's password — 32 ASCII letters and digits from the system's random source,
/// holding a lower-case letter, an upper-case letter and a digit, so a database that enforces complexity takes it.</summary>
public sealed class PocDatabasePasswordMint
{
    public const int Length = 32; // not a limit: the strength of a minted password, bounding no input
    private const string Alphabet = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

    public string Mint()
    {
        while (true)
        {
            var password = RandomNumberGenerator.GetString(Alphabet, Length);
            if (password.Any(char.IsAsciiLetterLower) && password.Any(char.IsAsciiLetterUpper) && password.Any(char.IsAsciiDigit))
                return password;
        }
    }
}
