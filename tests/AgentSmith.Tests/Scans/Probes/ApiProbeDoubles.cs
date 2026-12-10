using System.Net;
using AgentSmith.Application.Services;
using AgentSmith.Application.Services.Scans.Probes;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Runs;
using AgentSmith.Contracts.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.Scans.Probes;

/// <summary>2026-12-10-0e50c: an ApiProbe over a stub target that answers by path and records what it was sent.</summary>
internal static class ApiProbeDoubles
{
    public const string Target = "https://api.test:8443";

    public static (ApiProbe Probe, StubTarget Server) Create(Func<HttpRequestMessage, HttpResponseMessage>? answer = null)
    {
        var server = new StubTarget(answer ?? (_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("ok") }));
        var runner = new HttpProbeRunner(new HttpClient(server), NullLogger<HttpProbeRunner>.Instance);
        var frame = new RunMaskFrame(); // the masker reads the frame the probe opens, as the two DI singletons do
        return (new ApiProbe(runner, new SecretMasker(new LoadedSecretValues(new AgentSmithConfig()), frame), frame, NullLogger<ApiProbe>.Instance), server);
    }

    public static PipelineContext Pipeline(ApiScanConfig? config = null, bool allowWrites = false,
        Dictionary<string, string>? sessions = null)
    {
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.ApiTarget, Target);
        pipeline.Set(ContextKeys.ApiScanConfig, config ?? new ApiScanConfig());
        if (allowWrites) pipeline.Set(ContextKeys.ApiProbeAllowWrites, true);
        if (sessions is not null) pipeline.Set(ContextKeys.PersonaSessions, sessions);
        return pipeline;
    }

    internal sealed class StubTarget(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Seen { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Seen.Add(request);
            return Task.FromResult(answer(request));
        }
    }
}
