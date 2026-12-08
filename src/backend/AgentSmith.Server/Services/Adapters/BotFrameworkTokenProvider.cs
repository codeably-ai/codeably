using System.Text.Json.Nodes;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.Adapters;

/// <summary>
/// Acquires and caches OAuth tokens for the Bot Framework REST API.
/// Tokens are refreshed 60 seconds before expiry.
/// 2026-12-08-48ab: the authority follows TEAMS_APP_TYPE: botframework.com for a multi-tenant bot, the bot's own
/// directory (TEAMS_TENANT_ID) for a single-tenant one. A setting that names neither fails the request with one line.
/// </summary>
public sealed class BotFrameworkTokenProvider(
    HttpClient httpClient,
    TeamsAdapterOptions options)
{
    private const string MultiTenantAuthority = "botframework.com";

    private string? _cachedToken;
    private DateTimeOffset _tokenExpiry;
    private readonly SemaphoreSlim _lock = new(1, 1);

    public async Task<string> GetTokenAsync(CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_cachedToken is not null && DateTimeOffset.UtcNow < _tokenExpiry)
                return _cachedToken;

            var tokenUrl = TokenUrl(options);

            var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = options.AppId,
                ["client_secret"] = options.AppPassword,
                ["scope"] = "https://api.botframework.com/.default",
            });

            using var response = await httpClient.PostAsync(tokenUrl, content, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException(Refusal(options, tokenUrl, (int)response.StatusCode, body));

            var json = JsonNode.Parse(body);

            _cachedToken = json?["access_token"]?.GetValue<string>()
                           ?? throw new InvalidOperationException("No access_token in response");
            var expiresIn = json?["expires_in"]?.GetValue<int>() ?? 3600;
            _tokenExpiry = DateTimeOffset.UtcNow.AddSeconds(expiresIn - 60);

            return _cachedToken;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>2026-12-08-48ab: the token endpoint for the bot's app type, or one line saying which setting is wrong.</summary>
    public static string TokenUrl(TeamsAdapterOptions options)
    {
        if (SettingProblem(options) is { } problem)
            throw new InvalidOperationException(problem);
        var authority = options.AppType == TeamsAppType.SingleTenant ? options.TenantId.Trim() : MultiTenantAuthority;
        return $"https://login.microsoftonline.com/{Uri.EscapeDataString(authority)}/oauth2/v2.0/token";
    }

    /// <summary>2026-12-08-48ab: why TEAMS_APP_TYPE and TEAMS_TENANT_ID name no token authority, or null when they do.</summary>
    public static string? SettingProblem(TeamsAdapterOptions options) => options.AppType switch
    {
        TeamsAppType.MultiTenant => null,
        TeamsAppType.SingleTenant when !string.IsNullOrWhiteSpace(options.TenantId) => null,
        TeamsAppType.SingleTenant =>
            $"{TeamsAdapterOptions.AppTypeVariable}=SingleTenant needs {TeamsAdapterOptions.TenantIdVariable}: set it to the " +
            "Directory (tenant) ID of the bot's app registration.",
        _ => $"{TeamsAdapterOptions.AppTypeVariable}='{options.AppTypeSetting}' is not an app type codeably knows: set " +
             $"{string.Join(" or ", Enum.GetNames<TeamsAppType>())}, as the bot's Azure Bot resource shows under Type of App.",
    };

    /// <summary>
    /// 2026-12-08-48ab: the token endpoint's refusal as one line: status, the AADSTS error and the first line of its
    /// description (the request's secret is never part of the answer). A multi-tenant request refused because the app is
    /// registered in one directory names the setting that fixes it.
    /// </summary>
    internal static string Refusal(TeamsAdapterOptions options, string tokenUrl, int status, string body)
    {
        string? error = null, description = null;
        try
        {
            var json = JsonNode.Parse(body);
            error = json?["error"]?.GetValue<string>();
            description = json?["error_description"]?.GetValue<string>();
        }
        catch (System.Text.Json.JsonException)
        {
            // Not JSON: the status alone is the answer.
        }
        var firstLine = description?.Split('\n')[0].Trim();
        var line = $"The Bot Framework token request to {tokenUrl} was refused ({status}"
                   + (error is null ? ")" : $", {error})") + (string.IsNullOrEmpty(firstLine) ? "." : $": {firstLine}");
        var appInOneDirectory = description is not null
            && (description.Contains("AADSTS700016", StringComparison.Ordinal)
                || description.Contains("not found in the directory", StringComparison.OrdinalIgnoreCase));
        return options.AppType == TeamsAppType.MultiTenant && appInOneDirectory
            ? $"{line} If the bot is Single Tenant, set {TeamsAdapterOptions.AppTypeVariable}=SingleTenant and " +
              $"{TeamsAdapterOptions.TenantIdVariable} to its directory, then restart."
            : line;
    }
}
