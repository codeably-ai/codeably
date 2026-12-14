using AgentSmith.Contracts.Commands;

namespace AgentSmith.Server.Services.Delivery;

/// <summary>
/// 2026-12-14-666cf: what kind of work a run is, as the Delivery page's Kind chips name it — code (a ticket's code
/// run), spec (a ticket's spec derivation) or poc (a PoC's deploy, publish or build turn) — and which pipelines make
/// attempts: code, poc-deploy and poc-publish. A spec derivation and a build turn add cost and time, never an outcome.
/// </summary>
public static class DeliveryKinds
{
    public const string Code = "code";
    public const string Spec = "spec";
    public const string Poc = "poc";

    public static IReadOnlyList<string> All { get; } = [Code, Spec, Poc];

    public static IReadOnlyDictionary<string, string> ByPipeline { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [PipelinePresets.CodeName] = Code,
        [PipelinePresets.SpecDeriveName] = Spec,
        [PipelinePresets.PocDeployName] = Poc,
        [PipelinePresets.PocPublishName] = Poc,
        [PipelinePresets.PocBuildName] = Poc,
    };

    public static IReadOnlySet<string> AttemptPipelines { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        PipelinePresets.CodeName, PipelinePresets.PocDeployName, PipelinePresets.PocPublishName,
    };
}
