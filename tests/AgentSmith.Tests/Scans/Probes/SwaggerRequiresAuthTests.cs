using AgentSmith.Infrastructure.Services.Providers;
using FluentAssertions;

namespace AgentSmith.Tests.Scans.Probes;

/// <summary>2026-12-10-0e50c: an operation is secured by its own security, else by the document's; security: [] and an
/// empty requirement {} let an anonymous caller through.</summary>
public sealed class SwaggerRequiresAuthTests
{
    private const string Doc = """
        {
          "openapi": "3.0.1", "info": { "title": "t", "version": "1" },
          "security": [ { "oauth2": [] } ],
          "paths": {
            "/inherits": { "get": { "responses": {} } },
            "/public": { "get": { "security": [], "responses": {} } },
            "/optional": { "get": { "security": [ {}, { "oauth2": [] } ], "responses": {} } },
            "/own": { "get": { "security": [ { "apiKey": [] } ], "responses": {} } }
          }
        }
        """;

    [Theory]
    [InlineData("/inherits", true)]
    [InlineData("/public", false)]
    [InlineData("/optional", false)]
    [InlineData("/own", true)]
    public void RequiresAuth_FollowsOwnThenDocumentSecurity(string path, bool expected) =>
        SwaggerProvider.ParseSpec(Doc).Endpoints.Single(e => e.Path == path).RequiresAuth.Should().Be(expected);

    [Fact]
    public void RequiresAuth_NoSecurityAnywhere_IsFalse() =>
        SwaggerProvider.ParseSpec("""{"info":{"title":"t","version":"1"},"paths":{"/a":{"get":{}}}}""")
            .Endpoints.Single().RequiresAuth.Should().BeFalse();
}
