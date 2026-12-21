using AgentSmith.Application.Services.Pocs.Branch;
using AgentSmith.Application.Services.Pocs.TemplateApp;
using AgentSmith.Application.Services.Sandbox;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Sandbox;

namespace AgentSmith.Application.Services.Pocs.Chat;

/// <summary>
/// 2026-12-07-77d3f: opens a PoC conversation's turn — the build sandbox on the dev image of the PoC's TEMPLATE_VERSION
/// (the plain template's before a PoC exists, and for a ZIP PoC without one), the folder at the branch head written into
/// /work/poc when the sandbox holds none (files only: no .git, no credential), the snapshot a publish diffs against, and
/// the preview woken. What cannot be opened is said, never thrown: the tools answer it. 2026-12-10-0bcec: and the
/// conversation's uploads copied under /work/uploads (<see cref="PocBuildUploads"/>). 2026-12-10-0bceb: and the dev
/// image's packages linked into /work/poc when it has none (<see cref="PocChangeCheck.LinkAsync"/>), so a build resolves.
/// 2026-12-14-666cd: and the PoC's variables by name and kind (<see cref="PocBuildTurn.Variables"/>), never a value.
/// 2026-12-20-7534c: and the connections the PoC was given (<see cref="PocBuildTurn.Connections"/>), for data_read.
/// </summary>
public sealed class PocBuildCheckout(
    IPocBuildSandboxes sandboxes, IPocPreviewStore previews, IPocBranchFiles branches, PocTemplateAppFiles template,
    ReferenceSetMaterialiser materialiser, ISandboxFileReaderFactory readers, PocBuildManifest manifest, IPocPreviewWakes wakes,
    PocsConfigSource config, PocBuildUploads uploads, PocChangeCheck check, IPocVariableStates variables,
    Contracts.Data.IAssignedConnections connections)
{
    public async Task<string> OpenAsync(PocBuildTurn turn, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(turn);
        var poc = turn.PocId is { } id ? await previews.ReadAsync(id, ct) : null;
        if (poc is not null) turn.Variables = await variables.ReadAsync(turn.PocId!.Value, ct); // 2026-12-14-666cd
        if (poc is not null) turn.Connections = await connections.ForPocAsync(turn.PocId!.Value, ct); // 2026-12-20-7534c
        var read = poc is null ? null
            : await branches.HeadAsync(new PocBranchRevision(poc.Target, poc.Branch, poc.Folder, null, null), config.Current().Archive, ct);
        if (read is not null && (read.Failure ?? read.Refusal?.Reason) is { } unread)
            return Refuse(turn, $"The folder of '{poc!.Name}' could not be read from its branch: {unread}");
        var version = VersionOf(read?.Files);
        var (sandbox, refusal) = await sandboxes.GetOrCreateAsync(turn.ConversationId, version ?? template.Version(), turn.Project!, ct);
        if (sandbox is null) return Refuse(turn, refusal!);
        turn.Use(sandbox, sandboxes);
        if (read is not null && !await readers.Create(sandbox.Sandbox).ExistsAsync(Marker, ct))
            await materialiser.WriteUnderAsync(sandbox.Sandbox, read.Files, PocBuildPaths.Root, ct);
        await check.LinkAsync(sandbox.Sandbox, ct); // 2026-12-10-0bceb
        turn.Snapshot = await manifest.ReadAsync(sandbox.Sandbox, ct);
        turn.Uploads = await uploads.CopyAsync(sandbox.Sandbox, turn.ConversationId, ct); // 2026-12-10-0bcec
        if (poc is null) return "No PoC yet: the build sandbox is open on the plain template's dev image.";
        if (version is null) return $"'{poc.Name}' carries no {PocTemplateAppFiles.VersionFile}, so it has no preview; changes go to its branch.";
        return $"'{poc.Name}' is open in {PocBuildPaths.Root}. {await wakes.WakeAsync(turn.PocId!.Value, turn.Actor, ct)}";
    }

    /// <summary>After shaping: the seeded folder written into the sandbox and taken as the snapshot.</summary>
    public async Task LoadAsync(PocBuildTurn turn, IReadOnlyList<ReferenceSetFile> files, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(turn);
        if (turn.Sandbox is not { } sandbox) return;
        await materialiser.WriteUnderAsync(sandbox.Sandbox, files, PocBuildPaths.Root, ct);
        await check.LinkAsync(sandbox.Sandbox, ct); // 2026-12-10-0bceb
        turn.Snapshot = await manifest.ReadAsync(sandbox.Sandbox, ct);
    }

    private static string Marker => PocBuildPaths.Absolute(ReferenceSetMaterialiser.Marker);

    private static string? VersionOf(IReadOnlyList<ReferenceSetFile>? files) =>
        files?.FirstOrDefault(f => f.Path == PocTemplateAppFiles.VersionFile) is { } file
            ? System.Text.Encoding.UTF8.GetString(file.Content).Trim() is { Length: > 0 } v ? v : null
            : null;

    private static string Refuse(PocBuildTurn turn, string why)
    {
        turn.Refusal = why;
        return why;
    }
}
