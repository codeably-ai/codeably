using AgentSmith.Application.Services.Pocs.Branch;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Sandbox;

namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3e: pushes files into an awake preview from the server — <see cref="PushAsync"/> the changed and deleted
/// files of a chat turn, <see cref="PushAllAsync"/> the whole folder after a wake. A preview whose last push failed
/// (<see cref="PocPreviewStates.Unsynced"/>) gets the whole folder at the branch head instead; a failed push is said to the
/// caller and leaves it unsynced, a pushed one awake and active.
/// </summary>
public sealed class PocPreviewSync(
    IPocPreviewStore store, IPocVariableValues values, IPocBranchFiles branches, PocPreviewTar tar, IPocPreviewSyncTransport transport,
    PocsConfigSource config)
{
    public const string Path = "/__codeably/sync";

    public async Task<PocPreviewSyncResult> PushAsync(long pocId, IReadOnlyList<ReferenceSetFile> changed, IReadOnlyList<string> deleted, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(changed);
        ArgumentNullException.ThrowIfNull(deleted);
        if (await store.ReadAsync(pocId, ct) is not { } poc) return new(false, "No PoC of that id exists.");
        if (!PocPreviewStates.IsUp(poc.PreviewState))
            return new(false, $"The preview of '{poc.Name}' is {poc.PreviewState ?? "not woken"}; wake it, and the wake syncs the whole folder.");
        if (poc.PreviewState != PocPreviewStates.Unsynced) return await SendAsync(poc, changed, deleted, ct);
        var read = await branches.HeadAsync(new PocBranchRevision(poc.Target, poc.Branch, poc.Folder, null, null), config.Current().Archive, ct);
        return read.Failure is null && read.Refusal is null
            ? await SendAsync(poc, read.Files, [], ct)
            : await FailAsync(poc, $"its folder could not be read for a whole push: {read.Failure ?? read.Refusal!.Reason}", ct);
    }

    public async Task<PocPreviewSyncResult> PushAllAsync(PocPreviewSubject poc, IReadOnlyList<ReferenceSetFile> files, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(poc);
        return await SendAsync(poc, files, [], ct);
    }

    private async Task<PocPreviewSyncResult> SendAsync(
        PocPreviewSubject poc, IReadOnlyList<ReferenceSetFile> files, IReadOnlyList<string> deleted, CancellationToken ct)
    {
        var all = config.Current();
        var body = tar.Build(files, deleted);
        if (body.Length > all.Preview.SyncMaxBytes)
            return await FailAsync(poc, $"the sync is {body.Length} bytes, more than {PocPreviewConfig.SyncMaxBytesKey} ({all.Preview.SyncMaxBytes}), "
                + "which the preview's dev server takes in one request", ct);
        var token = (await values.ReadPreviewAsync(poc.PocId, ct)).Values.GetValueOrDefault(PocPreviewSecretNames.SyncToken)?.Reveal();
        var host = all.Targets.FirstOrDefault(t => string.Equals(t.Name, poc.Target, StringComparison.OrdinalIgnoreCase))?.HostOf(PocPreviewNames.Address(poc.Address));
        if (token is null || host is null) return await FailAsync(poc, token is null ? "its sync token is not stored" : "its target names no domain_pattern", ct);
        var answer = await transport.PostAsync(new Uri($"https://{host}{Path}"), token, body, ct);
        if (!answer.Succeeded) return await FailAsync(poc, $"the dev server answered {answer.Status?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "nothing"}: {answer.Said}", ct);
        if (poc.PreviewState == PocPreviewStates.Unsynced) await store.RecordAsync(poc.PocId, PocPreviewStates.Awake, null, ct);
        await store.TouchAsync(poc.PocId, ct);
        return new(true, $"{files.Count} file(s) written and {deleted.Count} deleted in the preview of '{poc.Name}': {answer.Said}");
    }

    private async Task<PocPreviewSyncResult> FailAsync(PocPreviewSubject poc, string why, CancellationToken ct)
    {
        await store.RecordAsync(poc.PocId, PocPreviewStates.Unsynced, null, ct);
        return new(false, $"The preview of '{poc.Name}' was not synced: {why}; the next push sends the whole folder.");
    }
}
