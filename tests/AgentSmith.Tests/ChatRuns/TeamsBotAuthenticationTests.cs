using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace AgentSmith.Tests.ChatRuns;

/// <summary>
/// 2026-12-08-48ab: where a Teams bot gets its Bot Framework token, by app type, and what the bot accepts from the Bot
/// Connector — the same for every app type.
/// </summary>
public sealed class TeamsBotAuthenticationTests
{
    private const string AppId = "app-1";
    private readonly RecordingHttpHandler _http = new();

    [Fact]
    public async Task BotFrameworkTokenProvider_NoAppType_AsksTheBotFrameworkAuthority()
    {
        await Provider(new TeamsAdapterOptions { AppId = AppId, AppPassword = "p", TenantId = "t-1" })
            .GetTokenAsync(CancellationToken.None);

        _http.Requests.Should().ContainSingle().Which.Url
            .Should().Be("https://login.microsoftonline.com/botframework.com/oauth2/v2.0/token");
    }

    [Fact]
    public async Task BotFrameworkTokenProvider_SingleTenant_AsksTheBotsOwnTenant()
    {
        await Provider(new TeamsAdapterOptions { AppId = AppId, AppPassword = "p", TenantId = "t-1", AppTypeSetting = "SingleTenant" })
            .GetTokenAsync(CancellationToken.None);

        var (url, body) = _http.Requests.Should().ContainSingle().Subject;
        url.Should().Be("https://login.microsoftonline.com/t-1/oauth2/v2.0/token");
        body.Should().Contain("scope=https%3A%2F%2Fapi.botframework.com%2F.default").And.Contain("client_id=app-1");
    }

    [Theory]
    [InlineData("SingleTenant", "", "TEAMS_TENANT_ID")]
    [InlineData("Bogus", "t-1", "'Bogus' is not an app type")]
    [InlineData("1", "t-1", "'1' is not an app type")]
    public async Task BotFrameworkTokenProvider_SettingThatNamesNoAuthority_FailsWithOneLineAndSendsNothing(
        string appType, string tenant, string named)
    {
        var act = () => Provider(new TeamsAdapterOptions { AppId = AppId, AppPassword = "p", TenantId = tenant, AppTypeSetting = appType })
            .GetTokenAsync(CancellationToken.None);

        (await act.Should().ThrowAsync<InvalidOperationException>()).Which.Message
            .Should().Contain("TEAMS_APP_TYPE").And.Contain(named);
        _http.Requests.Should().BeEmpty();
    }

    [Theory]
    [InlineData("", TeamsAppType.MultiTenant)]
    [InlineData("  ", TeamsAppType.MultiTenant)]
    [InlineData("multitenant", TeamsAppType.MultiTenant)]
    [InlineData("singletenant", TeamsAppType.SingleTenant)]
    [InlineData("SINGLETENANT", TeamsAppType.SingleTenant)]
    [InlineData(" SingleTenant ", TeamsAppType.SingleTenant)]
    public void TeamsAdapterOptions_AppType_ParsesCaseInsensitively(string setting, TeamsAppType expected) =>
        new TeamsAdapterOptions { AppTypeSetting = setting }.AppType.Should().Be(expected);

    [Fact]
    public void TeamsAdapterOptions_AppTypeNamingNone_IsNull() =>
        new TeamsAdapterOptions { AppTypeSetting = "UserAssignedMSI" }.AppType.Should().BeNull();

