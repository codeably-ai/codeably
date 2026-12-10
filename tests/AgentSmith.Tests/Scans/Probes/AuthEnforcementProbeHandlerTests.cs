using System.Net;
using AgentSmith.Application.Models;
using AgentSmith.Application.Services;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.Scans.Probes;

/// <summary>2026-12-10-0e50c: every secured read operation is called once without credentials; a 2xx is reported, a
/// write operation is never sent, and the run's bound stops the probe with its reason.</summary>
public sealed class AuthEnforcementProbeHandlerTests
{
    private static ApiEndpoint Op(string method, string path, bool secured) => new(method, path, null, [], secured, null, null);

    private static PipelineContext Pipeline(ApiScanConfig? config, params ApiEndpoint[] endpoints)
    {
        var pipeline = ApiProbeDoubles.Pipeline(config);
        pipeline.Set(ContextKeys.SwaggerSpec, new SwaggerSpec("t", "1", endpoints, [], "{}"));
        return pipeline;
    }

    private static Task<CommandResultShape> Run(PipelineContext pipeline, Func<HttpRequestMessage, HttpResponseMessage> answer,
        out ApiProbeDoubles.StubTarget server)
    {
        var (probe, stub) = ApiProbeDoubles.Create(answer);
        server = stub;
        return new AuthEnforcementProbeHandler(probe, NullLogger<AuthEnforcementProbeHandler>.Instance)
            .ExecuteAsync(new AuthEnforcementProbeContext(pipeline), default)
            .ContinueWith(t => new CommandResultShape(t.Result.IsSuccess, t.Result.Message));
    }

    internal sealed record CommandResultShape(bool IsSuccess, string Message);

    [Fact]
    public async Task ASecuredGetAnsweringOk_IsReported_AnUnsecuredOneAndAPostAreNotSent()
    {
        var pipeline = Pipeline(null, Op("GET", "/api/documents/{id}", true), Op("GET", "/api/health", false),
            Op("POST", "/api/documents", true), Op("GET", "/api/role", true));

        var result = await Run(pipeline, r => new HttpResponseMessage(
            r.RequestUri!.AbsolutePath == "/api/role" ? HttpStatusCode.Unauthorized : HttpStatusCode.OK), out var server);

        result.IsSuccess.Should().BeTrue();
        server.Seen.Select(r => $"{r.Method} {r.RequestUri!.AbsolutePath}").Should()
            .BeEquivalentTo("GET /api/documents/1", "GET /api/role");
        var report = pipeline.Get<AuthEnforcementReport>(ContextKeys.AuthEnforcement);
        report.Answered.Should().ContainSingle().Which.Path.Should().Be("/api/documents/{id}");
        ScanFindingsSection.AuthEnforcementSection(pipeline).Should()
            .Contain("[HIGH] GET /api/documents/{id} answered 200 without credentials").And.Contain("1 answered 401");
    }

    [Fact]
    public async Task EveryOperationRefusingAnonymousCallers_ReportsNoneAnswered()
    {
        var pipeline = Pipeline(null, Op("GET", "/a", true), Op("HEAD", "/b", true));

        var result = await Run(pipeline, _ => new HttpResponseMessage(HttpStatusCode.Unauthorized), out _);

        result.Message.Should().Contain("2 secured read operation(s)").And.Contain("0 answered 2xx");
        pipeline.Get<AuthEnforcementReport>(ContextKeys.AuthEnforcement).Answered.Should().BeEmpty();
    }

    [Fact]
    public async Task TheRunsBound_StopsTheProbeAndSaysHowManyWereNotProbed()
    {
        var pipeline = Pipeline(new ApiScanConfig { MaxProbeRequests = 1 }, Op("GET", "/a", true), Op("GET", "/b", true));

        var result = await Run(pipeline, _ => new HttpResponseMessage(HttpStatusCode.Unauthorized), out var server);

        server.Seen.Should().ContainSingle();
        result.Message.Should().Contain("1 operation(s) not probed").And.Contain("api_scan.max_probe_requests");
    }

    [Fact]
    public async Task NoTarget_SkipsWithTheReason()
    {
        var (probe, _) = ApiProbeDoubles.Create();
        var result = await new AuthEnforcementProbeHandler(probe, NullLogger<AuthEnforcementProbeHandler>.Instance)
            .ExecuteAsync(new AuthEnforcementProbeContext(new PipelineContext()), default);

        result.IsSuccess.Should().BeTrue();
        result.Message.Should().Contain("no target");
    }
}
