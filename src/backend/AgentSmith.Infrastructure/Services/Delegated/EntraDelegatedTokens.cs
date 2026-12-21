using System.Net;
using System.Text.Json;
using AgentSmith.Contracts.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Infrastructure.Services.Delegated;

/// <summary>
/// 2026-12-20-7534d: Microsoft Entra's delegated token grants at <c>POST https://login.microsoftonline.com/{tenant}/oauth2/v2.0/token</c>,
/// as Microsoft documents them — on-behalf-of (<c>urn:ietf:params:oauth:grant-type:jwt-bearer</c> with the person's token as
/// the assertion and <c>requested_token_use=on_behalf_of</c>) and refresh (<c>refresh_token</c>), both as a confidential
/// client. A refusal is an <see cref="EntraGrantException"/> carrying Entra's error code; no token is ever in its message.
/// </summary>
public sealed class EntraDelegatedTokens(HttpClient http, ILogger<EntraDelegatedTokens> logger)
{
    public const string TokenHost = "https://login.microsoftonline.com";
    public const string JwtBearer = "urn:ietf:params:oauth:grant-type:jwt-bearer";

    public Task<EntraDelegatedAnswer> OnBehalfOfAsync(EntraDelegatedClient client, SecretInput assertion, CancellationToken ct) =>
        PostAsync(client, new Dictionary<string, string>
        {
            ["grant_type"] = JwtBearer, ["assertion"] = assertion.Reveal(), ["requested_token_use"] = "on_behalf_of",
        }, ct);

    public Task<EntraDelegatedAnswer> RefreshAsync(EntraDelegatedClient client, SecretInput refreshToken, CancellationToken ct) =>
        PostAsync(client, new Dictionary<string, string> { ["grant_type"] = "refresh_token", ["refresh_token"] = refreshToken.Reveal() }, ct);

    private async Task<EntraDelegatedAnswer> PostAsync(EntraDelegatedClient client, Dictionary<string, string> form, CancellationToken ct)
    {
        (form["client_id"], form["client_secret"], form["scope"]) = (client.ClientId, client.ClientSecret.Reveal(), client.Scope);
        var url = $"{TokenHost}/{Uri.EscapeDataString(client.Tenant)}/oauth2/v2.0/token";
        string text;
        HttpStatusCode status;
        try
        {
            using var answer = await http.PostAsync(url, new FormUrlEncodedContent(form), ct);
            (status, text) = (answer.StatusCode, await answer.Content.ReadAsStringAsync(ct));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Entra did not answer the delegated token request of client {ClientId}", client.ClientId);
            throw new EntraGrantException("unreachable", "Entra did not answer the token request.", ex);
        }
        return status == HttpStatusCode.OK ? Answer(text) : throw Refused(status, text);
    }

    private static EntraDelegatedAnswer Answer(string text)
    {
        using var body = JsonDocument.Parse(text);
        var root = body.RootElement;
        var access = root.TryGetProperty("access_token", out var a) && a.GetString() is { Length: > 0 } at ? at
            : throw new EntraGrantException("no_token", "Entra answered no access_token.");
        var refresh = root.TryGetProperty("refresh_token", out var r) && r.GetString() is { Length: > 0 } rt ? new SecretInput(rt) : null;
        var expires = root.TryGetProperty("expires_in", out var e) && e.TryGetDouble(out var seconds) ? seconds : 0;
        var scopes = root.TryGetProperty("scope", out var s) ? s.GetString() ?? string.Empty : string.Empty;
        return new EntraDelegatedAnswer(new SecretInput(access), refresh, expires, scopes);
    }

    // Entra names the cause in error (the OAuth code) and error_description (AADSTS…); cut to stay readable.
    private EntraGrantException Refused(HttpStatusCode status, string text)
    {
        var (error, said) = ("unknown", text.Length > 300 ? text[..300] : text);
        try
        {
            using var body = JsonDocument.Parse(text);
            if (body.RootElement.TryGetProperty("error", out var e) && e.GetString() is { Length: > 0 } code) error = code;
            if (body.RootElement.TryGetProperty("error_description", out var d) && d.GetString() is { Length: > 0 } desc)
                said = desc.Length > 300 ? desc[..300] : desc;
        }
        catch (JsonException ex)
        {
            logger.LogDebug(ex, "Entra's refusal ({Status}) is not JSON", (int)status);
            said = $"a body that is not JSON ({text.Length} characters)";
        }
        return new EntraGrantException(error, $"Entra answered {(int)status} {error}: {said}");
    }
}