    [Fact]
    public async Task TeamsJwtValidator_ConnectorToken_IsAccepted()
    {
        var (validator, key) = Validator();

        (await validator.ValidateAsync($"Bearer {Token(key, "https://api.botframework.com", AppId)}", CancellationToken.None))
            .Should().BeTrue();
    }

    [Theory]
    [InlineData("https://sts.windows.net/t-1/", AppId)]
    [InlineData("https://login.microsoftonline.com/t-1/v2.0", AppId)]
    [InlineData("https://api.botframework.com", "another-app")]
    public async Task TeamsJwtValidator_TenantIssuerOrOtherAudience_IsRefused(string issuer, string audience)
    {
        var (validator, key) = Validator();

        (await validator.ValidateAsync($"Bearer {Token(key, issuer, audience)}", CancellationToken.None))
            .Should().BeFalse("the Bot Connector signs as api.botframework.com for every app type");
    }

    [Fact]
    public async Task BotFrameworkTokenProvider_RefusedMultiTenantRequestForAOneDirectoryApp_NamesTheSettingAndNotTheSecret()
    {
        _http.Answer = _ => new HttpResponseMessage(System.Net.HttpStatusCode.BadRequest)
        {
            Content = new StringContent("""{"error":"unauthorized_client","error_description":"AADSTS700016: Application with identifier 'app-1' was not found in the directory 'Bot Framework'.\r\nTrace ID: 1\r\nCorrelation ID: 2"}"""),
        };

        var act = () => Provider(new TeamsAdapterOptions { AppId = AppId, AppPassword = "s3cret-value", TenantId = "t-1" })
            .GetTokenAsync(CancellationToken.None);

        var message = (await act.Should().ThrowAsync<InvalidOperationException>()).Which.Message;
        message.Should().Contain("(400, unauthorized_client)").And.Contain("AADSTS700016")
            .And.Contain("set TEAMS_APP_TYPE=SingleTenant and TEAMS_TENANT_ID")
            .And.NotContain("Trace ID").And.NotContain("s3cret-value");
    }

    [Fact]
    public async Task BotFrameworkTokenProvider_RefusedSingleTenantRequest_GivesTheErrorWithoutTheHint()
    {
        _http.Answer = _ => new HttpResponseMessage(System.Net.HttpStatusCode.Unauthorized)
        {
            Content = new StringContent("""{"error":"invalid_client","error_description":"AADSTS7000215: Invalid client secret provided."}"""),
        };

        var act = () => Provider(new TeamsAdapterOptions { AppId = AppId, AppPassword = "p", TenantId = "t-1", AppTypeSetting = "SingleTenant" })
            .GetTokenAsync(CancellationToken.None);

        (await act.Should().ThrowAsync<InvalidOperationException>()).Which.Message
            .Should().Contain("(401, invalid_client): AADSTS7000215: Invalid client secret provided.").And.NotContain("TEAMS_APP_TYPE");
    }

    [Fact]
    public async Task BotFrameworkTokenProvider_RefusalThatIsNotJson_GivesTheStatus()
    {
        _http.Answer = _ => new HttpResponseMessage(System.Net.HttpStatusCode.BadGateway) { Content = new StringContent("<html>") };

        var act = () => Provider(new TeamsAdapterOptions { AppId = AppId, AppPassword = "p" }).GetTokenAsync(CancellationToken.None);

        (await act.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("was refused (502).");
    }

    [Theory]
    [InlineData("", "SingleTenant", "", null)]
    [InlineData("app-1", "SingleTenant", "", "TEAMS_TENANT_ID")]
    [InlineData("app-1", "Bogus", "t-1", "'Bogus'")]
    [InlineData("app-1", "SingleTenant", "t-1", null)]
    [InlineData("app-1", "", "", null)]
    public void TeamsAppTypeStartupCheck_Warning_OnlyForAConfiguredBotWithABadSetting(
        string appId, string appType, string tenant, string? named)
    {
        var warning = TeamsAppTypeStartupCheck.Warning(new TeamsAdapterOptions { AppId = appId, AppTypeSetting = appType, TenantId = tenant });

        if (named is null) warning.Should().BeNull();
        else warning.Should().Contain(named);
    }

    private BotFrameworkTokenProvider Provider(TeamsAdapterOptions options) => new(new HttpClient(_http), options);

    private static (TeamsJwtValidator Validator, RsaSecurityKey Key) Validator()
    {
        var key = new RsaSecurityKey(RSA.Create(2048)) { KeyId = "connector-key" };
        var configuration = new OpenIdConnectConfiguration { Issuer = "https://api.botframework.com" };
        configuration.SigningKeys.Add(key);
        return (new TeamsJwtValidator(AppId, new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration)), key);
    }

    private static string Token(SecurityKey key, string issuer, string audience) =>
        new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            issuer, audience, [new Claim("serviceurl", "https://smba.example/")],
            DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(10),
            new SigningCredentials(key, SecurityAlgorithms.RsaSha256)));
}
