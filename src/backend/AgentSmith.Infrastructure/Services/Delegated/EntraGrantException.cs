namespace AgentSmith.Infrastructure.Services.Delegated;

/// <summary>2026-12-20-7534d: Entra refused a delegated exchange or could not be reached; <see cref="Error"/> is its OAuth
/// error code (invalid_grant: the refresh token or the person's consent is gone), the message its error_description.</summary>
public sealed class EntraGrantException(string error, string message, Exception? inner = null) : Exception(message, inner)
{
    public const string InvalidGrant = "invalid_grant";

    public string Error { get; } = error;

    public bool IsInvalidGrant => string.Equals(Error, InvalidGrant, StringComparison.Ordinal);
}
