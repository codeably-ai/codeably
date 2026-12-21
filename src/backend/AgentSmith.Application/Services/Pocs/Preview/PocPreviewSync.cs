using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Sandbox;

namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3e: pushes files into an awake preview from the server — <see cref="PushAsync"/> the changed and deleted
/// files of a chat turn, <see cref="PushAllAsync"/> the whole folder after a wake. A preview whose last push failed
/// (<see cref="PocPreviewStates.Unsynced"/>) gets the whole folder the caller holds instead — the turn's own files, so the
/// push carries its changes. A whole-folder push replaces the folder: the dev server deletes what it does not hold. A
/// failed push is said to the caller and leaves it unsynced, a pushed one awake and active. 2026-12-10-0bcea: a dev server
/// of template 1.1.0 answers 202 and builds after the answer (<see cref="PocPreviewSyncResult.Building"/>); a wake then waits
/// for it in <see cref="WaitReadyAsync"/>, a chat turn does not.
/// </summary>
public sealed class PocPreviewSync(
    IPocPreviewStore store, IPocVariableValues values, PocPreviewTar tar, IPocPreviewSyncTransport transport, PocsConfigSource config,
    TimeProvider? clock = null)
{
    public const string Path = "/__codeably/sync";
    public const string StatusPath = "/__codeably/sync/status";
    private static readonly TimeSpan PollEvery = TimeSpan.FromSeconds(2); // not a limit: how often a wake asks the status
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    /// <param name="whole">The whole folder with the changes in it, pushed instead when the preview is unsynced.</param>
    public async Task<PocPreviewSyncResult> PushAsync(
        long pocId, IReadOnlyList<ReferenceSetFile> changed, IReadOnlyList<string> deleted, IReadOnlyList<ReferenceSetFile> whole, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(changed);
        ArgumentNullException.ThrowIfNull(deleted);
        ArgumentNullException.ThrowIfNull(whole);
        if (await store.ReadAsync(pocId, ct) is not { } poc) return new(false, "No PoC of that id exists.");
        if (!PocPreviewStates.IsUp(poc.PreviewState))
            return new(false, $"The preview of '{poc.Name}' is {poc.PreviewState ?? "not woken"}; wake it, and the wake syncs the whole folder.");
        return poc.PreviewState == PocPreviewStates.Unsynced
            ? await SendAsync(poc, whole, [], true, ct)
            : await SendAsync(poc, changed, deleted, false, ct);
    }

    /// <summary>The whole folder, replacing what the preview holds.</summary>
    public async Task<PocPreviewSyncResult> PushAllAsync(PocPreviewSubject poc, IReadOnlyList<ReferenceSetFile> files, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(poc);
        return await SendAsync(poc, files, [], true, ct);
    }

    private async Task<PocPreviewSyncResult> SendAsync(
        PocPreviewSubject poc, IReadOnlyList<ReferenceSetFile> files, IReadOnlyList<string> deleted, bool replace, CancellationToken ct)
    {
        var all = config.Current();
        var raw = files.Sum(f => (long)f.Content.Length);
        if (raw > all.Preview.SyncMaxBytes)
            return await FailAsync(poc, $"its files are {raw} bytes, more than {PocPreviewConfig.SyncMaxBytesKey} ({all.Preview.SyncMaxBytes}), "
                + "which the preview's dev server takes in one request", ct);
        var body = tar.Build(files, deleted, replace);
        if (body.Length > all.Preview.SyncMaxBytes)
            return await FailAsync(poc, $"the sync is {body.Length} bytes, more than {PocPreviewConfig.SyncMaxBytesKey} ({all.Preview.SyncMaxBytes}), "
                + "which the preview's dev server takes in one request", ct);
        var (token, host, unaddressed) = await AddressAsync(poc, all, ct);
        if (unaddressed is not null) return await FailAsync(poc, unaddressed, ct);
        var answer = await transport.PostAsync(new Uri($"https://{host}{Path}"), token!, body, ct);
        if (!answer.Succeeded) return await FailAsync(poc, $"the dev server answered {answer.Status?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "nothing"}: {answer.Said}", ct);
        if (poc.PreviewState == PocPreviewStates.Unsynced) await store.RecordAsync(poc.Id, PocPreviewStates.Awake, null, ct);
        await store.TouchAsync(poc.Id, ct);
        return new(true, replace
            ? $"The whole folder ({files.Count} file(s)) replaced the preview of '{poc.Name}': {answer.Said}"
            : $"{files.Count} file(s) written and {deleted.Count} deleted in the preview of '{poc.Name}': {answer.Said}")
        {
            Building = answer.Status == 202,
        };
    }

    /// <summary>2026-12-10-0bcea: asks the preview's sync status until the app answers (ready), the build failed, or
    /// pocs.preview.wake_deadline_seconds passed. Not ready leaves the preview unsynced, so the next push sends the whole
    /// folder.</summary>
    public async Task<PocPreviewSyncResult> WaitReadyAsync(PocPreviewSubject poc, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(poc);
        var all = config.Current();
        var (token, host, unaddressed) = await AddressAsync(poc, all, ct);
        if (unaddressed is not null) return await FailAsync(poc, unaddressed, ct);
        var deadline = all.Preview.WakeDeadlineSeconds;
        var until = _clock.GetUtcNow().AddSeconds(deadline);
        var said = "no answer yet";
        while (true)
        {
            var answer = await transport.StatusAsync(new Uri($"https://{host}{StatusPath}"), token!, ct);
            var state = answer.Succeeded ? PocPreviewSyncStatus.StateOf(answer.Said) : null;
            if (state == PocPreviewSyncStatus.Ready) return new(true, $"The preview of '{poc.Name}' built the synced folder and answers.");
            if (state == PocPreviewSyncStatus.Failed)
                return await FailAsync(poc, $"the dev server could not build it: {PocPreviewSyncStatus.ErrorOf(answer.Said)}", ct);
            said = answer.Status is null ? answer.Said : $"status {answer.Status}, {answer.Said}";
            if (_clock.GetUtcNow() >= until)
                return await FailAsync(poc, $"its app did not answer within {PocPreviewConfig.WakeDeadlineSecondsKey} ({deadline} s): {said}", ct);
            await Task.Delay(PollEvery, _clock, ct);
        }
    }

    private async Task<(string? Token, string? Host, string? Problem)> AddressAsync(PocPreviewSubject poc, PocsConfig all, CancellationToken ct)
    {
        var stored = poc.PocId is { } pocId ? await values.ReadPreviewAsync(pocId, ct) : await values.ReadPreviewAsync(poc.Id, ct); // 7534j
        var token = stored.Values.GetValueOrDefault(PocPreviewSecretNames.SyncToken)?.Reveal();
        var host = all.Targets.FirstOrDefault(t => string.Equals(t.Name, poc.Target, StringComparison.OrdinalIgnoreCase))?.HostOf(PocPreviewNames.Address(poc.Address));
        return token is null ? (null, null, "its sync token is not stored")
            : host is null ? (null, null, "its target names no domain_pattern") : (token, host, null);
    }

    private async Task<PocPreviewSyncResult> FailAsync(PocPreviewSubject poc, string why, CancellationToken ct)
    {
        await store.RecordAsync(poc.Id, PocPreviewStates.Unsynced, null, ct);
        return new(false, $"The preview of '{poc.Name}' was not synced: {why}; the next push sends the whole folder.");
    }
}
