using AgentSmith.Application.Services.Sandbox;
using AgentSmith.Contracts.Sandbox;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Pocs.Chat;

/// <summary>
/// 2026-12-10-0bcec: copies a PoC conversation's uploads into its build sandbox — every set of files and every image (an
/// image is a set of one) under /work/uploads/&lt;set&gt;, outside /work/poc, so a publish never pushes them. A set the
/// sandbox already holds (its marker) is not written again; the sandbox lives across the conversation's turns. An upload
/// that cannot be copied is named with why, and the turn goes on.
/// </summary>
public sealed class PocBuildUploads(
    IReferenceSetReader sets, ReferenceSetMaterialiser materialiser, ISandboxFileReaderFactory readers, ILogger<PocBuildUploads> logger)
{
    public async Task<IReadOnlyList<PocBuildUpload>> CopyAsync(ISandbox sandbox, string sessionId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(sandbox);
        var copied = new List<PocBuildUpload>();
        foreach (var setId in await sets.SetIdsAsync(sessionId, ct))
            copied.Add(await CopyAsync(sandbox, setId, false, () => sets.FilesAsync(sessionId, setId, ct), ct));
        foreach (var setId in await sets.ImageSetIdsAsync(sessionId, ct))
            copied.Add(await CopyAsync(sandbox, setId, true, async () => await sets.ImageAsync(sessionId, setId, ct) is { } image
                ? [new ReferenceSetFile($"image.{Extension(image.MediaType)}", image.Content)] : [], ct));
        return copied;
    }

    private async Task<PocBuildUpload> CopyAsync(
        ISandbox sandbox, string setId, bool image, Func<Task<IReadOnlyList<ReferenceSetFile>>> read, CancellationToken ct)
    {
        var folder = $"{PocBuildPaths.Uploads}/{setId}";
        try
        {
            var files = await read();
            if (!await readers.Create(sandbox).ExistsAsync($"{folder}/{ReferenceSetMaterialiser.Marker}", ct))
                await materialiser.WriteUnderAsync(sandbox, files, folder, ct);
            return new PocBuildUpload(folder, image, [.. files.Select(f => f.Path)]);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "The upload {SetId} could not be copied into the PoC build sandbox", setId);
            return new PocBuildUpload(folder, image, [], ex.Message);
        }
    }

    /// <summary>The file extension of an image's media type; the kind was read from its bytes when it was stored.</summary>
    internal static string Extension(string mediaType) => mediaType switch
    {
        "image/jpeg" => "jpg",
        "image/gif" => "gif",
        "image/webp" => "webp",
        _ => "png",
    };
}
