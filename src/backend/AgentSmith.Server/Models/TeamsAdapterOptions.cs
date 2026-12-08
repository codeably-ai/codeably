namespace AgentSmith.Server.Models;

/// <summary>
/// Configuration for TeamsAdapter. The app and tenant ids are identifiers, read from the environment at composition.
/// 2026-11-18-9ae8: the app password is read through the reader on every access (the server's is
/// ICredentialResolver.Named); the bot token cached from it lives until it expires. An assigned value wins.
/// 2026-12-08-48ab: TEAMS_APP_TYPE picks the token authority (TeamsAppType).
/// </summary>
public sealed class TeamsAdapterOptions(Func<string, string?> read)
{
    public const string AppPasswordVariable = "TEAMS_APP_PASSWORD";
    public const string AppTypeVariable = "TEAMS_APP_TYPE";
    public const string TenantIdVariable = "TEAMS_TENANT_ID";

    private string? _appPassword;

    public TeamsAdapterOptions() : this(_ => null) { }

    public string AppId { get; set; } = string.Empty;

    public string AppPassword
    {
        get => _appPassword ?? read(AppPasswordVariable) ?? string.Empty;
        set => _appPassword = value;
    }

    public string TenantId { get; set; } = string.Empty;

    /// <summary>2026-12-08-48ab: TEAMS_APP_TYPE as it was set; empty means MultiTenant.</summary>
    public string AppTypeSetting { get; set; } = string.Empty;

    /// <summary>2026-12-08-48ab: the app type TEAMS_APP_TYPE names, case-insensitive; null when it names none.</summary>
    public TeamsAppType? AppType => string.IsNullOrWhiteSpace(AppTypeSetting)
        ? TeamsAppType.MultiTenant
        : Enum.GetValues<TeamsAppType>().Cast<TeamsAppType?>()
            .FirstOrDefault(type => string.Equals(type.ToString(), AppTypeSetting.Trim(), StringComparison.OrdinalIgnoreCase));
}
