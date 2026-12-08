using AgentSmith.Server.Security;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;

namespace AgentSmith.Tests.Server.Auth.PersonalTokens;

/// <summary>2026-12-06-d153b: the policy scheme forwards a bearer by its prefix — a chat act assertion to its own handler.</summary>
public sealed class BearerSchemeSelectionTests
{
    [Theory]
    [InlineData(ChatActAssertionText.Prefix + "abc_1_AAAA", ChatActAssertionText.Scheme)]
    [InlineData("codeably_pat_abc_secret", PersonalTokenClaims.Scheme)]
    [InlineData("eyJhbGciOi.payload.sig", "Bearer")]
    public void BearerSchemes_AssertionPrefix_SelectsChatActHandler(string bearer, string scheme)
    {
        var options = new PolicySchemeOptions();
        BearerSchemes.Select(options);
        var context = new DefaultHttpContext();
        context.Request.Headers.Authorization = $"Bearer {bearer}";

        options.ForwardDefaultSelector!(context).Should().Be(scheme);
    }
}
