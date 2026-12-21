using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-12-21-0b32: Check template's item network_policy — whether the cluster enforces the guarded chart's NetworkPolicy,
/// seen from codeably's pod: one TCP connect to the Service of a PoC of the target rendered behind its guard. Answered means
/// any pod may reach the guard, so the policy is not enforced (⚠); refused or dropped means it is; a name that does not
/// resolve, or no guarded PoC yet, leaves it unprovable from here. Each connect waits at most pocs.rollout.poll_seconds.
/// </summary>
public sealed class PocNetworkPolicyProbe(IPocGitOpsStore pocs, IPocServiceConnect connect, PocsConfigSource config)
{
    public const string CheckKey = "network_policy";
    private const int ServicePort = 80; // not a limit: the port the guarded chart's Service listens on

    public async Task<PocTemplateCheckItem> CheckAsync(PocTargetConfig target, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (await pocs.GuardedPocAsync(target.Name, ct) is not { } poc)
            return new(CheckKey, true, $"No PoC of target '{target.Name}' runs behind its guard yet, so whether the cluster enforces its NetworkPolicy is unprovable from here");
        var host = $"app.{PocNamespace.For(poc)}.svc.cluster.local";
        return await connect.ConnectAsync(host, ServicePort, TimeSpan.FromSeconds(config.Current().Rollout.PollSeconds), ct) switch
        {
            PocServiceConnectAnswer.Answered => new(CheckKey, false, $"codeably's pod reached {host}:{ServicePort}: the cluster does not enforce the "
                + $"NetworkPolicy that admits only namespace '{target.Gateway.PeerNamespace}' ({PocGatewayConfig.Key}.peer), so any pod can reach a PoC's guard "
                + "(unless codeably itself runs in that namespace); use a CNI that enforces NetworkPolicy"),
            PocServiceConnectAnswer.NoDns => new(CheckKey, true, $"{host} does not resolve from codeably's pod (it runs outside the cluster), so whether the NetworkPolicy is enforced is unprovable from here"),
            _ => new(CheckKey, true, $"codeably's pod could not reach {host}:{ServicePort}: the NetworkPolicy is enforced"),
        };
    }
}
