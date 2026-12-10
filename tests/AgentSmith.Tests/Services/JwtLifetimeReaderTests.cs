using AgentSmith.Infrastructure.Services.Security;
using AgentSmith.Tests.TestHelpers;
using FluentAssertions;

namespace AgentSmith.Tests.Services;

/// <summary>2026-12-10-0e50d: a found JWT says how long it lives; a never-expiring one is the credential nobody rotates.</summary>
public sealed class JwtLifetimeReaderTests
{
    private readonly JwtLifetimeReader _reader = new();

    [Fact]
    public void Read_NoExp_ExpiresNever()
    {
        var lifetime = _reader.Read(FakeJwt.With("{\"sub\":\"svc\",\"iat\":1704067200}"));

        lifetime!.Describe().Should().Be("JWT issued 2024-01-01, expires never");
    }

    [Fact]
    public void Read_WithExp_NamesLifetimeInDays()
    {
        var lifetime = _reader.Read(FakeJwt.With("{\"iat\":1704067200,\"exp\":1735689600}"));

        lifetime!.Describe().Should().Be("JWT issued 2024-01-01, expires 2025-01-01 (lifetime 366 days)");
    }

    [Fact]
    public void Read_MalformedPayload_NotReadable()
    {
        var lifetime = _reader.Read("eyJhbGciOiJIUzI1NiJ9.eyJ!!notbase64!!.signaturepart");

        lifetime!.Describe().Should().Be("JWT payload not readable");
    }

    [Fact]
    public void Read_NotJwtShaped_ReturnsNull() =>
        _reader.Read("AKIAIOSFODNN7EXAMPLE").Should().BeNull();
}
