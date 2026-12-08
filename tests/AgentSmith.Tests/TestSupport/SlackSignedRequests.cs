using System.Security.Cryptography;
using System.Text;
using AgentSmith.Server.Services;
using Microsoft.AspNetCore.Http;

namespace AgentSmith.Tests.TestSupport;

/// <summary>2026-12-08-20ee: a Slack request signed the way Slack signs it — every Slack route refuses an unsigned one.</summary>
internal static class SlackSignedRequests
{
    public const string Secret = "test-signing-secret";

    /// <summary>Puts <paramref name="body"/> on the request with the timestamp and signature headers for <paramref name="secret"/>.</summary>
    public static void Sign(HttpRequest request, string body, string secret = Secret, DateTimeOffset? at = null)
    {
        var timestamp = (at ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds().ToString();
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes($"v0:{timestamp}:{body}"));
        request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
        request.Headers[DispatcherDefaults.SlackTimestampHeader] = timestamp;
        request.Headers[DispatcherDefaults.SlackSignatureHeader] =
            $"{DispatcherDefaults.SlackSignaturePrefix}{Convert.ToHexString(hash).ToLowerInvariant()}";
    }
}
