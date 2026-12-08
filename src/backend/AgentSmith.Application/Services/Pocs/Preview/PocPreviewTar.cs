using System.Formats.Tar;
using System.Text;
using AgentSmith.Contracts.Sandbox;

namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3e: the body of one sync as the preview's dev server reads it (77d3a) — a pax tar of the changed files,
/// paths relative to the PoC's folder, and, when anything is deleted, one root entry '.codeably-sync-delete' listing the
/// deleted paths one per line.
/// </summary>
public sealed class PocPreviewTar
{
    public const string DeleteList = ".codeably-sync-delete";

    public byte[] Build(IReadOnlyList<ReferenceSetFile> changed, IReadOnlyList<string> deleted)
    {
        ArgumentNullException.ThrowIfNull(changed);
        ArgumentNullException.ThrowIfNull(deleted);
        using var buffer = new MemoryStream();
        using (var writer = new TarWriter(buffer, TarEntryFormat.Pax, leaveOpen: true))
        {
            foreach (var file in changed) Write(writer, file.Path, file.Content);
            if (deleted.Count > 0) Write(writer, DeleteList, Encoding.UTF8.GetBytes(string.Join('\n', deleted) + "\n"));
        }
        return buffer.ToArray();
    }

    private static void Write(TarWriter writer, string path, byte[] content)
    {
        var entry = new PaxTarEntry(TarEntryType.RegularFile, path.TrimStart('/')) { DataStream = new MemoryStream(content) };
        writer.WriteEntry(entry);
    }
}
