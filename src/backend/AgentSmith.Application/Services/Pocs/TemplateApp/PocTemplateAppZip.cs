using System.IO.Compression;

namespace AgentSmith.Application.Services.Pocs.TemplateApp;

/// <summary>
/// 2026-12-07-77d3a: the template app as the ZIP a person downloads — every file under one top folder, so it unpacks
/// into a folder of its own; the import strips that folder again, so the Dockerfile is at the root.
/// </summary>
public sealed class PocTemplateAppZip
{
    public const string TopFolder = "poc-app";

    /// <summary>The file name the download offers for <paramref name="version"/>.</summary>
    public string FileName(string version) => $"{TopFolder}-{version}.zip";

    public byte[] Zip(IReadOnlyList<PocTemplateAppFile> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        using var into = new MemoryStream();
        using (var zip = new ZipArchive(into, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var file in files)
            {
                using var entry = zip.CreateEntry($"{TopFolder}/{file.Path}", CompressionLevel.Optimal).Open();
                entry.Write(file.Bytes);
            }
        }
        return into.ToArray();
    }
}
