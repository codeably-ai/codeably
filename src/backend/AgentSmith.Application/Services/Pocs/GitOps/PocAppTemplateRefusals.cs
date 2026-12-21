using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>2026-12-21-7ca1: why Install cannot write codeably's guarded chart on a target without a gateway.</summary>
internal static class PocAppTemplateRefusals
{
    /// <summary>codeably's chart is there but out of date and the gateway is no longer set, so it cannot be renewed.</summary>
    internal static string GatewayRemoved(RepoConnection repo, PocTargetConfig target, string folder) =>
        $"{repo.Name}:{folder}/ holds codeably's guarded chart, which is out of date, and {PocGatewayConfig.Key}.name and namespace of target "
        + $"'{target.Name}' are no longer both set, so Install cannot renew it; set them again, or replace the chart with one of your own.";

    internal static string NoGateway(RepoConnection repo, PocTargetConfig target, string folder) =>
        $"{repo.Name}:{folder}/ is empty, so Install would write codeably's guarded chart and its Gateway API route, but {PocGatewayConfig.Key}.name and namespace "
        + $"of target '{target.Name}' are not both set; set them. A chart of your own there is kept, but no PoC that signs people in is rendered on it.";
}
