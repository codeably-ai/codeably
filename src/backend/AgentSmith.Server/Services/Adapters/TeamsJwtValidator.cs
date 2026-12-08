using System.IdentityModel.Tokens.Jwt;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace AgentSmith.Server.Services.Adapters;

/// <summary>
/// Validates JWT tokens from the Microsoft Bot Framework.
/// Uses Microsoft's OpenID Connect metadata endpoint for signing key discovery.
/// 2026-12-08-48ab: the same for every app type: the Bot Connector signs what it sends a single-tenant bot exactly as
/// what it sends a multi-tenant one (issuer https://api.botframework.com, audience the app id).
/// </summary>
public sealed class TeamsJwtValidator
{
    private const string OpenIdMetadataUrl =
        "https://login.botframework.com/v1/.well-known/openidconfiguration";

    private const string BotFrameworkIssuer = "https://api.botframework.com";

    private readonly string _appId;
    private readonly IConfigurationManager<OpenIdConnectConfiguration> _configManager;

    public TeamsJwtValidator(string appId)
        : this(appId, new ConfigurationManager<OpenIdConnectConfiguration>(
            OpenIdMetadataUrl,
            new OpenIdConnectConfigurationRetriever(),
            new HttpDocumentRetriever()))
    {
    }

    /// <summary>2026-12-08-48ab: with the signing keys given, so a test pins what is accepted.</summary>
    internal TeamsJwtValidator(string appId, IConfigurationManager<OpenIdConnectConfiguration> configManager)
    {
        _appId = appId;
        _configManager = configManager;
    }

    public async Task<bool> ValidateAsync(string authorizationHeader, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(authorizationHeader))
            return false;

        if (!authorizationHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return false;

        var token = authorizationHeader["Bearer ".Length..].Trim();
        if (string.IsNullOrEmpty(token))
            return false;

        try
        {
            var config = await _configManager.GetConfigurationAsync(cancellationToken);

            var validationParameters = new TokenValidationParameters
            {
                ValidIssuers = new[] { BotFrameworkIssuer },
                ValidAudiences = new[] { _appId },
                IssuerSigningKeys = config.SigningKeys,
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromMinutes(5),
            };

            var handler = new JwtSecurityTokenHandler();
            handler.ValidateToken(token, validationParameters, out _);
            return true;
        }
        catch (SecurityTokenException)
        {
            return false;
        }
    }
}
