using AgentSmith.Contracts.Models.Access;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Security;
using AgentSmith.Tests.Server.Auth;
using FluentAssertions;
using Microsoft.AspNetCore.Http;

namespace AgentSmith.Tests.Pocs.SignIn;

/// <summary>2026-12-20-7534a: a caller of a route carrying <see cref="UnnotedCaller"/> is marked before authorization and the
/// resolver notes no marked caller; the mark grants nothing, and an unmarked caller is noted as before.</summary>
public sealed class UnnotedCallerTests
{
    private static readonly TokenAuthorityConfig Auth = new() { NameClaim = "sub" };

    [Fact]
    public void PocSignInCode_Caller_NotNoted()
    {
        var noted = new Recorder();
        var resolver = ResolverUnderTest.Resolver(new RoleMappingSource(new StoredMappingStub(null), Auth), ResolverUnderTest.Grant(null), noted);
        var viewer = ResolverUnderTest.Caller(Auth, ("sub", "viewer-1"));
        UnnotedCaller.Mark(viewer);

        var identity = resolver.Resolve(viewer);
        resolver.Resolve(ResolverUnderTest.Caller(Auth, ("sub", "maker-1")));

        identity.Authenticated.Should().BeTrue("the mark withholds the note and nothing else");
        identity.Permissions.Should().Contain(Permissions.IdentityRead);
        noted.Noted.Select(c => c.Subject).Should().Equal("maker-1");
    }

    [Fact]
    public async Task Middleware_MarksOnlyTheCallerOfAMarkedRoute()
    {
        var marked = await RunAsync(new UnnotedCaller());
        var plain = await RunAsync();

        UnnotedCaller.IsMarked(marked).Should().BeTrue();
        UnnotedCaller.IsMarked(plain).Should().BeFalse();
    }

    private static async Task<System.Security.Claims.ClaimsPrincipal> RunAsync(params object[] metadata)
    {
        var http = new DefaultHttpContext { User = ResolverUnderTest.Caller(Auth, ("sub", "someone")) };
        http.SetEndpoint(new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(metadata), "test"));
        await new UnnotedCallerMiddleware(_ => Task.CompletedTask).InvokeAsync(http);
        return http.User;
    }

    private sealed class Recorder : ICallerObservations
    {
        public List<ObservedCaller> Noted { get; } = [];

        public void Observe(ObservedCaller caller) => Noted.Add(caller);
    }
}
