using AgentSmith.Application.Services.Builders;
using AgentSmith.Application.Services.Pocs.TemplateApp;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;

namespace AgentSmith.Application.Services.Pocs.Chat;

/// <summary>
/// 2026-12-07-77d3f: a PoC conversation's build sandbox — on the dev image the release recorded for the PoC's template
/// version in dev-images.json and no other, labelled with the conversation, with no project secrets, no feed credentials
/// and no package caches. A turn takes the held one back by its key; a new one is created when none is held. The reaper
/// spares it while the PoC's preview is active (HeldConversationReader's PoC leg).
/// </summary>
public sealed class PocBuildSandboxes(
    ISandboxFactory factory, SandboxSpecBuilder specs, IHeldSandboxRegister held, PocTemplateDevImages images, IRunContextAccessor run)
    : IPocBuildSandboxes
{
    public const string HoldName = "poc-build";

    public async Task<(PocBuildSandbox? Sandbox, string? Refusal)> GetOrCreateAsync(
        string conversationId, string templateVersion, ResolvedProject project, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(conversationId);
        ArgumentNullException.ThrowIfNull(project);
        if (images.Of(templateVersion) is not { } image)
            return (null, $"No dev image is recorded for template version {templateVersion.Trim()} in this release's dev-images.json, "
                + "so there is no sandbox to build this PoC in.");
        var key = HeldSandbox.KeyFor(conversationId, HoldName, templateVersion.Trim());
        if (await held.TakeAsync(key, ct) is { } taken) return (new PocBuildSandbox(key, conversationId, taken), null);
        var spec = specs.Build(project, language: null, pipelineName: null) with
        {
            ToolchainImage = image.Reference, Secrets = ResolvedSandboxSecrets.Empty, NoPackageCaches = true,
            ConversationId = conversationId, RunId = run.CurrentRunId, RequiresPerJobBus = true,
        };
        return (new PocBuildSandbox(key, conversationId, await factory.CreateAsync(spec, ct)), null);
    }

    public async ValueTask KeepAsync(PocBuildSandbox sandbox)
    {
        ArgumentNullException.ThrowIfNull(sandbox);
        if (sandbox.Sandbox is IHoldableSandbox holdable) held.Hold(new HeldSandbox(sandbox.Key, sandbox.ConversationId, holdable));
        else await sandbox.Sandbox.DisposeAsync();
    }
}
