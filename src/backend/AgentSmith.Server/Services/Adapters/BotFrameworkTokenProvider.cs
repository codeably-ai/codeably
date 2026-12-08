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
            response.EnsureSuccessStatusCode();

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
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
        var authority = options.AppType switch
        {
            TeamsAppType.MultiTenant => MultiTenantAuthority,
            TeamsAppType.SingleTenant when !string.IsNullOrWhiteSpace(options.TenantId) => options.TenantId.Trim(),
            TeamsAppType.SingleTenant => throw new InvalidOperationException(
                $"{TeamsAdapterOptions.AppTypeVariable}=SingleTenant needs {TeamsAdapterOptions.TenantIdVariable}: set it to the " +
                "Directory (tenant) ID of the bot's app registration."),
            _ => throw new InvalidOperationException(
                $"{TeamsAdapterOptions.AppTypeVariable}='{options.AppTypeSetting}' is not an app type codeably knows: set " +
                $"{string.Join(" or ", Enum.GetNames<TeamsAppType>())}, as the bot's Azure Bot resource shows under Type of App."),
        };
        return $"https://login.microsoftonline.com/{Uri.EscapeDataString(authority)}/oauth2/v2.0/token";
    }
}
