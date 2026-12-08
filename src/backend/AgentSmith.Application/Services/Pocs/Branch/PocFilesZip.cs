using System.IO.Compression;
using AgentSmith.Contracts.Sandbox;

namespace AgentSmith.Application.Services.Pocs.Branch;

/// <summary>
/// 2026-12-07-77d3c: a branch revision's files as the archive the intake reads — an in-memory ZIP, compressed as an
/// upload would be, so <see cref="PocArchiveReader.Intake"/> applies every rule it applies to a ZIP unchanged. Every
/// file sits under one top folder, which the intake's top-folder strip removes, so the manifest's paths are the paths in
/// git (a folder whose files all share a subfolder keeps it, as the build reads it).
/// </summary>
public sealed class PocFilesZip
{
    public const string TopFolder = "poc";

    public byte[] Build(IReadOnlyList<ReferenceSetFile> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var file in files)
            {
                var entry = archive.CreateEntry($"{TopFolder}/{file.Path}", CompressionLevel.Optimal);
                using var stream = entry.Open();
                stream.Write(file.Content);
            }
        }
        return buffer.ToArray();
    }
}
