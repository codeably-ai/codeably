using AgentSmith.Application.Services.Builders;
using AgentSmith.Application.Services.Pocs.Keeper;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;

namespace AgentSmith.Application.Services.Pocs.Commit;

/// <summary>
/// 2026-12-01-d644a (was inline in 933dc's PocFolderWrite): the sandbox a PoC git write or read works in — no project
/// secrets and no package caches. 2026-12-17-3524a: a lease on the server's kept sandbox (<see cref="PocGitKeeper"/>) while
/// pocs.git_sandbox.keep_seconds is above 0 and the project sets no sandbox settings of its own; otherwise a fresh one of
/// the project's image, stamped with the current run and removed without the shutdown grace.
/// </summary>
public sealed class PocGitSandbox(
    ISandboxFactory factory, SandboxSpecBuilder specs, IRunContextAccessor runContext, PocGitKeeper keeper, PocsConfigSource config)
{
    public async Task<ISandbox> OpenAsync(ResolvedProject project, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(project);
        var keep = config.Current().GitSandbox.KeepSeconds;
        if (keep > 0 && !HasOwnSandbox(project.Sandbox)) return await keeper.LeaseAsync(TimeSpan.FromSeconds(keep), ct);
        var spec = specs.Build(project, language: null, pipelineName: null, noToolchain: true) with
        {
            Secrets = ResolvedSandboxSecrets.Empty, NoPackageCaches = true, RunId = runContext.CurrentRunId,
        };
        return new PocGitOneShotSandbox(await factory.CreateAsync(spec, ct));
    }

    // A project's own image, agent, root, resources or step timeout must still apply, so it never shares the kept sandbox.
    private static bool HasOwnSandbox(SandboxConfig? sandbox) =>
        sandbox is not null && (!string.IsNullOrWhiteSpace(sandbox.ToolchainImage) || !string.IsNullOrWhiteSpace(sandbox.AgentRegistry)
            || !string.IsNullOrWhiteSpace(sandbox.AgentVersion) || sandbox.RunAsRoot is not null || sandbox.Resources is not null
            || sandbox.StepTimeoutSeconds is not null);
}
